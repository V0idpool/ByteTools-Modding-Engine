#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class UnityMetadataReader
    {
        private const uint Il2CppMetadataMagic = 0xFAB11BAFu;
        private const ushort FieldAttrStatic = 0x0010;
        private const ushort FieldAttrInitOnly = 0x0020;
        private const ushort FieldAttrLiteral = 0x0040;
        private const ushort FieldAttrHasFieldRva = 0x0100;

        private readonly MemoryProcess _process;
        private readonly object _sync = new();

        private readonly List<UnityClassInfo> _allClasses = new();
        private readonly Dictionary<ulong, UnityClassInfo> _classesByAddr = new();
        private readonly Dictionary<ulong, UnityClassInfo> _monoVTableToClass = new();
        private readonly Dictionary<int, UnityClassInfo> _classesByTypeDef = new();
        private readonly Dictionary<string, UnityClassInfo> _classesByFullName = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<UnityClassInfo>> _classesByShortName = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<ulong, string> _asciiCache = new();

        private ulong _unityObjectClassAddr;
        private ulong _monoBehaviourClassAddr;
        private ulong _componentClassAddr;

        private byte[]? _il2CppMetaBytes;
        private int _il2CppStringOffset;
        private int _il2CppStringSize;
        private int _il2CppFieldsOffset;
        private int _il2CppFieldsCount;
        private int _il2CppTypeDefOffset;
        private int _il2CppTypeDefCount;
        private int _il2CppTypeDefStride;
        private int _il2CppTypeDefFieldStartOff;
        private int _il2CppTypeDefFieldCountOff;

        public UnityLayoutInfo Layout { get; private set; } = new();
        public bool IsReady => Layout.IsReady;

        public UnityMetadataReader(MemoryProcess process)
        {
            _process = process;
        }

        public void Reset()
        {
            lock (_sync)
            {
                Layout = new UnityLayoutInfo();
                _allClasses.Clear();
                _classesByAddr.Clear();
                _monoVTableToClass.Clear();
                _classesByTypeDef.Clear();
                _classesByFullName.Clear();
                _classesByShortName.Clear();
                _asciiCache.Clear();
                _unityObjectClassAddr = 0;
                _monoBehaviourClassAddr = 0;
                _componentClassAddr = 0;
                _il2CppMetaBytes = null;
            }
        }

        public Task<bool> InitializeAsync(
            Action<string, int>? reportStatus = null,
            CancellationToken ct = default)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = new Thread(() =>
            {
                try { tcs.TrySetResult(InitializeCore(reportStatus, ct)); }
                catch (OperationCanceledException) { tcs.TrySetResult(false); }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    Layout.StatusMessage = $"Unity init error: {ex.Message}";
                    tcs.TrySetResult(false);
                }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            worker.Start();
            return tcs.Task;
        }

        private bool InitializeCore(Action<string, int>? reportStatus, CancellationToken ct)
        {
            Reset();

            if (!_process.IsAttached)
            {
                Layout.StatusMessage = "No attached process";
                return false;
            }

            if (!_process.Is64Bit)
            {
                Layout.StatusMessage = "Unity reflection currently requires a 64-bit Unity game";
                return false;
            }

            _process.RefreshModules();

            ModuleEntry? il2cpp = _process.GetModule("GameAssembly.dll");
            if (il2cpp is not null)
                return InitializeIl2Cpp(il2cpp, reportStatus, ct);

            ModuleEntry? mono = _process.Modules.FirstOrDefault(m =>
                m.Name.Contains("mono-2.0", StringComparison.OrdinalIgnoreCase) ||
                m.Name.Equals("mono.dll", StringComparison.OrdinalIgnoreCase));

            if (mono is not null)
                return InitializeMono(mono, reportStatus, ct);

            Layout.StatusMessage = "No Unity Mono or IL2CPP runtime module detected";
            return false;
        }

        private void CacheCoreUnityClassAddresses()
        {
            _unityObjectClassAddr = FindClass("UnityEngine.Object")?.ClassAddress ?? 0;
            _componentClassAddr = FindClass("UnityEngine.Component")?.ClassAddress ?? 0;
            _monoBehaviourClassAddr = FindClass("UnityEngine.MonoBehaviour")?.ClassAddress ?? 0;
        }

        private bool InitializeMono(ModuleEntry monoMod, Action<string, int>? reportStatus, CancellationToken ct)
        {
            Layout.Backend = UnityBackendKind.Mono;
            Layout.RuntimeModuleName = monoMod.Name;
            Layout.RuntimeModuleBase = monoMod.BaseAddress;

            reportStatus?.Invoke($"PROBING MONO EXPORTS IN {monoMod.Name.ToUpperInvariant()}...", 20);

            ulong rootDomainPtr = ResolveMonoRootDomain(monoMod);
            if (!_process.IsValidUserAddress(rootDomainPtr))
            {
                Layout.StatusMessage = $"Could not locate mono_get_root_domain in {monoMod.Name}";
                return false;
            }

            Layout.RootDomainAddress = rootDomainPtr;
            reportStatus?.Invoke("PROBING MONO ASSEMBLIES & CLASS CACHE LAYOUT...", 40);

            if (!ProbeMonoDomainAndAssemblies(rootDomainPtr, out List<(string Name, ulong ImageAddr)> assemblies))
            {
                Layout.StatusMessage = "Located MonoDomain but could not walk domain_assemblies";
                return false;
            }

            Layout.AssemblyCount = assemblies.Count;

            if (!ProbeMonoClassCacheAndClassLayout(assemblies))
            {
                Layout.StatusMessage = "Found Mono assemblies but could not calibrate MonoClass layout";
                return false;
            }

            reportStatus?.Invoke($"INDEXING {assemblies.Count} MONO ASSEMBLIES...", 60);

            int loaded = 0;
            for (int i = 0; i < assemblies.Count && !ct.IsCancellationRequested; i++)
            {
                var (asmName, imgAddr) = assemblies[i];
                EnumerateMonoImageClasses(asmName, imgAddr, ct);
                loaded++;

                if ((i & 3) == 0)
                {
                    int pct = 60 + (int)((loaded * 25L) / Math.Max(1, assemblies.Count));
                    reportStatus?.Invoke($"INDEXED {loaded}/{assemblies.Count} ASSEMBLIES ({_allClasses.Count:N0} CLASSES)...", pct);
                }
            }

            CacheCoreUnityClassAddresses();

            lock (_sync)
            {
                Layout.ClassCount = _allClasses.Count;
                Layout.LiveClassCount = _allClasses.Count;
                Layout.MetadataSource = monoMod.Name;
                Layout.IsReady = _allClasses.Count > 0;
                Layout.StatusMessage = Layout.IsReady
                    ? $"UNITY MONO READY  |  {Layout.AssemblyCount} ASMS  |  {Layout.ClassCount:N0} CLASSES"
                    : "Mono initialized but 0 classes were enumerated";
            }

            reportStatus?.Invoke(Layout.StatusMessage, Layout.IsReady ? 90 : 0);
            return Layout.IsReady;
        }

        private ulong ResolveMonoRootDomain(ModuleEntry monoMod)
        {
            if (TryFindPeExportAddress(monoMod.BaseAddress, "mono_get_root_domain", out ulong fnAddr))
            {
                byte[]? code = _process.ReadBytesExact(fnAddr, 32);
                if (code is not null)
                {
                    if (code[0] == 0xE9)
                    {
                        int rel = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(1, 4));
                        ulong target = unchecked((ulong)((long)fnAddr + 5 + rel));
                        if (_process.IsValidUserAddress(target))
                        {
                            fnAddr = target;
                            code = _process.ReadBytesExact(fnAddr, 32);
                        }
                    }

                    if (code is not null)
                    {
                        for (int i = 0; i <= code.Length - 7; i++)
                        {
                            if (code[i] == 0x48 && code[i + 1] == 0x8B && code[i + 2] == 0x05)
                            {
                                int disp = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i + 3, 4));
                                ulong slot = unchecked((ulong)((long)fnAddr + i + 7 + disp));
                                if (_process.ReadPointer(slot, out ulong domain) && _process.IsValidUserAddress(domain))
                                    return domain;
                            }
                        }
                    }
                }
            }

            if (TryFindPeExportAddress(monoMod.BaseAddress, "mono_domain_get", out ulong fnGet))
            {
                byte[]? code = _process.ReadBytesExact(fnGet, 48);
                if (code is not null)
                {
                    for (int i = 0; i <= code.Length - 7; i++)
                    {
                        if (code[i] == 0x48 && code[i + 1] == 0x8B && (code[i + 2] == 0x05 || code[i + 2] == 0x0D))
                        {
                            int disp = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i + 3, 4));
                            ulong slot = unchecked((ulong)((long)fnGet + i + 7 + disp));
                            if (_process.ReadPointer(slot, out ulong domain) && _process.IsValidUserAddress(domain))
                                return domain;
                        }
                    }
                }
            }

            return 0;
        }

        private bool ProbeMonoDomainAndAssemblies(ulong rootDomain, out List<(string Name, ulong ImageAddr)> assemblies)
        {
            assemblies = new List<(string, ulong)>();
            byte[]? domBytes = _process.ReadBytesExact(rootDomain, 0x1C0);
            if (domBytes is null) return false;

            int[] preferredDomainOffs = { 0xA0, 0xA8, 0xB0, 0xC8, 0xD0, 0xD8, 0x98, 0xB8, 0xC0 };
            var tested = new HashSet<int>();

            foreach (int off in preferredDomainOffs)
            {
                if (off + 8 > domBytes.Length || !tested.Add(off)) continue;
                ulong gsList = BinaryPrimitives.ReadUInt64LittleEndian(domBytes.AsSpan(off, 8));
                if (TryWalkMonoAssemblyList(gsList, out assemblies))
                {
                    Layout.MonoDomainAssembliesOffset = off;
                    return true;
                }
            }

            for (int off = 0x50; off <= domBytes.Length - 8; off += 8)
            {
                if (!tested.Add(off)) continue;
                ulong gsList = BinaryPrimitives.ReadUInt64LittleEndian(domBytes.AsSpan(off, 8));
                if (TryWalkMonoAssemblyList(gsList, out assemblies))
                {
                    Layout.MonoDomainAssembliesOffset = off;
                    return true;
                }
            }

            return false;
        }

        private bool TryWalkMonoAssemblyList(ulong gsListHead, out List<(string Name, ulong ImageAddr)> assemblies)
        {
            assemblies = new List<(string, ulong)>();
            if (!_process.IsValidUserAddress(gsListHead)) return false;

            var visited = new HashSet<ulong>();
            ulong cur = gsListHead;
            int foundImgOffset = Layout.MonoAssemblyImageOffset;
            bool sawCoreOrGame = false;

            for (int step = 0; step < 512 && _process.IsValidUserAddress(cur); step++)
            {
                if (!visited.Add(cur)) break;
                byte[]? node = _process.ReadBytesExact(cur, 16);
                if (node is null) break;

                ulong asmPtr = BinaryPrimitives.ReadUInt64LittleEndian(node.AsSpan(0, 8));
                ulong nextNode = BinaryPrimitives.ReadUInt64LittleEndian(node.AsSpan(8, 8));

                if (_process.IsValidUserAddress(asmPtr))
                {
                    if (foundImgOffset < 0)
                    {
                        byte[]? asmBytes = _process.ReadBytesExact(asmPtr, 0xA0);
                        if (asmBytes is not null)
                        {
                            for (int off = 0x40; off <= 0x80; off += 8)
                            {
                                ulong candImg = BinaryPrimitives.ReadUInt64LittleEndian(asmBytes.AsSpan(off, 8));
                                if (TryReadMonoImageName(candImg, out string imgName))
                                {
                                    foundImgOffset = off;
                                    assemblies.Add((imgName, candImg));
                                    if (IsKnownUnityAssemblyName(imgName)) sawCoreOrGame = true;
                                    break;
                                }
                            }
                        }
                    }
                    else if (_process.ReadPointer(asmPtr + (ulong)foundImgOffset, out ulong imgAddr) &&
                             TryReadMonoImageName(imgAddr, out string imgName))
                    {
                        assemblies.Add((imgName, imgAddr));
                        if (IsKnownUnityAssemblyName(imgName)) sawCoreOrGame = true;
                    }
                }

                cur = nextNode;
            }

            if (assemblies.Count >= 3 && sawCoreOrGame)
            {
                Layout.MonoAssemblyImageOffset = foundImgOffset;
                return true;
            }

            assemblies.Clear();
            return false;
        }

        private bool TryReadMonoImageName(ulong imageAddr, out string name)
        {
            name = string.Empty;
            if (!_process.IsValidUserAddress(imageAddr)) return false;

            byte[]? hdr = _process.ReadBytesExact(imageAddr, 0x40);
            if (hdr is null) return false;

            for (int off = 0x10; off <= 0x30; off += 8)
            {
                ulong strPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(off, 8));
                string s = ReadAsciiString(strPtr, 160);
                if (s.Length >= 3 && s.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    name = Path.GetFileNameWithoutExtension(s);
                    return !string.IsNullOrWhiteSpace(name);
                }
            }

            for (int off = 0x18; off <= 0x38; off += 8)
            {
                ulong strPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(off, 8));
                string s = ReadAsciiString(strPtr, 96);
                if (IsKnownUnityAssemblyName(s))
                {
                    name = s;
                    return true;
                }
            }

            return false;
        }

        private bool ProbeMonoClassCacheAndClassLayout(List<(string Name, ulong ImageAddr)> assemblies)
        {
            ulong probeImage = assemblies.FirstOrDefault(a =>
                a.Name.Equals("Assembly-CSharp", StringComparison.OrdinalIgnoreCase)).ImageAddr;
            if (probeImage == 0)
            {
                probeImage = assemblies.FirstOrDefault(a =>
                    a.Name.Equals("mscorlib", StringComparison.OrdinalIgnoreCase)).ImageAddr;
            }
            if (probeImage == 0 && assemblies.Count > 0) probeImage = assemblies[0].ImageAddr;
            if (probeImage == 0) return false;

            byte[]? imgBytes = _process.ReadBytesExact(probeImage, 0x620);
            if (imgBytes is null) return false;

            int[] preferredCacheOffs = { 0x4C0, 0x4C8, 0x4D0, 0x4B8, 0x4D8, 0x4E0, 0x350, 0x358, 0x490, 0x4A0 };
            var tested = new HashSet<int>();

            bool CheckCacheOffset(int htBase)
            {
                if (htBase < 0x100 || htBase + 0x28 > imgBytes.Length) return false;
                int size = BinaryPrimitives.ReadInt32LittleEndian(imgBytes.AsSpan(htBase + 0x18, 4));
                int numEntries = BinaryPrimitives.ReadInt32LittleEndian(imgBytes.AsSpan(htBase + 0x1C, 4));
                ulong tablePtr = BinaryPrimitives.ReadUInt64LittleEndian(imgBytes.AsSpan(htBase + 0x20, 8));

                if (size < 11 || size > 200_000 || numEntries < 5 || numEntries > size * 8) return false;
                if (!_process.IsValidUserAddress(tablePtr)) return false;

                int probeBuckets = Math.Min(size, 64);
                byte[]? buckets = _process.ReadBytesExact(tablePtr, probeBuckets * 8);
                if (buckets is null) return false;

                int validClasses = 0;
                for (int b = 0; b < probeBuckets; b++)
                {
                    ulong clsPtr = BinaryPrimitives.ReadUInt64LittleEndian(buckets.AsSpan(b * 8, 8));
                    if (!_process.IsValidUserAddress(clsPtr)) continue;

                    if (ProbeSingleMonoClassOffsets(clsPtr))
                    {
                        validClasses++;
                        if (validClasses >= 3) break;
                    }
                }

                if (validClasses >= 2)
                {
                    Layout.MonoImageClassCacheOffset = htBase;
                    CalibrateMonoClassExtraOffsets(tablePtr, size);
                    return true;
                }

                return false;
            }

            foreach (int off in preferredCacheOffs)
            {
                if (tested.Add(off) && CheckCacheOffset(off)) return true;
            }

            for (int off = 0x200; off <= imgBytes.Length - 0x28; off += 8)
            {
                if (tested.Add(off) && CheckCacheOffset(off)) return true;
            }

            return false;
        }

        private bool ProbeSingleMonoClassOffsets(ulong clsPtr)
        {
            byte[]? clsBytes = _process.ReadBytesExact(clsPtr, 0x70);
            if (clsBytes is null) return false;

            int[] nameOffs = { 0x48, 0x40, 0x50, 0x38 };
            for (int i = 0; i < nameOffs.Length; i++)
            {
                int nOff = nameOffs[i];
                if (nOff + 16 > clsBytes.Length) continue;

                ulong namePtr = BinaryPrimitives.ReadUInt64LittleEndian(clsBytes.AsSpan(nOff, 8));
                ulong nsPtr = BinaryPrimitives.ReadUInt64LittleEndian(clsBytes.AsSpan(nOff + 8, 8));

                string name = ReadAsciiString(namePtr, 96);
                if (!IsPlausibleTypeName(name)) continue;

                string ns = nsPtr == 0 ? string.Empty : ReadAsciiString(nsPtr, 96);
                if (nsPtr != 0 && ns.Length > 0 && !IsPlausibleNamespace(ns)) continue;

                Layout.MonoClassNameOffset = nOff;
                Layout.MonoClassNamespaceOffset = nOff + 8;
                return true;
            }

            return false;
        }

        private void CalibrateMonoClassExtraOffsets(ulong tablePtr, int size)
        {
            int probeCount = Math.Min(size, 256);
            byte[]? buckets = _process.ReadBytesExact(tablePtr, probeCount * 8);
            if (buckets is null) return;

            int nameOff = Layout.MonoClassNameOffset;
            int[] fieldPtrCandidates = { 0x98, 0x90, 0xA0, 0x88, 0xA8 };
            int[] fieldCountCandidates = { 0x100, 0x104, 0xF8, 0xFC, 0x108, 0xF0 };
            int[] nextCacheCandidates = { 0x108, 0x110, 0x100, 0x118, 0xF8 };
            int[] runtimeInfoCandidates = { 0xD0, 0xD8, 0xC8, 0xE0, 0xC0 };

            bool calibratedFields = false;
            bool calibratedNext = false;
            bool calibratedRuntime = false;

            for (int b = 0; b < probeCount && !(calibratedFields && calibratedNext && calibratedRuntime); b++)
            {
                ulong clsPtr = BinaryPrimitives.ReadUInt64LittleEndian(buckets.AsSpan(b * 8, 8));
                if (!_process.IsValidUserAddress(clsPtr)) continue;

                byte[]? cb = _process.ReadBytesExact(clsPtr, 0x130);
                if (cb is null) continue;

                if (!calibratedFields)
                {
                    foreach (int fOff in fieldPtrCandidates)
                    {
                        ulong fieldsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(fOff, 8));
                        if (!_process.IsValidUserAddress(fieldsPtr)) continue;

                        byte[]? f0 = _process.ReadBytesExact(fieldsPtr, 0x20);
                        if (f0 is null) continue;

                        ulong fParent = BinaryPrimitives.ReadUInt64LittleEndian(f0.AsSpan(0x10, 8));
                        ulong fNamePtr = BinaryPrimitives.ReadUInt64LittleEndian(f0.AsSpan(0x08, 8));
                        if (fParent == clsPtr && IsPlausibleIdentifier(ReadAsciiString(fNamePtr, 80)))
                        {
                            Layout.MonoClassFieldsOffset = fOff;

                            int actualCount = 1;
                            for (int k = 1; k < 256; k++)
                            {
                                byte[]? fk = _process.ReadBytesExact(fieldsPtr + (ulong)(k * 0x20), 0x20);
                                if (fk is null) break;
                                if (BinaryPrimitives.ReadUInt64LittleEndian(fk.AsSpan(0x10, 8)) != clsPtr) break;
                                actualCount++;
                            }

                            foreach (int fcOff in fieldCountCandidates)
                            {
                                int val = BinaryPrimitives.ReadInt32LittleEndian(cb.AsSpan(fcOff, 4));
                                if (val == actualCount)
                                {
                                    Layout.MonoClassFieldCountOffset = fcOff;
                                    break;
                                }
                            }

                            calibratedFields = true;
                            break;
                        }
                    }
                }

                if (!calibratedNext)
                {
                    foreach (int nOff in nextCacheCandidates)
                    {
                        ulong nextPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(nOff, 8));
                        if (!_process.IsValidUserAddress(nextPtr) || nextPtr == clsPtr) continue;
                        if (_process.ReadPointer(nextPtr + (ulong)nameOff, out ulong nextNamePtr) &&
                            IsPlausibleTypeName(ReadAsciiString(nextNamePtr, 96)))
                        {
                            Layout.MonoClassNextCacheOffset = nOff;
                            calibratedNext = true;
                            break;
                        }
                    }
                }

                if (!calibratedRuntime)
                {
                    foreach (int rOff in runtimeInfoCandidates)
                    {
                        ulong riPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(rOff, 8));
                        if (!_process.IsValidUserAddress(riPtr)) continue;

                        byte[]? ri = _process.ReadBytesExact(riPtr, 16);
                        if (ri is null) continue;
                        ushort maxDom = BinaryPrimitives.ReadUInt16LittleEndian(ri.AsSpan(0, 2));
                        ulong vtablePtr = BinaryPrimitives.ReadUInt64LittleEndian(ri.AsSpan(8, 8));
                        if (maxDom <= 16 && _process.ReadPointer(vtablePtr, out ulong vtKlass) && vtKlass == clsPtr)
                        {
                            Layout.MonoClassRuntimeInfoOffset = rOff;
                            calibratedRuntime = true;
                            break;
                        }
                    }
                }
            }
        }

        private void EnumerateMonoImageClasses(string assemblyName, ulong imageAddr, CancellationToken ct)
        {
            int htBase = Layout.MonoImageClassCacheOffset;
            if (htBase < 0) return;

            byte[]? ht = _process.ReadBytesExact(imageAddr + (ulong)htBase, 0x28);
            if (ht is null) return;

            int size = BinaryPrimitives.ReadInt32LittleEndian(ht.AsSpan(0x18, 4));
            ulong tablePtr = BinaryPrimitives.ReadUInt64LittleEndian(ht.AsSpan(0x20, 8));
            if (size <= 0 || size > 250_000 || !_process.IsValidUserAddress(tablePtr)) return;

            byte[]? buckets = _process.ReadBytesExact(tablePtr, size * 8);
            if (buckets is null) return;

            int nameOff = Layout.MonoClassNameOffset;
            int nsOff = Layout.MonoClassNamespaceOffset;
            int parentOff = Layout.MonoClassParentOffset;
            int instSizeOff = Layout.MonoClassInstanceSizeOffset;
            int nextOff = Layout.MonoClassNextCacheOffset;

            for (int b = 0; b < size && !ct.IsCancellationRequested; b++)
            {
                ulong clsPtr = BinaryPrimitives.ReadUInt64LittleEndian(buckets.AsSpan(b * 8, 8));
                int chainGuard = 0;

                while (_process.IsValidUserAddress(clsPtr) && chainGuard++ < 64)
                {
                    if (_classesByAddr.ContainsKey(clsPtr)) break;

                    byte[]? cb = _process.ReadBytesExact(clsPtr, 0x120);
                    if (cb is null) break;

                    ulong namePtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(nameOff, 8));
                    ulong nsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(nsOff, 8));
                    ulong parentPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(parentOff, 8));
                    int instSize = BinaryPrimitives.ReadInt32LittleEndian(cb.AsSpan(instSizeOff, 4));
                    ulong nextPtr = nextOff + 8 <= cb.Length
                        ? BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(nextOff, 8))
                        : 0;

                    string name = ReadAsciiString(namePtr, 128);
                    string ns = ReadAsciiString(nsPtr, 128);

                    if (IsPlausibleTypeName(name))
                    {
                        string parentName = string.Empty;
                        if (_process.IsValidUserAddress(parentPtr) &&
                            _process.ReadPointer(parentPtr + (ulong)nameOff, out ulong pNamePtr))
                        {
                            parentName = ReadAsciiString(pNamePtr, 128);
                        }

                        var info = new UnityClassInfo
                        {
                            ClassAddress = clsPtr,
                            AssemblyName = assemblyName,
                            Namespace = ns,
                            Name = name,
                            ParentAddress = _process.IsValidUserAddress(parentPtr) ? parentPtr : 0,
                            ParentName = parentName,
                            InstanceSize = Math.Clamp(instSize, 0, 0x100000),
                            IsValueType = parentName.Equals("ValueType", StringComparison.Ordinal) || parentName.Equals("Enum", StringComparison.Ordinal),
                            IsEnum = parentName.Equals("Enum", StringComparison.Ordinal),
                            RuntimeMetaLoaded = true
                        };

                        RegisterClass(info);
                    }

                    clsPtr = nextPtr;
                }
            }
        }

        private List<UnityFieldMeta> LoadMonoClassFields(UnityClassInfo cls)
        {
            var result = new List<UnityFieldMeta>();
            if (!_process.IsValidUserAddress(cls.ClassAddress)) return result;

            byte[]? cb = _process.ReadBytesExact(cls.ClassAddress, 0x120);
            if (cb is null) return result;

            ulong fieldsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(Layout.MonoClassFieldsOffset, 8));
            int fieldCount = BinaryPrimitives.ReadInt32LittleEndian(cb.AsSpan(Layout.MonoClassFieldCountOffset, 4));
            if (!_process.IsValidUserAddress(fieldsPtr) || fieldCount <= 0 || fieldCount > 2048) return result;

            byte[]? rawFields = _process.ReadBytesExact(fieldsPtr, fieldCount * 0x20);
            if (rawFields is null) return result;

            for (int i = 0; i < fieldCount; i++)
            {
                ReadOnlySpan<byte> f = rawFields.AsSpan(i * 0x20, 0x20);
                ulong monoTypePtr = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0, 8));
                ulong fNamePtr = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(8, 8));
                ulong fParent = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(16, 8));
                int fOffset = BinaryPrimitives.ReadInt32LittleEndian(f.Slice(24, 4));

                if (fParent != cls.ClassAddress) break;

                string fName = ReadAsciiString(fNamePtr, 128);
                if (string.IsNullOrWhiteSpace(fName)) continue;

                UnityFieldMeta meta = DecodeMonoOrIl2CppType(monoTypePtr, fName, cls.Name, fOffset, isMono: true);
                result.Add(meta);
            }

            return result;
        }

        public ulong GetMonoVTableAddress(UnityClassInfo cls)
        {
            if (Layout.Backend != UnityBackendKind.Mono || !_process.IsValidUserAddress(cls.ClassAddress))
                return 0;

            if (cls.MonoVTableAddress >= 0x10000UL)
                return cls.MonoVTableAddress;

            if (Layout.MonoClassRuntimeInfoOffset < 0) return 0;

            if (!_process.ReadPointer(cls.ClassAddress + (ulong)Layout.MonoClassRuntimeInfoOffset, out ulong riPtr) ||
                !_process.IsValidUserAddress(riPtr))
                return 0;

            if (_process.ReadPointer(riPtr + 8UL, out ulong vtablePtr) && _process.IsValidUserAddress(vtablePtr))
            {
                cls.MonoVTableAddress = vtablePtr;
                lock (_sync) _monoVTableToClass[vtablePtr] = cls;
                return vtablePtr;
            }

            return 0;
        }

        private ulong ReadMonoStaticFieldsAddress(UnityClassInfo cls)
        {
            ulong vtablePtr = GetMonoVTableAddress(cls);
            if (vtablePtr < 0x10000UL) return 0;

            int[] dataOffs = { Layout.MonoVTableDataOffset, 0x40, 0x48, 0x38, 0x50 };
            for (int i = 0; i < dataOffs.Length; i++)
            {
                int off = dataOffs[i];
                if (off <= 0) continue;
                if (_process.ReadPointer(vtablePtr + (ulong)off, out ulong staticData) &&
                    _process.IsValidUserAddress(staticData))
                {
                    Layout.MonoVTableDataOffset = off;
                    return staticData;
                }
            }

            return 0;
        }

        private bool InitializeIl2Cpp(ModuleEntry gameAsm, Action<string, int>? reportStatus, CancellationToken ct)
        {
            Layout.Backend = UnityBackendKind.Il2Cpp;
            Layout.RuntimeModuleName = gameAsm.Name;
            Layout.RuntimeModuleBase = gameAsm.BaseAddress;

            reportStatus?.Invoke("LOCATING IL2CPP GLOBAL-METADATA.DAT...", 18);

            if (!LoadIl2CppMetadataBytes(out byte[] metaBytes, out string sourceLabel, out ulong ramMetaAddr, ct))
            {
                Layout.StatusMessage = "Could not locate valid global-metadata.dat on disk or in RAM";
                return false;
            }

            _il2CppMetaBytes = metaBytes;
            Layout.MetadataSource = sourceLabel;
            Layout.MetadataHeaderAddress = ramMetaAddr;

            reportStatus?.Invoke("PARSING IL2CPP METADATA DEFINITIONS...", 35);

            if (!ParseIl2CppMetadataHeaderAndTypes(metaBytes, ct))
            {
                Layout.StatusMessage = $"Unsupported global-metadata.dat format (v{Layout.MetadataVersion})";
                return false;
            }

            reportStatus?.Invoke($"BINDING {_allClasses.Count:N0} IL2CPP TYPES TO GAMEASSEMBLY.DLL...", 60);

            BindLiveIl2CppTypeInfoTable(gameAsm, ct);
            CacheCoreUnityClassAddresses();

            lock (_sync)
            {
                Layout.ClassCount = _allClasses.Count;
                Layout.IsReady = _allClasses.Count > 0;
                string liveTag = Layout.LiveClassCount > 0
                    ? $"{Layout.LiveClassCount:N0} LIVE"
                    : "METADATA ONLY";
                string sfTag = Layout.Il2CppStaticFieldsVerified
                    ? $" | SF+0x{Layout.Il2CppClassStaticFieldsOffset:X}"
                    : " | SF:UNVERIFIED";
                Layout.StatusMessage = Layout.IsReady
                    ? $"UNITY IL2CPP v{Layout.MetadataVersion} READY  |  {Layout.ClassCount:N0} TYPES ({liveTag}{sfTag})"
                    : "IL2CPP metadata contained 0 types";
            }

            reportStatus?.Invoke(Layout.StatusMessage, Layout.IsReady ? 85 : 0);
            return Layout.IsReady;
        }

        private bool LoadIl2CppMetadataBytes(
            out byte[] data,
            out string sourceLabel,
            out ulong ramHeaderAddr,
            CancellationToken ct)
        {
            data = Array.Empty<byte>();
            sourceLabel = string.Empty;
            ramHeaderAddr = 0;

            string? exeDir = Path.GetDirectoryName(_process.MainModulePath);
            if (!string.IsNullOrWhiteSpace(exeDir) && Directory.Exists(exeDir))
            {
                var candidates = new List<string>
                {
                    Path.Combine(exeDir, $"{_process.ProcessName}_Data", "il2cpp_data", "Metadata", "global-metadata.dat")
                };

                try
                {
                    foreach (string dataDir in Directory.EnumerateDirectories(exeDir, "*_Data"))
                    {
                        string p = Path.Combine(dataDir, "il2cpp_data", "Metadata", "global-metadata.dat");
                        if (!candidates.Contains(p, StringComparer.OrdinalIgnoreCase))
                            candidates.Add(p);
                    }
                }
                catch { }

                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!File.Exists(candidates[i])) continue;
                    try
                    {
                        byte[] raw = File.ReadAllBytes(candidates[i]);
                        if (IsValidIl2CppMetadataHeader(raw))
                        {
                            data = raw;
                            sourceLabel = "disk:global-metadata.dat";
                            return true;
                        }
                    }
                    catch { }
                }
            }

            List<MemoryRegion> regions = _process.QueryRegions(writableOnly: false, includeImages: false, includeMapped: true);
            byte[] probe = new byte[256];

            for (int r = 0; r < regions.Count && !ct.IsCancellationRequested; r++)
            {
                MemoryRegion reg = regions[r];
                if (reg.RegionSize < 0x10000UL || reg.RegionSize > 256UL * 1024 * 1024) continue;

                if (!_process.ReadBytes(reg.BaseAddress, probe, probe.Length, out int read) || read < 0xB0)
                    continue;

                if (!IsValidIl2CppMetadataHeader(probe)) continue;

                byte[]? full = _process.ReadBytesExact(reg.BaseAddress, (int)reg.RegionSize);
                if (full is not null)
                {
                    data = full;
                    ramHeaderAddr = reg.BaseAddress;
                    sourceLabel = $"ram:0x{reg.BaseAddress:X}";
                    return true;
                }
            }

            return false;
        }

        private static bool IsValidIl2CppMetadataHeader(ReadOnlySpan<byte> buf)
        {
            if (buf.Length < 0xB0) return false;
            uint sanity = BinaryPrimitives.ReadUInt32LittleEndian(buf.Slice(0, 4));
            int version = BinaryPrimitives.ReadInt32LittleEndian(buf.Slice(4, 4));
            if (sanity != Il2CppMetadataMagic) return false;
            if (version < 21 || version > 40) return false;

            int strOff = BinaryPrimitives.ReadInt32LittleEndian(buf.Slice(0x18, 4));
            int strSize = BinaryPrimitives.ReadInt32LittleEndian(buf.Slice(0x1C, 4));
            int tdOff = BinaryPrimitives.ReadInt32LittleEndian(buf.Slice(0xA0, 4));
            int tdSize = BinaryPrimitives.ReadInt32LittleEndian(buf.Slice(0xA4, 4));

            return strOff > 0x100 && strSize > 0x1000 && tdOff > 0x100 && tdSize > 0x1000;
        }

        private bool ParseIl2CppMetadataHeaderAndTypes(byte[] meta, CancellationToken ct)
        {
            Layout.MetadataVersion = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(4, 4));
            _il2CppStringOffset = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0x18, 4));
            _il2CppStringSize = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0x1C, 4));
            _il2CppFieldsOffset = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0x60, 4));
            int fieldsSize = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0x64, 4));
            _il2CppTypeDefOffset = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0xA0, 4));
            int typeDefSize = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0xA4, 4));

            if (_il2CppStringOffset <= 0 || _il2CppStringOffset + _il2CppStringSize > meta.Length) return false;
            if (_il2CppFieldsOffset <= 0 || _il2CppFieldsOffset + fieldsSize > meta.Length) return false;
            if (_il2CppTypeDefOffset <= 0 || _il2CppTypeDefOffset + typeDefSize > meta.Length) return false;

            _il2CppFieldsCount = fieldsSize / 12;

            int[] candidateStrides = { 88, 92, 96, 100, 104, 108, 112, 84, 80 };
            _il2CppTypeDefStride = 0;

            for (int s = 0; s < candidateStrides.Length; s++)
            {
                int stride = candidateStrides[s];
                if (typeDefSize % stride != 0) continue;

                int count = typeDefSize / stride;
                if (count < 50) continue;

                int validNames = 0;
                int probeN = Math.Min(count, 40);
                for (int i = 0; i < probeN; i++)
                {
                    int entryOff = _il2CppTypeDefOffset + (i * stride);
                    int nameIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(entryOff, 4));
                    int nsIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(entryOff + 4, 4));
                    string n = ReadMetadataString(meta, nameIdx);
                    string ns = ReadMetadataString(meta, nsIdx);
                    if (n == "<Module>" || (IsPlausibleTypeName(n) && (ns.Length == 0 || IsPlausibleNamespace(ns))))
                        validNames++;
                }

                if (validNames >= probeN - 4)
                {
                    _il2CppTypeDefStride = stride;
                    _il2CppTypeDefCount = count;
                    break;
                }
            }

            if (_il2CppTypeDefStride == 0) return false;

            string[] asmByTypeDef = ParseIl2CppImageAssemblies(meta, _il2CppTypeDefCount);
            ProbeIl2CppTypeDefFieldOffsets(meta);

            for (int i = 0; i < _il2CppTypeDefCount && !ct.IsCancellationRequested; i++)
            {
                int off = _il2CppTypeDefOffset + (i * _il2CppTypeDefStride);
                int nameIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off, 4));
                int nsIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 4, 4));

                string name = ReadMetadataString(meta, nameIdx);
                if (string.IsNullOrWhiteSpace(name) || name == "<Module>") continue;

                string ns = ReadMetadataString(meta, nsIdx);
                string asmName = !string.IsNullOrWhiteSpace(asmByTypeDef[i])
                    ? asmByTypeDef[i]
                    : InferAssemblyHint(ns);

                var info = new UnityClassInfo
                {
                    TypeDefIndex = i,
                    AssemblyName = asmName,
                    Namespace = ns,
                    Name = name
                };

                if (_il2CppTypeDefFieldStartOff > 0 && _il2CppTypeDefFieldCountOff > 0)
                {
                    int fStart = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + _il2CppTypeDefFieldStartOff, 4));
                    ushort fCount = BinaryPrimitives.ReadUInt16LittleEndian(meta.AsSpan(off + _il2CppTypeDefFieldCountOff, 2));
                    if (fStart >= 0 && fCount > 0 && fStart + fCount <= _il2CppFieldsCount)
                    {
                        for (int f = 0; f < fCount; f++)
                        {
                            int fOff = _il2CppFieldsOffset + ((fStart + f) * 12);
                            int fNameIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(fOff, 4));
                            string fName = ReadMetadataString(meta, fNameIdx);
                            if (string.IsNullOrWhiteSpace(fName)) continue;

                            info.Fields.Add(new UnityFieldMeta
                            {
                                Name = fName,
                                OwnerClassName = name,
                                Offset = -1
                            });
                        }
                    }
                }

                RegisterClass(info);
            }

            return _allClasses.Count > 0;
        }

        private string[] ParseIl2CppImageAssemblies(byte[] meta, int typeDefCount)
        {
            string[] map = new string[typeDefCount];
            int[] headerOffs = { 0xA8, 0xB0, 0xB8, 0xC0 };
            int[] imgStrides = { 40, 32, 36, 44, 48 };

            foreach (int hOff in headerOffs)
            {
                if (hOff + 8 > meta.Length) continue;
                int imgOff = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(hOff, 4));
                int imgSize = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(hOff + 4, 4));
                if (imgOff <= 0x100 || imgSize <= 0 || imgOff + imgSize > meta.Length) continue;

                foreach (int stride in imgStrides)
                {
                    if (imgSize % stride != 0) continue;
                    int imgCount = imgSize / stride;
                    if (imgCount < 2 || imgCount > 2048) continue;

                    int dllMatches = 0;
                    long sumTypes = 0;
                    bool valid = true;

                    for (int i = 0; i < imgCount; i++)
                    {
                        int off = imgOff + (i * stride);
                        int nameIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off, 4));
                        int typeStart = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 8, 4));
                        int typeCount = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 12, 4));

                        string imgName = ReadMetadataString(meta, nameIdx);
                        if (!imgName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                            typeStart < 0 || typeCount < 0 || typeStart + typeCount > typeDefCount)
                        {
                            valid = false;
                            break;
                        }

                        dllMatches++;
                        sumTypes += typeCount;
                    }

                    if (!valid || dllMatches != imgCount || sumTypes == 0) continue;

                    Layout.AssemblyCount = imgCount;
                    for (int i = 0; i < imgCount; i++)
                    {
                        int off = imgOff + (i * stride);
                        int nameIdx = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off, 4));
                        int typeStart = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 8, 4));
                        int typeCount = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 12, 4));
                        string asmName = Path.GetFileNameWithoutExtension(ReadMetadataString(meta, nameIdx));

                        for (int t = 0; t < typeCount; t++)
                            map[typeStart + t] = asmName;
                    }
                    return map;
                }
            }

            return map;
        }

        private void ProbeIl2CppTypeDefFieldOffsets(byte[] meta)
        {
            (int StartOff, int CountOff)[] candidates =
            {
                (0x20, 0x44), (0x24, 0x46), (0x24, 0x48), (0x24, 0x4A),
                (0x28, 0x4C), (0x28, 0x4E), (0x28, 0x50), (0x2C, 0x50),
                (0x2C, 0x52), (0x30, 0x56), (0x34, 0x5A)
            };

            int int32Idx = -1;
            int vec3Idx = -1;
            for (int i = 0; i < _il2CppTypeDefCount && (int32Idx < 0 || vec3Idx < 0); i++)
            {
                int off = _il2CppTypeDefOffset + (i * _il2CppTypeDefStride);
                string n = ReadMetadataString(meta, BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off, 4)));
                if (int32Idx < 0 && n == "Int32" &&
                    ReadMetadataString(meta, BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 4, 4))) == "System")
                    int32Idx = i;
                else if (vec3Idx < 0 && n == "Vector3" &&
                    ReadMetadataString(meta, BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(off + 4, 4))) == "UnityEngine")
                    vec3Idx = i;
            }

            int bestStart = -1;
            int bestCount = -1;
            int bestScore = -1;

            for (int c = 0; c < candidates.Length; c++)
            {
                int sOff = candidates[c].StartOff;
                int cOff = candidates[c].CountOff;
                if (sOff + 4 > _il2CppTypeDefStride || cOff + 2 > _il2CppTypeDefStride) continue;

                long totalFields = 0;
                int outOfBounds = 0;

                for (int i = 0; i < _il2CppTypeDefCount; i++)
                {
                    int baseOff = _il2CppTypeDefOffset + (i * _il2CppTypeDefStride);
                    int fStart = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(baseOff + sOff, 4));
                    ushort fCount = BinaryPrimitives.ReadUInt16LittleEndian(meta.AsSpan(baseOff + cOff, 2));

                    if (fCount == 0) continue;
                    if (fStart < 0 || fStart + fCount > _il2CppFieldsCount)
                    {
                        outOfBounds++;
                        if (outOfBounds > 4) break;
                        continue;
                    }
                    totalFields += fCount;
                }

                if (outOfBounds > 0 || totalFields < (_il2CppFieldsCount * 8L) / 10L)
                    continue;

                int score = totalFields == _il2CppFieldsCount ? 100 : 40;

                if (int32Idx >= 0 && TypeDefContainsFieldName(meta, int32Idx, sOff, cOff, "m_value"))
                    score += 200;

                if (vec3Idx >= 0 &&
                    TypeDefContainsFieldName(meta, vec3Idx, sOff, cOff, "x") &&
                    TypeDefContainsFieldName(meta, vec3Idx, sOff, cOff, "y") &&
                    TypeDefContainsFieldName(meta, vec3Idx, sOff, cOff, "z"))
                    score += 300;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestStart = sOff;
                    bestCount = cOff;
                }
            }

            if (bestStart > 0)
            {
                _il2CppTypeDefFieldStartOff = bestStart;
                _il2CppTypeDefFieldCountOff = bestCount;
            }
        }

        private bool TypeDefContainsFieldName(byte[] meta, int typeDefIdx, int sOff, int cOff, string expectedField)
        {
            int baseOff = _il2CppTypeDefOffset + (typeDefIdx * _il2CppTypeDefStride);
            int fStart = BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(baseOff + sOff, 4));
            ushort fCount = BinaryPrimitives.ReadUInt16LittleEndian(meta.AsSpan(baseOff + cOff, 2));
            if (fStart < 0 || fCount == 0 || fStart + fCount > _il2CppFieldsCount) return false;

            for (int f = 0; f < fCount; f++)
            {
                int fOff = _il2CppFieldsOffset + ((fStart + f) * 12);
                string fn = ReadMetadataString(meta, BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(fOff, 4)));
                if (fn.Equals(expectedField, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void BindLiveIl2CppTypeInfoTable(ModuleEntry gameAsm, CancellationToken ct)
        {
            string[] coreTypeNames =
            {
                "System.Object",
                "System.String",
                "System.ValueType",
                "System.Enum",
                "System.Array",
                "System.Int32",
                "System.Boolean",
                "System.Type",
                "System.Exception"
            };

            var anchors = new List<(int TypeDefIdx, string Name, string Ns)>();
            foreach (string full in coreTypeNames)
            {
                UnityClassInfo? c = FindClass(full);
                if (c is not null && c.TypeDefIndex >= 0)
                    anchors.Add((c.TypeDefIndex, c.Name, c.Namespace));
            }

            if (anchors.Count < 3) return;

            ulong tableByteLen = (ulong)_il2CppTypeDefCount * 8UL;
            List<MemoryRegion> allWritable = _process.QueryRegions(writableOnly: true, includeImages: true, includeMapped: false);

            var gameAsmRegions = new List<MemoryRegion>();
            var heapRanges = new List<(ulong Start, ulong MaxValidStart)>();

            for (int i = 0; i < allWritable.Count; i++)
            {
                MemoryRegion r = allWritable[i];
                if (r.BaseAddress >= gameAsm.BaseAddress && r.BaseAddress < gameAsm.EndAddress)
                    gameAsmRegions.Add(r);
                else if (r.Type == 0x20000 && r.RegionSize >= tableByteLen)
                    heapRanges.Add((r.BaseAddress, r.BaseAddress + r.RegionSize - tableByteLen));
            }

            if (gameAsmRegions.Count == 0 || heapRanges.Count == 0) return;

            const int chunkSize = 512 * 1024;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
            var testedCandidates = new HashSet<ulong>();
            ulong foundTable = 0;
            int requiredMatches = Math.Min(4, anchors.Count);

            try
            {
                for (int r = 0; r < gameAsmRegions.Count && foundTable == 0 && !ct.IsCancellationRequested; r++)
                {
                    MemoryRegion reg = gameAsmRegions[r];
                    ulong off = 0;

                    while (off < reg.RegionSize && foundTable == 0 && !ct.IsCancellationRequested)
                    {
                        int toRead = (int)Math.Min((ulong)chunkSize, reg.RegionSize - off);
                        if (_process.ReadBytes(reg.BaseAddress + off, buffer, toRead, out int read) && read >= 8)
                        {
                            ReadOnlySpan<byte> span = buffer.AsSpan(0, read);
                            for (int i = 0; i <= read - 8; i += 8)
                            {
                                ulong candTable = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i, 8));
                                if ((candTable & 7UL) != 0) continue;

                                bool inLargeHeap = false;
                                for (int h = 0; h < heapRanges.Count; h++)
                                {
                                    if (candTable >= heapRanges[h].Start && candTable <= heapRanges[h].MaxValidStart)
                                    {
                                        inLargeHeap = true;
                                        break;
                                    }
                                }
                                if (!inLargeHeap || !testedCandidates.Add(candTable)) continue;

                                int verified = 0;
                                bool mismatch = false;
                                for (int a = 0; a < anchors.Count; a++)
                                {
                                    var (tdIdx, expName, expNs) = anchors[a];
                                    if (!_process.ReadPointer(candTable + (ulong)(tdIdx * 8), out ulong clsPtr))
                                    {
                                        mismatch = true;
                                        break;
                                    }
                                    if (clsPtr == 0) continue;
                                    if (!_process.IsValidUserAddress(clsPtr) || !VerifyIl2CppClassName(clsPtr, expName, expNs))
                                    {
                                        mismatch = true;
                                        break;
                                    }
                                    verified++;
                                    if (verified >= requiredMatches) break;
                                }

                                if (!mismatch && verified >= requiredMatches)
                                {
                                    foundTable = candTable;
                                    break;
                                }
                            }
                        }

                        off += (ulong)toRead;
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            if (foundTable == 0) return;

            Layout.TypeInfoTableAddress = foundTable;

            byte[]? tableBytes = _process.ReadBytesExact(foundTable, (int)tableByteLen);
            if (tableBytes is null) return;

            int liveCount = 0;
            var calibrationSamples = new List<(ulong ClsPtr, UnityClassInfo Info)>(24);

            lock (_sync)
            {
                for (int i = 0; i < _il2CppTypeDefCount; i++)
                {
                    ulong clsPtr = BinaryPrimitives.ReadUInt64LittleEndian(tableBytes.AsSpan(i * 8, 8));
                    if (!_process.IsValidUserAddress(clsPtr)) continue;
                    if (!_classesByTypeDef.TryGetValue(i, out UnityClassInfo? info)) continue;

                    info.ClassAddress = clsPtr;
                    _classesByAddr[clsPtr] = info;
                    liveCount++;

                    if (calibrationSamples.Count < 24 && info.Fields.Count >= 3)
                        calibrationSamples.Add((clsPtr, info));
                }
            }

            Layout.LiveClassCount = liveCount;
            CalibrateIl2CppClassOffsetsConsensus(calibrationSamples);
        }

        private void CalibrateIl2CppClassOffsetsConsensus(List<(ulong ClsPtr, UnityClassInfo Info)> samples)
        {
            UnityClassInfo? sysObj = FindClass("System.Object");
            UnityClassInfo? sysVal = FindClass("System.ValueType");
            UnityClassInfo? sysEnum = FindClass("System.Enum");
            UnityClassInfo? sysStr = FindClass("System.String");
            UnityClassInfo? vec3 = FindClass("UnityEngine.Vector3");

            if (sysObj is not null && sysVal is not null &&
                sysObj.ClassAddress >= 0x10000UL && sysVal.ClassAddress >= 0x10000UL)
            {
                byte[]? valBytes = _process.ReadBytesExact(sysVal.ClassAddress, 0x90);
                byte[]? enumBytes = sysEnum is not null && sysEnum.ClassAddress >= 0x10000UL
                    ? _process.ReadBytesExact(sysEnum.ClassAddress, 0x90)
                    : null;

                if (valBytes is not null)
                {
                    for (int off = 0x38; off <= 0x78; off += 8)
                    {
                        ulong p1 = BinaryPrimitives.ReadUInt64LittleEndian(valBytes.AsSpan(off, 8));
                        if (p1 != sysObj.ClassAddress) continue;

                        if (enumBytes is not null)
                        {
                            ulong p2 = BinaryPrimitives.ReadUInt64LittleEndian(enumBytes.AsSpan(off, 8));
                            if (p2 != sysVal.ClassAddress) continue;
                        }

                        Layout.Il2CppClassParentOffset = off;
                        break;
                    }
                }
            }

            var validSamples = new List<(ulong ClsPtr, byte[] Bytes, UnityClassInfo Info)>();
            var probeList = new List<(ulong ClsPtr, UnityClassInfo Info)>();
            if (sysStr is not null && sysStr.ClassAddress >= 0x10000UL && sysStr.Fields.Count > 0)
                probeList.Add((sysStr.ClassAddress, sysStr));
            if (vec3 is not null && vec3.ClassAddress >= 0x10000UL && vec3.Fields.Count > 0)
                probeList.Add((vec3.ClassAddress, vec3));
            probeList.AddRange(samples);

            for (int i = 0; i < probeList.Count && validSamples.Count < 6; i++)
            {
                var (clsPtr, info) = probeList[i];
                byte[]? cb = _process.ReadBytesExact(clsPtr, 0x160);
                if (cb is null) continue;

                string firstFieldName = info.Fields[0].Name;
                for (int off = 0x60; off <= 0xB8; off += 8)
                {
                    ulong fPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(off, 8));
                    if (!_process.IsValidUserAddress(fPtr)) continue;

                    byte[]? f0 = _process.ReadBytesExact(fPtr, 0x20);
                    if (f0 is null) continue;

                    ulong fnPtr = BinaryPrimitives.ReadUInt64LittleEndian(f0.AsSpan(0x00, 8));
                    ulong fpPtr = BinaryPrimitives.ReadUInt64LittleEndian(f0.AsSpan(0x10, 8));
                    if (fpPtr == clsPtr && ReadAsciiString(fnPtr, 128).Equals(firstFieldName, StringComparison.Ordinal))
                    {
                        Layout.Il2CppClassFieldsOffset = off;
                        validSamples.Add((clsPtr, cb, info));
                        break;
                    }
                }
            }

            if (validSamples.Count > 0)
            {
                for (int off = 0x100; off <= 0x150; off += 2)
                {
                    bool allMatch = true;
                    foreach (var (_, cb, info) in validSamples)
                    {
                        ushort fc = BinaryPrimitives.ReadUInt16LittleEndian(cb.AsSpan(off, 2));
                        if (fc != info.Fields.Count)
                        {
                            allMatch = false;
                            break;
                        }
                    }
                    if (allMatch)
                    {
                        Layout.Il2CppClassFieldCountOffset = off;
                        break;
                    }
                }
            }

            if (sysObj is not null && sysObj.ClassAddress >= 0x10000UL)
            {
                byte[]? objBytes = _process.ReadBytesExact(sysObj.ClassAddress, 0x130);
                if (objBytes is not null)
                {
                    int[] sizeCandidates = { Layout.Il2CppClassFieldsOffset + 0x78, 0xF8, 0xE8, 0xF0, 0x100, 0x108 };
                    foreach (int off in sizeCandidates)
                    {
                        if (off > 0 && off + 4 <= objBytes.Length &&
                            BinaryPrimitives.ReadInt32LittleEndian(objBytes.AsSpan(off, 4)) == 0x10)
                        {
                            Layout.Il2CppClassInstanceSizeOffset = off;
                            break;
                        }
                    }
                }
            }

            Layout.Il2CppClassStaticFieldsOffset = -1;
            Layout.Il2CppStaticFieldsVerified = false;
            CalibrateIl2CppStaticFieldsStrict(sysObj, sysStr, vec3);
        }

        private void CalibrateIl2CppStaticFieldsStrict(
            UnityClassInfo? sysObj,
            UnityClassInfo? sysStr,
            UnityClassInfo? vec3)
        {
            byte[]? objBytes = sysObj is not null && sysObj.ClassAddress >= 0x10000UL
                ? _process.ReadBytesExact(sysObj.ClassAddress, 0x100)
                : null;
            byte[]? strBytes = sysStr is not null && sysStr.ClassAddress >= 0x10000UL
                ? _process.ReadBytesExact(sysStr.ClassAddress, 0x100)
                : null;
            byte[]? vecBytes = vec3 is not null && vec3.ClassAddress >= 0x10000UL
                ? _process.ReadBytesExact(vec3.ClassAddress, 0x100)
                : null;

            int emptyStrFieldOff = -1;
            if (sysStr is not null && sysStr.ClassAddress >= 0x10000UL)
            {
                UnityFieldMeta? emptyField = LoadIl2CppClassFields(sysStr)
                    .FirstOrDefault(f => f.IsStatic && f.Name.Equals("Empty", StringComparison.Ordinal));
                if (emptyField is not null && emptyField.Offset >= 0)
                    emptyStrFieldOff = emptyField.Offset;
            }

            int oneVecOff = -1;
            int upVecOff = -1;
            if (vec3 is not null && vec3.ClassAddress >= 0x10000UL)
            {
                List<UnityFieldMeta> vecFields = LoadIl2CppClassFields(vec3);
                UnityFieldMeta? fOne = vecFields.FirstOrDefault(f => f.IsStatic && f.Name.Equals("oneVector", StringComparison.Ordinal));
                UnityFieldMeta? fUp = vecFields.FirstOrDefault(f => f.IsStatic && f.Name.Equals("upVector", StringComparison.Ordinal));
                if (fOne is not null && fOne.Offset >= 0) oneVecOff = fOne.Offset;
                if (fUp is not null && fUp.Offset >= 0) upVecOff = fUp.Offset;
            }

            int startOff = Math.Max(0x88, Layout.Il2CppClassFieldsOffset + 0x18);
            for (int off = startOff; off <= 0xF0; off += 8)
            {
                if (objBytes is not null && off + 8 <= objBytes.Length)
                {
                    ulong objSf = BinaryPrimitives.ReadUInt64LittleEndian(objBytes.AsSpan(off, 8));
                    if (objSf != 0) continue;
                }

                if (vecBytes is not null && oneVecOff >= 0 && upVecOff >= 0 && off + 8 <= vecBytes.Length)
                {
                    ulong sfPtr = BinaryPrimitives.ReadUInt64LittleEndian(vecBytes.AsSpan(off, 8));
                    if (_process.IsValidUserAddress(sfPtr))
                    {
                        byte[]? bOne = _process.ReadBytesExact(sfPtr + (ulong)oneVecOff, 12);
                        byte[]? bUp = _process.ReadBytesExact(sfPtr + (ulong)upVecOff, 12);
                        if (bOne is not null && bUp is not null)
                        {
                            float ox = BinaryPrimitives.ReadSingleLittleEndian(bOne.AsSpan(0, 4));
                            float oy = BinaryPrimitives.ReadSingleLittleEndian(bOne.AsSpan(4, 4));
                            float oz = BinaryPrimitives.ReadSingleLittleEndian(bOne.AsSpan(8, 4));
                            float ux = BinaryPrimitives.ReadSingleLittleEndian(bUp.AsSpan(0, 4));
                            float uy = BinaryPrimitives.ReadSingleLittleEndian(bUp.AsSpan(4, 4));
                            float uz = BinaryPrimitives.ReadSingleLittleEndian(bUp.AsSpan(8, 4));

                            if (MathF.Abs(ox - 1f) < 0.001f && MathF.Abs(oy - 1f) < 0.001f && MathF.Abs(oz - 1f) < 0.001f &&
                                MathF.Abs(ux) < 0.001f && MathF.Abs(uy - 1f) < 0.001f && MathF.Abs(uz) < 0.001f)
                            {
                                Layout.Il2CppClassStaticFieldsOffset = off;
                                Layout.Il2CppStaticFieldsVerified = true;
                                return;
                            }
                        }
                    }
                }

                if (strBytes is not null && sysStr is not null && emptyStrFieldOff >= 0 && off + 8 <= strBytes.Length)
                {
                    ulong sfPtr = BinaryPrimitives.ReadUInt64LittleEndian(strBytes.AsSpan(off, 8));
                    if (_process.IsValidUserAddress(sfPtr) &&
                        _process.ReadPointer(sfPtr + (ulong)emptyStrFieldOff, out ulong emptyObj) &&
                        _process.IsValidUserAddress(emptyObj))
                    {
                        byte[]? strObjHdr = _process.ReadBytesExact(emptyObj, 0x14);
                        if (strObjHdr is not null)
                        {
                            ulong klass = BinaryPrimitives.ReadUInt64LittleEndian(strObjHdr.AsSpan(0, 8));
                            int len = BinaryPrimitives.ReadInt32LittleEndian(strObjHdr.AsSpan(0x10, 4));
                            if (klass == sysStr.ClassAddress && len == 0)
                            {
                                Layout.Il2CppClassStaticFieldsOffset = off;
                                Layout.Il2CppStaticFieldsVerified = true;
                                return;
                            }
                        }
                    }
                }
            }
        }

        public ulong TryRefreshClassAddress(UnityClassInfo cls)
        {
            if (cls.ClassAddress >= 0x10000UL)
                return cls.ClassAddress;

            if (Layout.Backend != UnityBackendKind.Il2Cpp ||
                cls.TypeDefIndex < 0 ||
                Layout.TypeInfoTableAddress < 0x10000UL)
                return 0;

            if (_process.ReadPointer(Layout.TypeInfoTableAddress + ((ulong)cls.TypeDefIndex * 8UL), out ulong livePtr) &&
                _process.IsValidUserAddress(livePtr))
            {
                lock (_sync)
                {
                    cls.ClassAddress = livePtr;
                    _classesByAddr[livePtr] = cls;
                }
                cls.RuntimeMetaLoaded = false;
                cls.FieldsLoaded = false;
                return livePtr;
            }

            return 0;
        }

        public void EnsureClassRuntimeMeta(UnityClassInfo cls)
        {
            if (cls.ClassAddress < 0x10000UL)
                TryRefreshClassAddress(cls);

            if (cls.RuntimeMetaLoaded) return;

            if (Layout.Backend == UnityBackendKind.Il2Cpp && cls.ClassAddress >= 0x10000UL)
            {
                byte[]? cb = _process.ReadBytesExact(cls.ClassAddress, 0x120);
                if (cb is not null)
                {
                    if (Layout.Il2CppClassParentOffset + 8 <= cb.Length)
                    {
                        ulong parentPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(Layout.Il2CppClassParentOffset, 8));
                        if (_process.IsValidUserAddress(parentPtr))
                        {
                            cls.ParentAddress = parentPtr;
                            if (_classesByAddr.TryGetValue(parentPtr, out UnityClassInfo? parentCls))
                            {
                                cls.ParentName = parentCls.Name;
                                cls.ParentTypeDefIndex = parentCls.TypeDefIndex;
                            }
                            else if (_process.ReadPointer(parentPtr + 0x10UL, out ulong pNamePtr))
                            {
                                cls.ParentName = ReadAsciiString(pNamePtr, 128);
                            }

                            cls.IsValueType = cls.ParentName.Equals("ValueType", StringComparison.Ordinal) ||
                                              cls.ParentName.Equals("Enum", StringComparison.Ordinal);
                            cls.IsEnum = cls.ParentName.Equals("Enum", StringComparison.Ordinal);
                        }
                    }

                    if (Layout.Il2CppClassInstanceSizeOffset + 4 <= cb.Length)
                    {
                        int sz = BinaryPrimitives.ReadInt32LittleEndian(cb.AsSpan(Layout.Il2CppClassInstanceSizeOffset, 4));
                        if (sz >= 0 && sz < 0x100000) cls.InstanceSize = sz;
                    }
                }
            }

            cls.RuntimeMetaLoaded = true;
            cls.IsUnityObject = ComputeIsUnityObject(cls, out bool isMb);
            cls.IsMonoBehaviour = isMb;
        }

        private bool ComputeIsUnityObject(UnityClassInfo cls, out bool isMonoBehaviour)
        {
            isMonoBehaviour = false;
            if (cls.IsValueType || cls.IsEnum) return false;

            ulong cur = cls.ClassAddress;
            for (int depth = 0; depth < 14 && _process.IsValidUserAddress(cur); depth++)
            {
                if (_monoBehaviourClassAddr != 0 && cur == _monoBehaviourClassAddr)
                {
                    isMonoBehaviour = true;
                    return true;
                }
                if (_componentClassAddr != 0 && cur == _componentClassAddr)
                    return true;
                if (_unityObjectClassAddr != 0 && cur == _unityObjectClassAddr)
                    return true;

                UnityClassInfo? info = cur == cls.ClassAddress ? cls : GetClassByAddress(cur);
                if (info is null) break;

                if (info.Name.Equals("MonoBehaviour", StringComparison.Ordinal))
                {
                    isMonoBehaviour = true;
                    return true;
                }
                if (info.Name.Equals("Component", StringComparison.Ordinal) ||
                    info.Name.Equals("ScriptableObject", StringComparison.Ordinal) ||
                    info.FullName.Equals("UnityEngine.Object", StringComparison.Ordinal))
                    return true;

                if (!info.RuntimeMetaLoaded && info != cls)
                    EnsureClassRuntimeMeta(info);

                if (info.ParentAddress < 0x10000UL || info.ParentAddress == cur) break;
                cur = info.ParentAddress;
            }

            return false;
        }

        private bool VerifyIl2CppClassName(ulong clsPtr, string expectedName, string expectedNs)
        {
            byte[]? hdr = _process.ReadBytesExact(clsPtr, 0x20);
            if (hdr is null) return false;

            ulong namePtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x10, 8));
            ulong nsPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x18, 8));

            return ReadAsciiString(namePtr, 64).Equals(expectedName, StringComparison.Ordinal) &&
                   ReadAsciiString(nsPtr, 64).Equals(expectedNs, StringComparison.Ordinal);
        }

        private List<UnityFieldMeta> LoadIl2CppClassFields(UnityClassInfo cls)
        {
            if (cls.ClassAddress < 0x10000UL)
                TryRefreshClassAddress(cls);

            if (!_process.IsValidUserAddress(cls.ClassAddress))
                return cls.Fields;

            byte[]? cb = _process.ReadBytesExact(cls.ClassAddress, 0x160);
            if (cb is null) return cls.Fields;

            ulong fieldsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(Layout.Il2CppClassFieldsOffset, 8));
            if (!_process.IsValidUserAddress(fieldsPtr))
                return cls.Fields;

            int fieldCount = cls.Fields.Count > 0
                ? cls.Fields.Count
                : (Layout.Il2CppClassFieldCountOffset + 2 <= cb.Length
                    ? BinaryPrimitives.ReadUInt16LittleEndian(cb.AsSpan(Layout.Il2CppClassFieldCountOffset, 2))
                    : 0);

            if (fieldCount <= 0 || fieldCount > 2048) fieldCount = 256;

            byte[]? rawFields = _process.ReadBytesExact(fieldsPtr, fieldCount * 0x20);
            if (rawFields is null)
            {
                rawFields = new byte[fieldCount * 0x20];
                if (!_process.ReadBytes(fieldsPtr, rawFields, rawFields.Length, out int read) || read < 0x20)
                    return cls.Fields;
                fieldCount = read / 0x20;
            }

            var liveFields = new List<UnityFieldMeta>(fieldCount);
            for (int i = 0; i < fieldCount; i++)
            {
                ReadOnlySpan<byte> f = rawFields.AsSpan(i * 0x20, 0x20);
                ulong fNamePtr = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x00, 8));
                ulong il2CppTypePtr = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x08, 8));
                ulong fParent = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x10, 8));
                int fOffset = BinaryPrimitives.ReadInt32LittleEndian(f.Slice(0x18, 4));

                if (fParent != cls.ClassAddress) break;

                string fName = ReadAsciiString(fNamePtr, 128);
                if (string.IsNullOrWhiteSpace(fName)) continue;

                UnityFieldMeta meta = DecodeMonoOrIl2CppType(il2CppTypePtr, fName, cls.Name, fOffset, isMono: false);
                liveFields.Add(meta);
            }

            return liveFields.Count > 0 ? liveFields : cls.Fields;
        }

        private ulong ReadIl2CppStaticFieldsAddress(ulong clsPtr)
        {
            if (!Layout.Il2CppStaticFieldsVerified || Layout.Il2CppClassStaticFieldsOffset < 0)
                return 0;
            if (!_process.IsValidUserAddress(clsPtr)) return 0;

            if (_process.ReadPointer(clsPtr + (ulong)Layout.Il2CppClassStaticFieldsOffset, out ulong ptr) &&
                _process.IsValidUserAddress(ptr))
            {
                return ptr;
            }
            return 0;
        }

        public IReadOnlyList<UnityClassInfo> GetAllClasses()
        {
            lock (_sync) return _allClasses.ToList();
        }

        public UnityClassInfo? GetClassByAddress(ulong classAddress)
        {
            if (classAddress < 0x10000UL) return null;
            lock (_sync)
            {
                if (_classesByAddr.TryGetValue(classAddress, out UnityClassInfo? found))
                    return found;
            }

            return TryReadLiveClassOnDemand(classAddress);
        }

        public UnityClassInfo? GetClassByTypeDefIndex(int typeDefIndex)
        {
            if (typeDefIndex < 0) return null;
            UnityClassInfo? info;
            lock (_sync)
            {
                _classesByTypeDef.TryGetValue(typeDefIndex, out info);
            }
            if (info is not null && info.ClassAddress < 0x10000UL)
                TryRefreshClassAddress(info);
            return info;
        }

        public UnityClassInfo? ResolveHeaderToClass(ulong headerPtr)
        {
            if (headerPtr < 0x10000UL || (headerPtr & 7UL) != 0) return null;

            if (Layout.Backend == UnityBackendKind.Il2Cpp)
            {
                lock (_sync)
                {
                    if (_classesByAddr.TryGetValue(headerPtr, out UnityClassInfo? exact))
                        return exact;
                }
                return null;
            }

            lock (_sync)
            {
                if (_monoVTableToClass.TryGetValue(headerPtr, out UnityClassInfo? cached))
                    return cached;
            }

            if (_process.ReadPointer(headerPtr, out ulong monoClass))
            {
                lock (_sync)
                {
                    if (_classesByAddr.TryGetValue(monoClass, out UnityClassInfo? byCls))
                    {
                        _monoVTableToClass[headerPtr] = byCls;
                        return byCls;
                    }
                }
            }

            return null;
        }

        public UnityClassInfo? FindClass(string fullOrShortName)
        {
            if (string.IsNullOrWhiteSpace(fullOrShortName)) return null;
            string clean = fullOrShortName.Trim();

            lock (_sync)
            {
                if (_classesByFullName.TryGetValue(clean, out UnityClassInfo? exact))
                    return exact;

                if (_classesByShortName.TryGetValue(clean, out List<UnityClassInfo>? list) && list.Count > 0)
                    return list.FirstOrDefault(c => c.IsGameScript) ?? list[0];
            }
            return null;
        }

        public List<UnityClassInfo> SearchClasses(string query, int maxResults = 200, bool gameScriptsFirst = true)
        {
            string q = (query ?? string.Empty).Trim();
            List<UnityClassInfo> snapshot;
            lock (_sync) snapshot = _allClasses.ToList();

            IEnumerable<UnityClassInfo> filtered = string.IsNullOrEmpty(q)
                ? snapshot.Where(c => c.ClassAddress >= 0x10000UL)
                : snapshot.Where(c =>
                    c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    c.FullName.Contains(q, StringComparison.OrdinalIgnoreCase));

            if (gameScriptsFirst)
            {
                filtered = filtered
                    .OrderByDescending(c => c.IsGameScript)
                    .ThenByDescending(c => c.ClassAddress >= 0x10000UL)
                    .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase);
            }

            return filtered.Take(maxResults).ToList();
        }

        public bool IsDerivedFrom(UnityClassInfo cls, ulong baseClassAddr)
        {
            if (baseClassAddr < 0x10000UL) return false;
            EnsureClassRuntimeMeta(cls);

            ulong cur = cls.ParentAddress;
            for (int depth = 0; depth < 12 && _process.IsValidUserAddress(cur); depth++)
            {
                if (cur == baseClassAddr) return true;
                UnityClassInfo? next = GetClassByAddress(cur);
                if (next is null) break;
                EnsureClassRuntimeMeta(next);
                if (next.ParentAddress == cur) break;
                cur = next.ParentAddress;
            }
            return false;
        }

        public bool IsUnityObjectClass(UnityClassInfo cls)
        {
            EnsureClassRuntimeMeta(cls);
            return cls.IsUnityObject;
        }

        public ulong ReadUnityNativeObjectPtr(ulong managedInstance)
        {
            if (!_process.IsValidUserAddress(managedInstance)) return 0;
            if (_process.ReadPointer(managedInstance + 0x10UL, out ulong nativePtr) &&
                _process.IsValidUserAddress(nativePtr))
            {
                return nativePtr;
            }
            return 0;
        }

        public bool TryReadManagedUnityObjectName(ulong managedInstance, bool isComponent, out string name)
        {
            name = string.Empty;
            ulong nativePtr = ReadUnityNativeObjectPtr(managedInstance);
            if (nativePtr < 0x10000UL) return false;

            if (isComponent)
            {
                if (Layout.NativeComponentGameObjectOffset > 0 &&
                    _process.ReadPointer(nativePtr + (ulong)Layout.NativeComponentGameObjectOffset, out ulong cachedGo) &&
                    _process.IsValidUserAddress(cachedGo) &&
                    ReadNativeObjectNamePublic(cachedGo, out name))
                {
                    return true;
                }

                ulong[] goOffs = { 0x30UL, 0x38UL, 0x28UL };
                for (int i = 0; i < goOffs.Length; i++)
                {
                    if (_process.ReadPointer(nativePtr + goOffs[i], out ulong goPtr) &&
                        _process.IsValidUserAddress(goPtr) &&
                        ReadNativeObjectNamePublic(goPtr, out name))
                    {
                        return true;
                    }
                }
            }

            return ReadNativeObjectNamePublic(nativePtr, out name);
        }

        public bool ReadNativeObjectNamePublic(ulong nativeObjPtr, out string name)
        {
            name = string.Empty;
            if (!_process.IsValidUserAddress(nativeObjPtr)) return false;

            if (Layout.NativeObjectNameOffset > 0 &&
                _process.ReadPointer(nativeObjPtr + (ulong)Layout.NativeObjectNameOffset, out ulong knownPtr) &&
                _process.IsValidUserAddress(knownPtr))
            {
                string ks = ReadAsciiString(knownPtr, 96);
                if (IsPlausibleObjectName(ks))
                {
                    name = ks;
                    return true;
                }
            }

            int[] nameOffs = { 0x60, 0x68, 0x58 };
            for (int i = 0; i < nameOffs.Length; i++)
            {
                if (_process.ReadPointer(nativeObjPtr + (ulong)nameOffs[i], out ulong strPtr) &&
                    _process.IsValidUserAddress(strPtr))
                {
                    string s = ReadAsciiString(strPtr, 96);
                    if (IsPlausibleObjectName(s))
                    {
                        Layout.NativeObjectNameOffset = nameOffs[i];
                        name = s;
                        return true;
                    }
                }
            }
            return false;
        }

        public bool TryReadSiblingComponents(
            ulong managedComponent,
            out ulong nativeGameObject,
            out string gameObjectName,
            out List<(ulong ManagedAddress, ulong ClassAddress, string ClassName)> siblingScripts)
        {
            nativeGameObject = 0;
            gameObjectName = string.Empty;
            siblingScripts = new List<(ulong, ulong, string)>();

            ulong nativeComp = ReadUnityNativeObjectPtr(managedComponent);
            if (nativeComp < 0x10000UL) return false;

            int[] goOffs = Layout.NativeComponentGameObjectOffset > 0
                ? new[] { Layout.NativeComponentGameObjectOffset, 0x30, 0x38, 0x28 }
                : new[] { 0x30, 0x38, 0x28 };

            int[] arrOffs = Layout.NativeGameObjectComponentsOffset > 0
                ? new[] { Layout.NativeGameObjectComponentsOffset, 0x30, 0x38, 0x28 }
                : new[] { 0x30, 0x38, 0x28 };

            var seenGoOff = new HashSet<int>();
            foreach (int gOff in goOffs)
            {
                if (!seenGoOff.Add(gOff)) continue;
                if (!_process.ReadPointer(nativeComp + (ulong)gOff, out ulong goPtr) ||
                    !_process.IsValidUserAddress(goPtr) || goPtr == nativeComp)
                    continue;

                var seenArrOff = new HashSet<int>();
                foreach (int aOff in arrOffs)
                {
                    if (!seenArrOff.Add(aOff)) continue;
                    if (!TryReadNativeGameObjectComponentList(goPtr, aOff, nativeComp, out bool containsSelf, out var scripts))
                        continue;

                    if (!containsSelf) continue;

                    Layout.NativeComponentGameObjectOffset = gOff;
                    Layout.NativeGameObjectComponentsOffset = aOff;
                    nativeGameObject = goPtr;
                    ReadNativeObjectNamePublic(goPtr, out gameObjectName);
                    siblingScripts = scripts;
                    return true;
                }
            }

            return false;
        }

        private bool TryReadNativeGameObjectComponentList(
            ulong goPtr,
            int compArrayOffset,
            ulong expectedNativeComp,
            out bool containsExpected,
            out List<(ulong ManagedAddress, ulong ClassAddress, string ClassName)> managedScripts)
        {
            containsExpected = false;
            managedScripts = new List<(ulong, ulong, string)>();

            byte[]? compArr = _process.ReadBytesExact(goPtr + (ulong)compArrayOffset, 0x18);
            if (compArr is null) return false;

            ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(compArr.AsSpan(0, 8));
            ulong cap = BinaryPrimitives.ReadUInt64LittleEndian(compArr.AsSpan(0x08, 8));
            ulong count = BinaryPrimitives.ReadUInt64LittleEndian(compArr.AsSpan(0x10, 8));

            if (!_process.IsValidUserAddress(dataPtr) || count == 0 || count > 128 || cap < count || cap > 512)
                return false;

            byte[]? pairs = _process.ReadBytesExact(dataPtr, (int)(count * 16));
            if (pairs is null) return false;

            for (int i = 0; i < (int)count; i++)
            {
                ulong nComp = BinaryPrimitives.ReadUInt64LittleEndian(pairs.AsSpan(i * 16 + 8, 8));
                if (!_process.IsValidUserAddress(nComp)) continue;

                if (expectedNativeComp != 0 && nComp == expectedNativeComp)
                    containsExpected = true;

                if (!_process.ReadPointer(nComp + 0x28UL, out ulong mObj) || !_process.IsValidUserAddress(mObj))
                    continue;

                ulong clsAddr = ReadObjectClassAddress(mObj);
                UnityClassInfo? cls = GetClassByAddress(clsAddr);
                if (cls is null) continue;

                managedScripts.Add((mObj, cls.ClassAddress, cls.Name));
            }

            return true;
        }

        public bool TryReadEnumUnderlyingInfo(UnityClassInfo enumCls, out UnityFieldKind underlyingKind, out int byteSize)
        {
            underlyingKind = UnityFieldKind.Int32;
            byteSize = 4;

            if (!enumCls.IsEnum) return false;

            if (enumCls.EnumUnderlyingKind != UnityFieldKind.Unknown)
            {
                underlyingKind = enumCls.EnumUnderlyingKind;
                byteSize = enumCls.EnumByteSize;
                return true;
            }

            if (enumCls.ClassAddress < 0x10000UL)
                TryRefreshClassAddress(enumCls);

            if (enumCls.ClassAddress < 0x10000UL) return false;

            bool isMono = Layout.Backend == UnityBackendKind.Mono;
            byte[]? cb = _process.ReadBytesExact(enumCls.ClassAddress, isMono ? 0x120 : 0x160);
            if (cb is null) return false;

            int fieldsOff = isMono ? Layout.MonoClassFieldsOffset : Layout.Il2CppClassFieldsOffset;
            ulong fieldsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(fieldsOff, 8));
            if (!_process.IsValidUserAddress(fieldsPtr)) return false;

            byte[]? raw = _process.ReadBytesExact(fieldsPtr, 0x20 * 4);
            if (raw is null) return false;

            for (int i = 0; i < 4; i++)
            {
                ReadOnlySpan<byte> f = raw.AsSpan(i * 0x20, 0x20);
                ulong fParent = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x10, 8));
                if (fParent != enumCls.ClassAddress) break;

                ulong namePtr = isMono
                    ? BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x08, 8))
                    : BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x00, 8));

                if (!ReadAsciiString(namePtr, 32).Equals("value__", StringComparison.Ordinal))
                    continue;

                ulong typePtr = isMono
                    ? BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x00, 8))
                    : BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x08, 8));

                byte[]? tb = _process.ReadBytesExact(typePtr + 10UL, 1);
                if (tb is null) break;

                (underlyingKind, byteSize) = tb[0] switch
                {
                    0x04 => (UnityFieldKind.Int8, 1),
                    0x05 => (UnityFieldKind.Byte, 1),
                    0x06 => (UnityFieldKind.Int16, 2),
                    0x07 => (UnityFieldKind.UInt16, 2),
                    0x08 => (UnityFieldKind.Int32, 4),
                    0x09 => (UnityFieldKind.UInt32, 4),
                    0x0A => (UnityFieldKind.Int64, 8),
                    0x0B => (UnityFieldKind.UInt64, 8),
                    _ => (UnityFieldKind.Int32, 4)
                };

                enumCls.EnumUnderlyingKind = underlyingKind;
                enumCls.EnumByteSize = byteSize;
                return true;
            }

            enumCls.EnumUnderlyingKind = UnityFieldKind.Int32;
            enumCls.EnumByteSize = 4;
            return false;
        }

        public Dictionary<ulong, UnityClassInfo> BuildLiveHeaderLookup(
            IEnumerable<UnityClassInfo> candidateClasses,
            CancellationToken ct = default)
        {
            var map = new Dictionary<ulong, UnityClassInfo>(2048);
            bool isMono = Layout.Backend == UnityBackendKind.Mono;

            foreach (UnityClassInfo cls in candidateClasses)
            {
                if (ct.IsCancellationRequested) break;
                if (cls.ClassAddress < 0x10000UL || cls.IsValueType || cls.IsEnum) continue;

                ulong headerPtr = isMono ? GetMonoVTableAddress(cls) : cls.ClassAddress;
                if (headerPtr >= 0x10000UL)
                    map[headerPtr] = cls;
            }

            return map;
        }

        public ulong ReadObjectClassAddress(ulong instanceAddress)
        {
            if (!_process.IsValidUserAddress(instanceAddress)) return 0;
            if (!_process.ReadPointer(instanceAddress, out ulong firstPtr) || !_process.IsValidUserAddress(firstPtr))
                return 0;

            if (Layout.Backend == UnityBackendKind.Mono)
            {
                if (_process.ReadPointer(firstPtr, out ulong monoClass) && _process.IsValidUserAddress(monoClass))
                    return monoClass;
                return 0;
            }

            return firstPtr;
        }

        public ulong RefreshStaticFieldsAddress(UnityClassInfo cls)
        {
            if (cls.ClassAddress < 0x10000UL)
                TryRefreshClassAddress(cls);
            if (cls.ClassAddress < 0x10000UL) return 0;

            ulong addr = Layout.Backend == UnityBackendKind.Mono
                ? ReadMonoStaticFieldsAddress(cls)
                : ReadIl2CppStaticFieldsAddress(cls.ClassAddress);

            cls.StaticFieldsAddress = addr;
            return addr;
        }

        public List<UnityFieldMeta> GetFields(UnityClassInfo cls, bool includeInherited = true)
        {
            var collected = new List<UnityFieldMeta>();
            var visited = new HashSet<ulong>();
            UnityClassInfo? cur = cls;
            int depth = 0;

            while (cur is not null && depth++ < 16)
            {
                if (cur.ClassAddress < 0x10000UL)
                    TryRefreshClassAddress(cur);

                if (cur.ClassAddress >= 0x10000UL && !visited.Add(cur.ClassAddress))
                    break;

                EnsureClassRuntimeMeta(cur);

                if (!cur.FieldsLoaded)
                {
                    List<UnityFieldMeta> loaded = Layout.Backend == UnityBackendKind.Mono
                        ? LoadMonoClassFields(cur)
                        : LoadIl2CppClassFields(cur);

                    lock (_sync)
                    {
                        cur.Fields = loaded;
                        cur.FieldsLoaded = true;
                    }
                }

                collected.AddRange(cur.Fields);

                if (!includeInherited) break;
                if (cur.ParentName.Equals("Object", StringComparison.Ordinal) ||
                    cur.ParentName.Equals("ValueType", StringComparison.Ordinal) ||
                    cur.ParentAddress < 0x10000UL)
                {
                    break;
                }

                cur = GetClassByAddress(cur.ParentAddress);
            }

            return collected
                .OrderBy(f => f.IsStatic ? 0 : 1)
                .ThenBy(f => f.Offset)
                .ToList();
        }

        public List<UnityFieldMeta> GetStaticFieldsFast(UnityClassInfo cls, bool skipReadOnlyPrimitives = true)
        {
            var statics = new List<UnityFieldMeta>();
            if (!_process.IsValidUserAddress(cls.ClassAddress)) return statics;

            if (cls.FieldsLoaded)
            {
                for (int i = 0; i < cls.Fields.Count; i++)
                {
                    UnityFieldMeta f = cls.Fields[i];
                    if (!f.IsStatic || f.IsConst || f.HasFieldRva || f.Offset < 0 || f.Offset > 0x4000)
                        continue;
                    if (skipReadOnlyPrimitives && f.IsReadOnly && f.Kind != UnityFieldKind.Class)
                        continue;
                    statics.Add(f);
                }
                return statics;
            }

            bool isMono = Layout.Backend == UnityBackendKind.Mono;
            byte[]? cb = _process.ReadBytesExact(cls.ClassAddress, isMono ? 0x120 : 0x160);
            if (cb is null) return statics;

            int fieldsOff = isMono ? Layout.MonoClassFieldsOffset : Layout.Il2CppClassFieldsOffset;
            ulong fieldsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(fieldsOff, 8));
            if (!_process.IsValidUserAddress(fieldsPtr)) return statics;

            int fieldCount = isMono
                ? BinaryPrimitives.ReadInt32LittleEndian(cb.AsSpan(Layout.MonoClassFieldCountOffset, 4))
                : (cls.Fields.Count > 0
                    ? cls.Fields.Count
                    : BinaryPrimitives.ReadUInt16LittleEndian(cb.AsSpan(Layout.Il2CppClassFieldCountOffset, 2)));

            if (fieldCount <= 0 || fieldCount > 512) return statics;

            byte[]? rawFields = _process.ReadBytesExact(fieldsPtr, fieldCount * 0x20);
            if (rawFields is null) return statics;

            for (int i = 0; i < fieldCount; i++)
            {
                ReadOnlySpan<byte> f = rawFields.AsSpan(i * 0x20, 0x20);
                ulong fParent = BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x10, 8));
                if (fParent != cls.ClassAddress) break;

                int fOffset = BinaryPrimitives.ReadInt32LittleEndian(f.Slice(0x18, 4));
                if (fOffset < 0 || fOffset > 0x4000) continue;

                ulong typePtr = isMono
                    ? BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x00, 8))
                    : BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x08, 8));

                if (!_process.IsValidUserAddress(typePtr)) continue;

                byte[]? typeHdr = _process.ReadBytesExact(typePtr + 8UL, 3);
                if (typeHdr is null) continue;

                ushort attrs = BinaryPrimitives.ReadUInt16LittleEndian(typeHdr.AsSpan(0, 2));
                byte typeEnum = typeHdr[2];

                if ((attrs & FieldAttrStatic) == 0 ||
                    (attrs & FieldAttrLiteral) != 0 ||
                    (attrs & FieldAttrHasFieldRva) != 0)
                    continue;

                if (skipReadOnlyPrimitives && (attrs & FieldAttrInitOnly) != 0 &&
                    typeEnum != 0x12 && typeEnum != 0x15 && typeEnum != 0x1C)
                    continue;

                ulong namePtr = isMono
                    ? BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x08, 8))
                    : BinaryPrimitives.ReadUInt64LittleEndian(f.Slice(0x00, 8));

                string fName = ReadAsciiString(namePtr, 128);
                if (string.IsNullOrWhiteSpace(fName)) continue;

                if (fName.StartsWith('<') && !fName.EndsWith(">k__BackingField", StringComparison.Ordinal))
                    continue;

                statics.Add(DecodeMonoOrIl2CppType(typePtr, fName, cls.Name, fOffset, isMono));
            }

            return statics;
        }

        private UnityFieldMeta DecodeMonoOrIl2CppType(
            ulong typePtr,
            string fieldName,
            string ownerClassName,
            int offset,
            bool isMono,
            int recursionDepth = 0)
        {
            var meta = new UnityFieldMeta
            {
                Name = fieldName,
                OwnerClassName = ownerClassName,
                Offset = offset
            };

            if (recursionDepth > 2 || !_process.IsValidUserAddress(typePtr)) return meta;

            byte[]? tb = _process.ReadBytesExact(typePtr, 16);
            if (tb is null) return meta;

            ulong data = BinaryPrimitives.ReadUInt64LittleEndian(tb.AsSpan(0, 8));
            ushort attrs = BinaryPrimitives.ReadUInt16LittleEndian(tb.AsSpan(8, 2));
            byte typeEnum = tb[10];

            meta.IsStatic = (attrs & FieldAttrStatic) != 0;
            meta.IsReadOnly = (attrs & FieldAttrInitOnly) != 0;
            meta.IsConst = (attrs & FieldAttrLiteral) != 0;
            meta.HasFieldRva = (attrs & FieldAttrHasFieldRva) != 0;
            meta.RawTypeEnum = typeEnum;

            switch (typeEnum)
            {
                case 0x02: meta.Kind = UnityFieldKind.Bool; meta.TypeName = "bool"; break;
                case 0x03: meta.Kind = UnityFieldKind.Char; meta.TypeName = "char"; break;
                case 0x04: meta.Kind = UnityFieldKind.Int8; meta.TypeName = "sbyte"; break;
                case 0x05: meta.Kind = UnityFieldKind.Byte; meta.TypeName = "byte"; break;
                case 0x06: meta.Kind = UnityFieldKind.Int16; meta.TypeName = "short"; break;
                case 0x07: meta.Kind = UnityFieldKind.UInt16; meta.TypeName = "ushort"; break;
                case 0x08: meta.Kind = UnityFieldKind.Int32; meta.TypeName = "int"; break;
                case 0x09: meta.Kind = UnityFieldKind.UInt32; meta.TypeName = "uint"; break;
                case 0x0A: meta.Kind = UnityFieldKind.Int64; meta.TypeName = "long"; break;
                case 0x0B: meta.Kind = UnityFieldKind.UInt64; meta.TypeName = "ulong"; break;
                case 0x0C: meta.Kind = UnityFieldKind.Float; meta.TypeName = "float"; break;
                case 0x0D: meta.Kind = UnityFieldKind.Double; meta.TypeName = "double"; break;
                case 0x0E: meta.Kind = UnityFieldKind.String; meta.TypeName = "string"; break;
                case 0x18:
                case 0x19: meta.Kind = UnityFieldKind.IntPtr; meta.TypeName = "IntPtr"; break;
                case 0x1C: meta.Kind = UnityFieldKind.Class; meta.TypeName = "object"; break;

                case 0x11:
                case 0x12:
                    {
                        UnityClassInfo? targetCls = ResolveTypeDataToClass(data, isMono);
                        if (targetCls is not null)
                        {
                            EnsureClassRuntimeMeta(targetCls);
                            meta.TargetClassAddress = targetCls.ClassAddress;
                            meta.TargetTypeDefIndex = targetCls.TypeDefIndex;
                            meta.TypeName = targetCls.Name;

                            if (targetCls.IsEnum)
                            {
                                meta.Kind = UnityFieldKind.Enum;
                                TryReadEnumUnderlyingInfo(targetCls, out UnityFieldKind uKind, out int eSz);
                                meta.EnumUnderlyingKind = uKind;
                                meta.EnumByteSize = eSz;
                            }
                            else
                            {
                                meta.Kind = typeEnum == 0x11 ? UnityFieldKind.Struct : UnityFieldKind.Class;
                            }
                        }
                        else
                        {
                            meta.Kind = typeEnum == 0x11 ? UnityFieldKind.Struct : UnityFieldKind.Class;
                            meta.TypeName = typeEnum == 0x11 ? "struct" : "object";
                        }
                        break;
                    }

                case 0x1D:
                    meta.Kind = UnityFieldKind.Array;
                    meta.TypeName = "Array";
                    PopulateArrayElementMeta(meta, data, isMultiDim: false, isMono, recursionDepth);
                    break;

                case 0x14:
                    meta.Kind = UnityFieldKind.Array;
                    meta.TypeName = "Array";
                    PopulateArrayElementMeta(meta, data, isMultiDim: true, isMono, recursionDepth);
                    break;

                case 0x15:
                    meta.Kind = UnityFieldKind.Class;
                    meta.TypeName = "Generic";
                    PopulateGenericInstMeta(meta, data, isMono, recursionDepth);
                    break;

                default:
                    meta.Kind = UnityFieldKind.Unknown;
                    meta.TypeName = $"type_0x{typeEnum:X2}";
                    break;
            }

            return meta;
        }

        private void PopulateArrayElementMeta(
            UnityFieldMeta meta,
            ulong data,
            bool isMultiDim,
            bool isMono,
            int recursionDepth)
        {
            if (!_process.IsValidUserAddress(data)) return;

            if (isMono)
            {
                ulong elemClsPtr = data;
                if (isMultiDim && !_process.ReadPointer(data, out elemClsPtr)) return;

                UnityClassInfo? elemCls = GetClassByAddress(elemClsPtr);
                if (elemCls is not null)
                    AssignElementMetaFromClass(meta, elemCls);
            }
            else
            {
                ulong elemTypePtr = data;
                if (isMultiDim && !_process.ReadPointer(data, out elemTypePtr)) return;

                UnityFieldMeta inner = DecodeMonoOrIl2CppType(elemTypePtr, string.Empty, meta.OwnerClassName, 0, isMono: false, recursionDepth + 1);
                AssignElementMetaFromDecodedType(meta, inner);
            }
        }

        private void PopulateGenericInstMeta(
            UnityFieldMeta meta,
            ulong genericClassPtr,
            bool isMono,
            int recursionDepth)
        {
            if (!_process.IsValidUserAddress(genericClassPtr)) return;

            byte[]? gcBytes = _process.ReadBytesExact(genericClassPtr, 0x20);
            if (gcBytes is null) return;

            ulong slot0 = BinaryPrimitives.ReadUInt64LittleEndian(gcBytes.AsSpan(0x00, 8));
            ulong classInstPtr = BinaryPrimitives.ReadUInt64LittleEndian(gcBytes.AsSpan(0x08, 8));
            ulong cachedClassPtr = BinaryPrimitives.ReadUInt64LittleEndian(gcBytes.AsSpan(0x18, 8));

            UnityClassInfo? genCls = null;
            if (!isMono && _process.IsValidUserAddress(cachedClassPtr))
                genCls = GetClassByAddress(cachedClassPtr);

            if (genCls is null)
            {
                uint low32 = (uint)(slot0 & 0xFFFFFFFFUL);
                if (!isMono && !_process.IsValidUserAddress(slot0) && low32 < (uint)_il2CppTypeDefCount)
                    genCls = ResolveTypeDataToClass(low32, isMono: false);
                else
                    genCls = ResolveTypeDataToClass(slot0, isMono);
            }

            if (genCls is null && !isMono && _process.IsValidUserAddress(slot0) &&
                _process.ReadPointer(slot0, out ulong innerTypeData))
            {
                genCls = ResolveTypeDataToClass(innerTypeData, isMono: false);
            }

            string baseGenericName = string.Empty;
            if (genCls is not null)
            {
                EnsureClassRuntimeMeta(genCls);
                meta.TargetClassAddress = genCls.ClassAddress;
                meta.TargetTypeDefIndex = genCls.TypeDefIndex;
                baseGenericName = genCls.Name;
                meta.TypeName = genCls.Name;

                if (genCls.IsValueType && !genCls.IsEnum)
                    meta.Kind = UnityFieldKind.Struct;
                else if (genCls.Name.StartsWith("List`1", StringComparison.Ordinal))
                    meta.Kind = UnityFieldKind.List;
                else if (genCls.Name.StartsWith("Dictionary`2", StringComparison.Ordinal))
                    meta.Kind = UnityFieldKind.Dictionary;
            }

            if (!_process.IsValidUserAddress(classInstPtr)) return;

            List<UnityFieldMeta> typeArgs = ReadGenericInstTypeArgs(classInstPtr, meta.OwnerClassName, isMono, recursionDepth);
            if (typeArgs.Count == 0) return;

            if (meta.Kind == UnityFieldKind.List)
            {
                AssignElementMetaFromDecodedType(meta, typeArgs[0]);
            }
            else if (meta.Kind == UnityFieldKind.Dictionary && typeArgs.Count >= 2)
            {
                UnityFieldMeta keyMeta = typeArgs[0];
                UnityFieldMeta valMeta = typeArgs[1];

                meta.KeyKind = keyMeta.Kind;
                meta.KeyTypeName = keyMeta.DisplayType;
                meta.KeyClassAddress = keyMeta.TargetClassAddress;
                meta.KeySize = ComputeElementStride(keyMeta.Kind, keyMeta.TargetClassAddress, keyMeta.EnumByteSize);

                AssignElementMetaFromDecodedType(meta, valMeta);
            }
            else if (!string.IsNullOrWhiteSpace(baseGenericName))
            {
                int tick = baseGenericName.IndexOf('`');
                string cleanBase = tick > 0 ? baseGenericName[..tick] : baseGenericName;
                meta.TypeName = $"{cleanBase}<{string.Join(", ", typeArgs.Select(a => a.DisplayType))}>";
            }
        }

        private List<UnityFieldMeta> ReadGenericInstTypeArgs(
            ulong classInstPtr,
            string ownerClassName,
            bool isMono,
            int recursionDepth)
        {
            var args = new List<UnityFieldMeta>(2);
            byte[]? instBytes = _process.ReadBytesExact(classInstPtr, 0x20);
            if (instBytes is null) return args;

            if (!isMono)
            {
                uint argc = BinaryPrimitives.ReadUInt32LittleEndian(instBytes.AsSpan(0x00, 4));
                ulong argv = BinaryPrimitives.ReadUInt64LittleEndian(instBytes.AsSpan(0x08, 8));
                if (argc == 0 || argc > 6 || !_process.IsValidUserAddress(argv)) return args;

                byte[]? ptrs = _process.ReadBytesExact(argv, (int)(argc * 8));
                if (ptrs is null) return args;

                for (int i = 0; i < (int)argc; i++)
                {
                    ulong argTypePtr = BinaryPrimitives.ReadUInt64LittleEndian(ptrs.AsSpan(i * 8, 8));
                    args.Add(DecodeMonoOrIl2CppType(argTypePtr, string.Empty, ownerClassName, 0, isMono: false, recursionDepth + 1));
                }
            }
            else
            {
                uint argc = BinaryPrimitives.ReadUInt32LittleEndian(instBytes.AsSpan(0x04, 4)) & 0x3FFFFFu;
                if (argc == 0 || argc > 6) return args;

                byte[]? ptrs = _process.ReadBytesExact(classInstPtr + 0x08UL, (int)(argc * 8));
                if (ptrs is null) return args;

                for (int i = 0; i < (int)argc; i++)
                {
                    ulong argTypePtr = BinaryPrimitives.ReadUInt64LittleEndian(ptrs.AsSpan(i * 8, 8));
                    args.Add(DecodeMonoOrIl2CppType(argTypePtr, string.Empty, ownerClassName, 0, isMono: true, recursionDepth + 1));
                }
            }

            return args;
        }

        private void AssignElementMetaFromDecodedType(UnityFieldMeta container, UnityFieldMeta inner)
        {
            container.ElementKind = inner.Kind;
            container.ElementTypeName = inner.DisplayType;
            container.ElementClassAddress = inner.TargetClassAddress;
            container.ElementTypeDefIndex = inner.TargetTypeDefIndex;
            container.ElementSize = ComputeElementStride(inner.Kind, inner.TargetClassAddress, inner.EnumByteSize);
        }

        private void AssignElementMetaFromClass(UnityFieldMeta container, UnityClassInfo elemCls)
        {
            EnsureClassRuntimeMeta(elemCls);
            int enumSz = 4;
            if (elemCls.IsEnum)
                TryReadEnumUnderlyingInfo(elemCls, out _, out enumSz);

            (UnityFieldKind kind, string name, int size) = elemCls.FullName switch
            {
                "System.Boolean" => (UnityFieldKind.Bool, "bool", 1),
                "System.Byte" => (UnityFieldKind.Byte, "byte", 1),
                "System.SByte" => (UnityFieldKind.Int8, "sbyte", 1),
                "System.Char" => (UnityFieldKind.Char, "char", 2),
                "System.Int16" => (UnityFieldKind.Int16, "short", 2),
                "System.UInt16" => (UnityFieldKind.UInt16, "ushort", 2),
                "System.Int32" => (UnityFieldKind.Int32, "int", 4),
                "System.UInt32" => (UnityFieldKind.UInt32, "uint", 4),
                "System.Int64" => (UnityFieldKind.Int64, "long", 8),
                "System.UInt64" => (UnityFieldKind.UInt64, "ulong", 8),
                "System.Single" => (UnityFieldKind.Float, "float", 4),
                "System.Double" => (UnityFieldKind.Double, "double", 8),
                "System.String" => (UnityFieldKind.String, "string", 8),
                _ => elemCls.IsEnum
                    ? (UnityFieldKind.Enum, elemCls.Name, enumSz)
                    : (elemCls.IsValueType
                        ? (UnityFieldKind.Struct, elemCls.Name, Math.Max(4, elemCls.InstanceSize > 0x10 ? elemCls.InstanceSize - 0x10 : elemCls.InstanceSize))
                        : (UnityFieldKind.Class, elemCls.Name, 8))
            };

            container.ElementKind = kind;
            container.ElementTypeName = name;
            container.ElementClassAddress = elemCls.ClassAddress;
            container.ElementTypeDefIndex = elemCls.TypeDefIndex;
            container.ElementSize = size;
        }

        private int ComputeElementStride(UnityFieldKind kind, ulong elemClassAddr, int enumByteSize = 4)
        {
            switch (kind)
            {
                case UnityFieldKind.Bool:
                case UnityFieldKind.Byte:
                case UnityFieldKind.Int8:
                    return 1;
                case UnityFieldKind.Char:
                case UnityFieldKind.Int16:
                case UnityFieldKind.UInt16:
                    return 2;
                case UnityFieldKind.Int32:
                case UnityFieldKind.UInt32:
                case UnityFieldKind.Float:
                    return 4;
                case UnityFieldKind.Enum:
                    return enumByteSize is 1 or 2 or 4 or 8 ? enumByteSize : 4;
                case UnityFieldKind.Int64:
                case UnityFieldKind.UInt64:
                case UnityFieldKind.Double:
                case UnityFieldKind.IntPtr:
                case UnityFieldKind.String:
                case UnityFieldKind.Class:
                case UnityFieldKind.Array:
                case UnityFieldKind.List:
                case UnityFieldKind.Dictionary:
                    return 8;
                case UnityFieldKind.Struct:
                    if (elemClassAddr >= 0x10000UL)
                    {
                        UnityClassInfo? cls = GetClassByAddress(elemClassAddr);
                        if (cls is not null)
                        {
                            EnsureClassRuntimeMeta(cls);
                            if (cls.InstanceSize > 0x10) return cls.InstanceSize - 0x10;
                            if (cls.InstanceSize > 0) return cls.InstanceSize;
                        }
                    }
                    return 12;
                default:
                    return 8;
            }
        }

        private UnityClassInfo? ResolveTypeDataToClass(ulong data, bool isMono)
        {
            if (isMono)
                return _process.IsValidUserAddress(data) ? GetClassByAddress(data) : null;

            if (data < (ulong)_il2CppTypeDefCount)
            {
                lock (_sync)
                {
                    if (_classesByTypeDef.TryGetValue((int)data, out UnityClassInfo? byIdx))
                        return byIdx;
                }
            }

            if (!_process.IsValidUserAddress(data))
                return null;

            lock (_sync)
            {
                if (_classesByAddr.TryGetValue(data, out UnityClassInfo? byAddr))
                    return byAddr;
            }

            if (Layout.MetadataHeaderAddress >= 0x10000UL && _il2CppTypeDefStride > 0)
            {
                ulong tableBase = Layout.MetadataHeaderAddress + (ulong)_il2CppTypeDefOffset;
                ulong tableEnd = tableBase + ((ulong)_il2CppTypeDefCount * (ulong)_il2CppTypeDefStride);
                if (data >= tableBase && data < tableEnd)
                {
                    ulong rel = data - tableBase;
                    if (rel % (ulong)_il2CppTypeDefStride == 0)
                    {
                        int idx = (int)(rel / (ulong)_il2CppTypeDefStride);
                        lock (_sync)
                        {
                            if (_classesByTypeDef.TryGetValue(idx, out UnityClassInfo? byPtr))
                                return byPtr;
                        }
                    }
                }
            }

            if (_il2CppMetaBytes is not null && _il2CppTypeDefStride > 0)
            {
                byte[]? tdHdr = _process.ReadBytesExact(data, 8);
                if (tdHdr is not null)
                {
                    int nameIdx = BinaryPrimitives.ReadInt32LittleEndian(tdHdr.AsSpan(0, 4));
                    int nsIdx = BinaryPrimitives.ReadInt32LittleEndian(tdHdr.AsSpan(4, 4));

                    if (nameIdx > 0 && nameIdx < _il2CppStringSize && nsIdx >= 0 && nsIdx < _il2CppStringSize)
                    {
                        string name = ReadMetadataString(_il2CppMetaBytes, nameIdx);
                        string ns = ReadMetadataString(_il2CppMetaBytes, nsIdx);
                        if (IsPlausibleTypeName(name))
                        {
                            string lookup = string.IsNullOrWhiteSpace(ns) ? name : $"{ns}.{name}";
                            UnityClassInfo? match = FindClass(lookup);
                            if (match is not null)
                            {
                                if (Layout.MetadataHeaderAddress == 0 && match.TypeDefIndex >= 0)
                                {
                                    ulong calcTableBase = data - ((ulong)match.TypeDefIndex * (ulong)_il2CppTypeDefStride);
                                    ulong calcHeader = calcTableBase - (ulong)_il2CppTypeDefOffset;
                                    byte[]? magic = _process.ReadBytesExact(calcHeader, 4);
                                    if (magic is not null && BinaryPrimitives.ReadUInt32LittleEndian(magic) == Il2CppMetadataMagic)
                                        Layout.MetadataHeaderAddress = calcHeader;
                                }
                                return match;
                            }
                        }
                    }
                }
            }

            return TryReadLiveClassOnDemand(data);
        }

        private UnityClassInfo? TryReadLiveClassOnDemand(ulong clsPtr)
        {
            if (!_process.IsValidUserAddress(clsPtr)) return null;

            int nameOff = Layout.Backend == UnityBackendKind.Mono ? Layout.MonoClassNameOffset : 0x10;
            int nsOff = Layout.Backend == UnityBackendKind.Mono ? Layout.MonoClassNamespaceOffset : 0x18;
            int parentOff = Layout.Backend == UnityBackendKind.Mono ? Layout.MonoClassParentOffset : Layout.Il2CppClassParentOffset;

            byte[]? cb = _process.ReadBytesExact(clsPtr, 0x80);
            if (cb is null) return null;

            ulong namePtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(nameOff, 8));
            ulong nsPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(nsOff, 8));
            ulong parentPtr = BinaryPrimitives.ReadUInt64LittleEndian(cb.AsSpan(parentOff, 8));

            string name = ReadAsciiString(namePtr, 128);
            if (!IsPlausibleTypeName(name)) return null;

            string ns = ReadAsciiString(nsPtr, 128);
            string parentName = string.Empty;
            if (_process.IsValidUserAddress(parentPtr) &&
                _process.ReadPointer(parentPtr + (ulong)nameOff, out ulong pNamePtr))
            {
                parentName = ReadAsciiString(pNamePtr, 128);
            }

            var info = new UnityClassInfo
            {
                ClassAddress = clsPtr,
                AssemblyName = InferAssemblyHint(ns),
                Namespace = ns,
                Name = name,
                ParentAddress = _process.IsValidUserAddress(parentPtr) ? parentPtr : 0,
                ParentName = parentName,
                IsValueType = parentName.Equals("ValueType", StringComparison.Ordinal) || parentName.Equals("Enum", StringComparison.Ordinal),
                IsEnum = parentName.Equals("Enum", StringComparison.Ordinal)
            };

            RegisterClass(info);
            return info;
        }

        private void RegisterClass(UnityClassInfo info)
        {
            lock (_sync)
            {
                _allClasses.Add(info);
                if (info.ClassAddress >= 0x10000UL)
                    _classesByAddr[info.ClassAddress] = info;
                if (info.TypeDefIndex >= 0)
                    _classesByTypeDef[info.TypeDefIndex] = info;

                if (!string.IsNullOrWhiteSpace(info.FullName))
                    _classesByFullName.TryAdd(info.FullName, info);

                if (!string.IsNullOrWhiteSpace(info.Name))
                {
                    if (!_classesByShortName.TryGetValue(info.Name, out List<UnityClassInfo>? list))
                    {
                        list = new List<UnityClassInfo>();
                        _classesByShortName[info.Name] = list;
                    }
                    list.Add(info);
                }
            }
        }

        private string ReadMetadataString(byte[] meta, int index)
        {
            if (index < 0 || index >= _il2CppStringSize) return string.Empty;
            int start = _il2CppStringOffset + index;
            if (start < 0 || start >= meta.Length) return string.Empty;

            int end = start;
            int limit = Math.Min(meta.Length, start + 192);
            while (end < limit && meta[end] != 0) end++;
            return end > start ? Encoding.UTF8.GetString(meta, start, end - start) : string.Empty;
        }

        public string ReadAsciiString(ulong ptr, int maxLen = 128)
        {
            if (!_process.IsValidUserAddress(ptr)) return string.Empty;
            if (_asciiCache.TryGetValue(ptr, out string? cached)) return cached;

            byte[]? buf = _process.ReadBytesExact(ptr, maxLen);
            if (buf is null)
            {
                buf = new byte[maxLen];
                if (!_process.ReadBytes(ptr, buf, maxLen, out int read) || read <= 0)
                    return string.Empty;
                int n = Array.IndexOf(buf, (byte)0, 0, read);
                int len = n >= 0 ? n : read;
                string s = Encoding.ASCII.GetString(buf, 0, len);
                if (_asciiCache.Count < 100_000) _asciiCache[ptr] = s;
                return s;
            }

            int zero = Array.IndexOf(buf, (byte)0);
            int finalLen = zero >= 0 ? zero : buf.Length;
            string result = Encoding.ASCII.GetString(buf, 0, finalLen);
            if (_asciiCache.Count < 100_000) _asciiCache[ptr] = result;
            return result;
        }

        private bool TryFindPeExportAddress(ulong moduleBase, string exportName, out ulong address)
        {
            address = 0;
            byte[]? dos = _process.ReadBytesExact(moduleBase, 0x40);
            if (dos is null || BinaryPrimitives.ReadUInt16LittleEndian(dos) != 0x5A4D) return false;

            int eLfanew = BinaryPrimitives.ReadInt32LittleEndian(dos.AsSpan(0x3C, 4));
            if (eLfanew < 0x40 || eLfanew > 0x1000) return false;

            byte[]? nt = _process.ReadBytesExact(moduleBase + (ulong)eLfanew, 0x108);
            if (nt is null || BinaryPrimitives.ReadUInt32LittleEndian(nt) != 0x00004550) return false;

            ushort magic = BinaryPrimitives.ReadUInt16LittleEndian(nt.AsSpan(24, 2));
            int exportDirOff = magic == 0x20B ? (24 + 112) : (24 + 96);
            if (exportDirOff + 8 > nt.Length) return false;

            uint exportRva = BinaryPrimitives.ReadUInt32LittleEndian(nt.AsSpan(exportDirOff, 4));
            if (exportRva == 0) return false;

            byte[]? expDir = _process.ReadBytesExact(moduleBase + exportRva, 40);
            if (expDir is null) return false;

            uint numNames = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(24, 4));
            uint funcsRva = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(28, 4));
            uint namesRva = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(32, 4));
            uint ordsRva = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(36, 4));
            if (numNames == 0 || numNames > 65536) return false;

            byte[]? nameRvas = _process.ReadBytesExact(moduleBase + namesRva, (int)(numNames * 4));
            byte[]? ordTable = _process.ReadBytesExact(moduleBase + ordsRva, (int)(numNames * 2));
            if (nameRvas is null || ordTable is null) return false;

            int lo = 0;
            int hi = (int)numNames - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                uint nRva = BinaryPrimitives.ReadUInt32LittleEndian(nameRvas.AsSpan(mid * 4, 4));
                string cur = ReadAsciiString(moduleBase + nRva, 128);
                int cmp = string.CompareOrdinal(cur, exportName);
                if (cmp == 0)
                {
                    ushort ord = BinaryPrimitives.ReadUInt16LittleEndian(ordTable.AsSpan(mid * 2, 2));
                    byte[]? fnRvaBytes = _process.ReadBytesExact(moduleBase + funcsRva + (ulong)(ord * 4), 4);
                    if (fnRvaBytes is null) return false;
                    uint fnRva = BinaryPrimitives.ReadUInt32LittleEndian(fnRvaBytes);
                    address = moduleBase + fnRva;
                    return _process.IsValidUserAddress(address);
                }

                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }

            return false;
        }

        private static bool IsKnownUnityAssemblyName(string s) =>
            s.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
            s.Equals("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
            s.Equals("System", StringComparison.OrdinalIgnoreCase);

        private static string InferAssemblyHint(string ns)
        {
            if (string.IsNullOrWhiteSpace(ns)) return "Assembly-CSharp";
            if (ns.StartsWith("System", StringComparison.Ordinal)) return "mscorlib";
            if (ns.StartsWith("UnityEngine", StringComparison.Ordinal)) return "UnityEngine.CoreModule";
            if (ns.StartsWith("TMPro", StringComparison.Ordinal)) return "Unity.TextMeshPro";
            return "Assembly-CSharp";
        }

        private static bool IsPlausibleTypeName(string s)
        {
            if (s.Length < 1 || s.Length > 120) return false;
            char c0 = s[0];
            if (!char.IsLetter(c0) && c0 != '_' && c0 != '<') return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < 0x20 || c > 0x7E) return false;
            }
            return true;
        }

        private static bool IsPlausibleNamespace(string s)
        {
            if (s.Length > 120) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '.')) return false;
            }
            return true;
        }

        private static bool IsPlausibleIdentifier(string s)
        {
            if (s.Length < 1 || s.Length > 120) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < 0x20 || c > 0x7E) return false;
            }
            return true;
        }

        private static bool IsPlausibleObjectName(string s)
        {
            if (s.Length < 1 || s.Length > 90) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < 0x20 || c > 0x7E) return false;
            }
            return true;
        }
    }
}