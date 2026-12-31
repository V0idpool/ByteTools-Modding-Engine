#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class UnrealReflectionEngine
    {
        private static readonly string[] GNamesAobPatterns =
        {
            "48 8D 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? C6 05 ?? ?? ?? ?? 01",
            "48 8D 05 ?? ?? ?? ?? EB 13 48 8D 0D ?? ?? ?? ?? E8",
            "48 8D 05 ?? ?? ?? ?? EB 16 48 8D 0D ?? ?? ?? ?? E8",
            "48 8D 15 ?? ?? ?? ?? EB 16 48 8D 0D",
            "48 8D 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? 4C 8B C0 C6 05",
            "74 09 48 8D 15 ?? ?? ?? ?? EB 16",
            "48 8D 35 ?? ?? ?? ?? EB 16 48 8D 0D"
        };

        private static readonly string[] GObjectsAobPatterns =
        {
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 48 8D 04 D1",
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 48 8D 14 D1",
            "48 8B 0D ?? ?? ?? ?? 48 8B 04 C1 48 8D 04 D0",
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 48 8B 04 D1",
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 4C 8D 04 D1",
            "48 8B 15 ?? ?? ?? ?? 48 8B 04 C2 48 8D 04 D0",
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8",
            "4C 8B 05 ?? ?? ?? ?? 49 8B 0C C8",
            "48 8B 05 ?? ?? ?? ?? 48 8D 14 C8",
            "48 8D 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? 48 8B ?? 48 85"
        };

        private static readonly string[] GEngineAobPatterns =
        {
            "48 8B 05 ?? ?? ?? ?? 48 8B 88 ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 01",
            "48 89 05 ?? ?? ?? ?? 48 85 C9 74 05 E8 ?? ?? ?? ?? 48 8B 0D",
            "48 8B 0D ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 01 FF 90 ?? ?? 00 00 48 8B"
        };

        private static readonly string[] ContainerOwnerPriorityKeywords =
        {
            "playerstate", "inventory", "wallet", "currency", "economy", "resource",
            "savegame", "savedata", "profile", "attribute", "ability", "character",
            "player", "pawn", "controller", "subsystem", "manager", "parameter",
            "equipment", "stats", "progression", "storage", "bag", "item"
        };

        private readonly MemoryProcess _process;
        private readonly AobScanner _aobScanner;
        private readonly ConcurrentDictionary<uint, string> _fnameCache = new();
        private readonly ConcurrentDictionary<ulong, UnrealStructInfo> _structCache = new();
        private readonly Dictionary<string, ulong> _knownAnchors = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _sync = new();

        public UnrealLayoutOffsets Layout { get; private set; } = new();
        public bool IsReady => Layout.IsReady;

        public UnrealReflectionEngine(MemoryProcess process, AobScanner aobScanner)
        {
            _process = process;
            _aobScanner = aobScanner;
        }

        public void Reset()
        {
            lock (_sync)
            {
                Layout = new UnrealLayoutOffsets();
                _fnameCache.Clear();
                _structCache.Clear();
                _knownAnchors.Clear();
            }
        }

        public Task<bool> InitializeAsync(
            ulong hintGNames = 0,
            ulong hintGObjects = 0,
            ulong hintGWorld = 0,
            Action<string, int>? reportStatus = null,
            CancellationToken ct = default)
        {
            return Task.Run(() => InitializeInternal(hintGNames, hintGObjects, hintGWorld, reportStatus, ct), ct);
        }

        private bool InitializeInternal(
            ulong hintGNames,
            ulong hintGObjects,
            ulong hintGWorld,
            Action<string, int>? reportStatus,
            CancellationToken ct)
        {
            Reset();

            if (!_process.IsAttached || !_process.Is64Bit)
            {
                Layout.StatusMessage = "Unreal reflection requires a 64-bit attached process.";
                return false;
            }

            ModuleEntry? mainExe = GetMainExecutableModule();
            if (mainExe is null)
            {
                Layout.StatusMessage = "Main executable module not found.";
                return false;
            }

            var layout = new UnrealLayoutOffsets { GWorldAddress = hintGWorld };

            reportStatus?.Invoke("UE REFLECTION: LOCATING FNAMEPOOL (GNAMES)...", 55);
            if (!DiscoverFNamePool(mainExe, hintGNames, layout, ct))
            {
                layout.StatusMessage = "Could not locate valid Unreal FNamePool (GNames).";
                Layout = layout;
                return false;
            }

            reportStatus?.Invoke("UE REFLECTION: LOCATING FUOBJECTARRAY (GOBJECTS)...", 68);
            if (!DiscoverGObjects(mainExe, hintGObjects, layout, out string gobjDiag, ct))
            {
                layout.StatusMessage = $"Found GNames (0x{layout.GNamesAddress:X}), but GObjects not located ({gobjDiag}).";
                Layout = layout;
                return false;
            }

            Layout = layout;

            reportStatus?.Invoke("UE REFLECTION: PROBING USTRUCT / FPROPERTY LAYOUT...", 80);
            ProbeStructAndPropertyOffsets(layout, ct);

            reportStatus?.Invoke("UE REFLECTION: RESOLVING [GENGINE] & PLAYER CHAIN...", 92);
            DiscoverLiveAnchors(mainExe, layout, ct);

            layout.IsReady = true;
            layout.StatusMessage =
                $"READY  |  GNames: 0x{layout.GNamesAddress:X}  |  GObjects: {layout.FUObjectNumElements:N0} (stride {layout.FUObjectItemSize})" +
                (layout.GEngineAddress >= 0x10000UL ? $"  |  GEngine: 0x{layout.GEngineAddress:X}" : string.Empty);

            Layout = layout;
            return true;
        }

        public bool TryResolveAnchor(string anchorKey, out ulong address)
        {
            address = 0;
            if (!IsReady || !_process.IsAttached) return false;

            string key = NormalizeAnchorKey(anchorKey);

            if (key.Equals("UE:GEngine", StringComparison.OrdinalIgnoreCase))
            {
                address = ResolveLiveGEngine();
                return address >= 0x10000UL;
            }

            if (key.Equals("UE:GWorld", StringComparison.OrdinalIgnoreCase))
            {
                address = ResolveLiveGWorld();
                return address >= 0x10000UL;
            }

            if (key.Equals("UE:GameInstance", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("UE:LocalPlayer", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("UE:PlayerController", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("UE:Pawn", StringComparison.OrdinalIgnoreCase))
            {
                RefreshPlayerAnchorsLive();
            }

            lock (_sync)
            {
                if (_knownAnchors.TryGetValue(key, out ulong cached) && _process.IsValidUserAddress(cached))
                {
                    address = cached;
                    return true;
                }
            }

            return false;
        }

        public List<LiveAnchor> GetLiveAnchors()
        {
            var list = new List<LiveAnchor>();
            if (!IsReady || !_process.IsAttached) return list;

            RefreshPlayerAnchorsLive();

            lock (_sync)
            {
                foreach (var kv in _knownAnchors)
                {
                    if (_process.IsValidUserAddress(kv.Value))
                    {
                        int prio = kv.Key switch
                        {
                            "UE:Pawn" => 95,
                            "UE:PlayerController" => 90,
                            "UE:LocalPlayer" => 88,
                            "UE:GameInstance" => 84,
                            "UE:GEngine" => 80,
                            _ => 75
                        };
                        list.Add(new LiveAnchor { Key = kv.Key, Address = kv.Value, Priority = prio });
                    }
                }
            }

            return list;
        }

        public bool TryFindStaticPointerTo(ulong targetInstance, out string moduleName, out ulong moduleOffset)
        {
            moduleName = string.Empty;
            moduleOffset = 0;
            if (!_process.IsAttached || targetInstance < 0x10000UL) return false;

            ModuleEntry? mainExe = GetMainExecutableModule();
            if (mainExe is null) return false;

            if (TryScanModuleDataForPointer(mainExe, targetInstance, out ulong staticSlot))
            {
                moduleName = mainExe.Name;
                moduleOffset = staticSlot - mainExe.BaseAddress;
                return true;
            }

            return false;
        }

        public List<UnrealObjectHit> SearchObjects(string query, int maxResults = 150, bool includeDefaults = false, CancellationToken ct = default)
        {
            var results = new List<UnrealObjectHit>();
            if (!IsReady || !_process.IsAttached || Layout.FUObjectObjectsPtr < 0x10000UL)
                return results;

            string q = (query ?? string.Empty).Trim();
            int total = Math.Min(Layout.FUObjectNumElements, 2_000_000);
            int chunkSize = Math.Max(1024, Layout.FUObjectChunkSize);
            int itemSize = Layout.FUObjectItemSize;
            int chunkCount = (total + chunkSize - 1) / chunkSize;
            byte[] chunkBuf = new byte[chunkSize * itemSize];

            for (int c = 0; c < chunkCount && results.Count < maxResults && !ct.IsCancellationRequested; c++)
            {
                if (!_process.ReadPointer(Layout.FUObjectObjectsPtr + (ulong)(c * 8), out ulong chunkPtr) ||
                    !_process.IsValidUserAddress(chunkPtr))
                    continue;

                int itemsInChunk = Math.Min(chunkSize, total - (c * chunkSize));
                int bytesNeeded = itemsInChunk * itemSize;
                if (!_process.ReadBytes(chunkPtr, chunkBuf, bytesNeeded, out int read) || read < itemSize)
                    continue;

                int readableItems = read / itemSize;
                for (int i = 0; i < readableItems && results.Count < maxResults; i++)
                {
                    ulong objAddr = BinaryPrimitives.ReadUInt64LittleEndian(chunkBuf.AsSpan(i * itemSize, 8));
                    if (!_process.IsValidUserAddress(objAddr)) continue;

                    string objName = ReadObjectName(objAddr);
                    if (string.IsNullOrEmpty(objName)) continue;

                    if (!includeDefaults && objName.StartsWith("Default__", StringComparison.Ordinal))
                        continue;

                    ulong clsAddr = ReadObjectClass(objAddr);
                    string clsName = clsAddr >= 0x10000UL ? ReadObjectName(clsAddr) : string.Empty;

                    if (!string.IsNullOrEmpty(q))
                    {
                        bool match = objName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                     clsName.Contains(q, StringComparison.OrdinalIgnoreCase);
                        if (!match) continue;
                    }

                    ulong outerAddr = ReadObjectOuter(objAddr);
                    string outerName = outerAddr >= 0x10000UL ? ReadObjectName(outerAddr) : string.Empty;

                    results.Add(new UnrealObjectHit
                    {
                        Address = objAddr,
                        Name = objName,
                        ClassName = clsName,
                        ClassAddress = clsAddr,
                        OuterName = outerName
                    });
                }
            }

            return results
                .OrderByDescending(h => h.Name.Equals(q, StringComparison.OrdinalIgnoreCase) || h.ClassName.Equals(q, StringComparison.OrdinalIgnoreCase))
                .ThenBy(h => h.ClassName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public UnrealOwnerHit? FindOwningUObject(ulong targetAddress, CancellationToken ct = default)
        {
            if (!IsReady || !_process.IsAttached || !_process.IsValidUserAddress(targetAddress) ||
                Layout.FUObjectObjectsPtr < 0x10000UL)
                return null;

            RefreshPlayerAnchorsLive();
            Dictionary<ulong, string> anchorByAddr = BuildReverseAnchorMap();

            int total = Math.Min(Layout.FUObjectNumElements, 2_000_000);
            int chunkSize = Math.Max(1024, Layout.FUObjectChunkSize);
            int itemSize = Layout.FUObjectItemSize;
            int chunkCount = (total + chunkSize - 1) / chunkSize;
            byte[] chunkBuf = new byte[chunkSize * itemSize];

            const ulong maxDirectSpan = 0x10000UL;
            var directCandidates = new List<(ulong ObjAddr, int Delta)>(16);

            for (int c = 0; c < chunkCount && !ct.IsCancellationRequested; c++)
            {
                if (!_process.ReadPointer(Layout.FUObjectObjectsPtr + (ulong)(c * 8), out ulong chunkPtr) ||
                    !_process.IsValidUserAddress(chunkPtr))
                    continue;

                int itemsInChunk = Math.Min(chunkSize, total - (c * chunkSize));
                if (!_process.ReadBytes(chunkPtr, chunkBuf, itemsInChunk * itemSize, out int read) || read < itemSize)
                    continue;

                int readable = read / itemSize;
                for (int i = 0; i < readable; i++)
                {
                    ulong objAddr = BinaryPrimitives.ReadUInt64LittleEndian(chunkBuf.AsSpan(i * itemSize, 8));
                    if (objAddr < 0x10000UL || objAddr > targetAddress) continue;

                    ulong delta = targetAddress - objAddr;
                    if (delta < maxDirectSpan)
                        directCandidates.Add((objAddr, (int)delta));
                }
            }

            UnrealOwnerHit? fallbackDefault = null;
            directCandidates.Sort((a, b) => a.Delta.CompareTo(b.Delta));

            for (int i = 0; i < directCandidates.Count && !ct.IsCancellationRequested; i++)
            {
                var (objAddr, delta) = directCandidates[i];
                ulong clsAddr = ReadObjectClass(objAddr);
                if (!_process.IsValidUserAddress(clsAddr)) continue;

                UnrealStructInfo info = GetOrReadStructInfo(clsAddr);
                int maxSize = info.PropertiesSize > 0 ? info.PropertiesSize : 0x2000;
                if (delta >= maxSize) continue;

                string objName = ReadObjectName(objAddr);
                if (string.IsNullOrEmpty(objName)) continue;

                TryMatchPropertyAtOffset(info, delta, out string pName, out string pPath, out UnrealPropertyMeta? pMeta);
                anchorByAddr.TryGetValue(objAddr, out string? anchorKey);

                var hit = new UnrealOwnerHit
                {
                    ObjectAddress = objAddr,
                    ClassAddress = clsAddr,
                    ObjectName = objName,
                    ClassName = info.Name,
                    OffsetInObject = delta,
                    PropertyName = pName,
                    PropertyPath = pPath,
                    PropertyMeta = pMeta,
                    AnchorKey = anchorKey ?? string.Empty,
                    MatchedViaContainer = false
                };

                if (!objName.StartsWith("Default__", StringComparison.Ordinal))
                    return hit;

                fallbackDefault ??= hit;
            }

            if (fallbackDefault is not null)
                return fallbackDefault;

            return FindContainerOwnerForAddress(targetAddress, anchorByAddr, chunkBuf, total, chunkSize, itemSize, chunkCount, ct);
        }

        private UnrealOwnerHit? FindContainerOwnerForAddress(
            ulong targetAddress,
            Dictionary<ulong, string> anchorByAddr,
            byte[] chunkBuf,
            int total,
            int chunkSize,
            int itemSize,
            int chunkCount,
            CancellationToken ct)
        {
            var inspected = new HashSet<ulong>(2048);
            var priorityQueue = new List<ulong>(256);

            foreach (ulong anchorAddr in anchorByAddr.Keys)
            {
                if (inspected.Add(anchorAddr))
                    priorityQueue.Add(anchorAddr);
            }

            int initialAnchors = priorityQueue.Count;
            for (int i = 0; i < initialAnchors && !ct.IsCancellationRequested; i++)
            {
                ulong parentAddr = priorityQueue[i];
                ulong clsAddr = ReadObjectClass(parentAddr);
                if (!_process.IsValidUserAddress(clsAddr)) continue;

                UnrealStructInfo info = GetOrReadStructInfo(clsAddr);
                UnrealOwnerHit? directHit = CheckObjectContainersForAddress(parentAddr, info, targetAddress, anchorByAddr);
                if (directHit is not null) return directHit;

                for (int p = 0; p < info.Properties.Count; p++)
                {
                    UnrealPropertyMeta prop = info.Properties[p];
                    if (prop.Kind != UnrealPropertyKind.Object) continue;
                    if (_process.ReadPointer(parentAddr + (ulong)prop.Offset, out ulong childObj) &&
                        _process.IsValidUserAddress(childObj) &&
                        inspected.Add(childObj))
                    {
                        priorityQueue.Add(childObj);
                    }
                }
            }

            for (int i = initialAnchors; i < priorityQueue.Count && !ct.IsCancellationRequested; i++)
            {
                ulong objAddr = priorityQueue[i];
                ulong clsAddr = ReadObjectClass(objAddr);
                if (!_process.IsValidUserAddress(clsAddr)) continue;

                UnrealStructInfo info = GetOrReadStructInfo(clsAddr);
                UnrealOwnerHit? hit = CheckObjectContainersForAddress(objAddr, info, targetAddress, anchorByAddr);
                if (hit is not null) return hit;
            }

            int scannedGameplay = 0;
            const int maxGameplayToScan = 2500;

            for (int c = 0; c < chunkCount && scannedGameplay < maxGameplayToScan && !ct.IsCancellationRequested; c++)
            {
                if (!_process.ReadPointer(Layout.FUObjectObjectsPtr + (ulong)(c * 8), out ulong chunkPtr) ||
                    !_process.IsValidUserAddress(chunkPtr))
                    continue;

                int itemsInChunk = Math.Min(chunkSize, total - (c * chunkSize));
                if (!_process.ReadBytes(chunkPtr, chunkBuf, itemsInChunk * itemSize, out int read) || read < itemSize)
                    continue;

                int readable = read / itemSize;
                for (int i = 0; i < readable && scannedGameplay < maxGameplayToScan; i++)
                {
                    ulong objAddr = BinaryPrimitives.ReadUInt64LittleEndian(chunkBuf.AsSpan(i * itemSize, 8));
                    if (!_process.IsValidUserAddress(objAddr) || !inspected.Add(objAddr)) continue;

                    string objName = ReadObjectName(objAddr);
                    if (string.IsNullOrEmpty(objName) || objName.StartsWith("Default__", StringComparison.Ordinal))
                        continue;

                    ulong clsAddr = ReadObjectClass(objAddr);
                    if (!_process.IsValidUserAddress(clsAddr)) continue;
                    string clsName = ReadObjectName(clsAddr);

                    if (clsName is "Class" or "Function" or "ScriptStruct" or "Package" or "Enum" or "Texture2D" or "StaticMesh" or "Material")
                        continue;

                    if (!MatchesAnyKeyword(objName, ContainerOwnerPriorityKeywords) &&
                        !MatchesAnyKeyword(clsName, ContainerOwnerPriorityKeywords))
                        continue;

                    scannedGameplay++;
                    UnrealStructInfo info = GetOrReadStructInfo(clsAddr);
                    UnrealOwnerHit? hit = CheckObjectContainersForAddress(objAddr, info, targetAddress, anchorByAddr);
                    if (hit is not null) return hit;
                }
            }

            return null;
        }

        private UnrealOwnerHit? CheckObjectContainersForAddress(
            ulong objAddr,
            UnrealStructInfo info,
            ulong targetAddress,
            Dictionary<ulong, string> anchorByAddr)
        {
            for (int i = 0; i < info.Properties.Count; i++)
            {
                UnrealPropertyMeta prop = info.Properties[i];
                ulong propAddr = objAddr + (ulong)prop.EffectiveByteOffset;

                if (prop.Kind == UnrealPropertyKind.Array)
                {
                    byte[]? hdr = _process.ReadBytesExact(propAddr, 16);
                    if (hdr is null) continue;

                    ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0, 8));
                    int num = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(8, 4));
                    int max = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(12, 4));
                    if (!_process.IsValidUserAddress(dataPtr) || num <= 0 || num > 100_000 || max < num) continue;

                    UnrealPropertyMeta? inner = prop.InnerProperty;
                    int elemSize = inner is not null && inner.ElementSize > 0 ? inner.ElementSize : 8;
                    ulong byteSpan = (ulong)num * (ulong)elemSize;
                    if (targetAddress < dataPtr || targetAddress >= dataPtr + byteSpan) continue;

                    int elemIdx = (int)((targetAddress - dataPtr) / (ulong)elemSize);
                    int rem = (int)((targetAddress - dataPtr) % (ulong)elemSize);
                    string path = $"{prop.Name}[{elemIdx}]";
                    UnrealPropertyMeta? leafMeta = inner;

                    if (inner is not null && inner.Kind == UnrealPropertyKind.Struct &&
                        _process.IsValidUserAddress(inner.TargetStructAddress))
                    {
                        UnrealStructInfo subInfo = GetOrReadStructInfo(inner.TargetStructAddress);
                        if (TryMatchPropertyAtOffset(subInfo, rem, out _, out string subPath, out UnrealPropertyMeta? subMeta))
                        {
                            path = $"{path}.{subPath}";
                            leafMeta = subMeta;
                        }
                    }

                    anchorByAddr.TryGetValue(objAddr, out string? anchorKey);
                    return new UnrealOwnerHit
                    {
                        ObjectAddress = objAddr,
                        ClassAddress = info.StructAddress,
                        ObjectName = ReadObjectName(objAddr),
                        ClassName = info.Name,
                        OffsetInObject = prop.EffectiveByteOffset,
                        PropertyName = prop.Name,
                        PropertyPath = path,
                        PropertyMeta = leafMeta,
                        AnchorKey = anchorKey ?? string.Empty,
                        MatchedViaContainer = true
                    };
                }
                else if (prop.Kind == UnrealPropertyKind.Map && prop.MapSetElementSize > 0)
                {
                    if (!TryReadScriptMapHeader(propAddr, out ulong dataPtr, out int arrayNum, out _, out _, out _, out _))
                        continue;

                    int stride = prop.MapSetElementSize;
                    int valOff = prop.MapValueOffset;
                    ulong byteSpan = (ulong)arrayNum * (ulong)stride;
                    if (targetAddress < dataPtr || targetAddress >= dataPtr + byteSpan) continue;

                    int slotIdx = (int)((targetAddress - dataPtr) / (ulong)stride);
                    int inSlot = (int)((targetAddress - dataPtr) % (ulong)stride);
                    string keyPreview = FormatPropertyPreview(dataPtr + (ulong)(slotIdx * stride), prop.KeyProperty);
                    string keyTag = string.IsNullOrWhiteSpace(keyPreview) ? slotIdx.ToString(CultureInfo.InvariantCulture) : keyPreview;
                    string path = $"{prop.Name}[{keyTag}]";
                    UnrealPropertyMeta? leafMeta = prop.ValueProperty;

                    if (inSlot >= valOff && prop.ValueProperty is not null &&
                        prop.ValueProperty.Kind == UnrealPropertyKind.Struct &&
                        _process.IsValidUserAddress(prop.ValueProperty.TargetStructAddress))
                    {
                        UnrealStructInfo subInfo = GetOrReadStructInfo(prop.ValueProperty.TargetStructAddress);
                        if (TryMatchPropertyAtOffset(subInfo, inSlot - valOff, out _, out string subPath, out UnrealPropertyMeta? subMeta))
                        {
                            path = $"{path}.{subPath}";
                            leafMeta = subMeta;
                        }
                    }

                    anchorByAddr.TryGetValue(objAddr, out string? anchorKey);
                    return new UnrealOwnerHit
                    {
                        ObjectAddress = objAddr,
                        ClassAddress = info.StructAddress,
                        ObjectName = ReadObjectName(objAddr),
                        ClassName = info.Name,
                        OffsetInObject = prop.EffectiveByteOffset,
                        PropertyName = prop.Name,
                        PropertyPath = path,
                        PropertyMeta = leafMeta,
                        AnchorKey = anchorKey ?? string.Empty,
                        MatchedViaContainer = true
                    };
                }
            }

            return null;
        }

        private bool TryMatchPropertyAtOffset(
            UnrealStructInfo structInfo,
            int offset,
            out string propName,
            out string propPath,
            out UnrealPropertyMeta? matchedMeta,
            int depth = 0)
        {
            propName = string.Empty;
            propPath = string.Empty;
            matchedMeta = null;

            if (depth > 3 || structInfo.Properties.Count == 0) return false;

            for (int i = 0; i < structInfo.Properties.Count; i++)
            {
                UnrealPropertyMeta p = structInfo.Properties[i];
                int pOff = p.EffectiveByteOffset;
                int totalSize = Math.Max(1, p.ElementSize) * Math.Max(1, p.ArrayDim);

                if (offset == pOff)
                {
                    if (p.Kind == UnrealPropertyKind.Struct && _process.IsValidUserAddress(p.TargetStructAddress))
                    {
                        UnrealStructInfo sub = GetOrReadStructInfo(p.TargetStructAddress);
                        if (TryMatchPropertyAtOffset(sub, 0, out string subName, out string subPath, out UnrealPropertyMeta? subMeta, depth + 1))
                        {
                            propName = subName;
                            propPath = $"{p.Name}.{subPath}";
                            matchedMeta = subMeta;
                            return true;
                        }
                    }

                    propName = p.Name;
                    propPath = p.Name;
                    matchedMeta = p;
                    return true;
                }

                if (offset > pOff && offset < pOff + totalSize)
                {
                    if (p.Kind == UnrealPropertyKind.Struct && _process.IsValidUserAddress(p.TargetStructAddress))
                    {
                        UnrealStructInfo sub = GetOrReadStructInfo(p.TargetStructAddress);
                        if (TryMatchPropertyAtOffset(sub, offset - pOff, out string subName, out string subPath, out UnrealPropertyMeta? subMeta, depth + 1))
                        {
                            propName = subName;
                            propPath = $"{p.Name}.{subPath}";
                            matchedMeta = subMeta;
                            return true;
                        }
                    }

                    propName = p.Name;
                    propPath = $"{p.Name}+0x{offset - pOff:X}";
                    matchedMeta = p;
                    return true;
                }
            }

            return false;
        }

        private Dictionary<ulong, string> BuildReverseAnchorMap()
        {
            var map = new Dictionary<ulong, string>();
            lock (_sync)
            {
                string[] ordered = { "UE:Pawn", "UE:PlayerController", "UE:LocalPlayer", "UE:GameInstance", "UE:GWorld", "UE:GEngine" };
                for (int i = 0; i < ordered.Length; i++)
                {
                    if (_knownAnchors.TryGetValue(ordered[i], out ulong addr) && addr >= 0x10000UL)
                        map.TryAdd(addr, ordered[i]);
                }
            }
            return map;
        }

        public UnrealTreeNode? BuildRootNode(
            ulong objectAddress,
            string displayLabel,
            string rootAnchorKey = "",
            string rootModuleName = "",
            ulong rootModuleOffset = 0,
            bool rootRequiresDeref = false)
        {
            if (!IsReady || !_process.IsAttached || !_process.IsValidUserAddress(objectAddress))
                return null;

            ulong clsAddr = ReadObjectClass(objectAddress);
            if (!_process.IsValidUserAddress(clsAddr))
                return null;

            string clsName = ReadObjectName(clsAddr);
            string objName = ReadObjectName(objectAddress);
            if (string.IsNullOrEmpty(clsName)) clsName = "UObject";

            var rootHops = new List<UnrealChainHop>();
            if (rootRequiresDeref)
                rootHops.Add(new UnrealChainHop(0, dereference: true));

            return new UnrealTreeNode
            {
                Label = string.IsNullOrWhiteSpace(displayLabel) ? (string.IsNullOrEmpty(objName) ? clsName : objName) : displayLabel,
                TypeLabel = $"{clsName}*",
                OwnerClassName = clsName,
                Address = objectAddress,
                DerefObjectAddress = objectAddress,
                StructMetaAddress = clsAddr,
                OffsetFromParent = 0,
                Kind = UnrealPropertyKind.Object,
                CanExpand = true,
                ChildrenLoaded = false,
                IsEditable = false,
                ValueText = $"0x{objectAddress:X}" + (!string.IsNullOrEmpty(objName) ? $" ({objName})" : string.Empty),
                RootAnchorKey = rootAnchorKey,
                RootModuleName = rootModuleName,
                RootModuleOffset = rootModuleOffset,
                PathHops = rootHops
            };
        }

        public bool TryResolveReflectionPath(
            string reflectionPath,
            out ulong resolvedAddress,
            out UnrealTreeNode? resolvedNode,
            out PointerChain? rebuiltChain)
        {
            resolvedAddress = 0;
            resolvedNode = null;
            rebuiltChain = null;

            if (!IsReady || !_process.IsAttached)
                return false;

            if (!WatchEntry.TryParseAnchoredReflectionPath(reflectionPath, out string rawAnchor, out List<string> segments))
                return false;

            string anchorKey = NormalizeAnchorKey(rawAnchor);
            if (!anchorKey.StartsWith("UE:", StringComparison.OrdinalIgnoreCase))
                return false;

            if (!TryResolveAnchor(anchorKey, out ulong rootAddr) || !_process.IsValidUserAddress(rootAddr))
                return false;

            UnrealTreeNode? current = BuildRootNode(rootAddr, $"[{anchorKey}]", anchorKey);
            if (current is null)
                return false;

            for (int s = 0; s < segments.Count; s++)
            {
                string seg = segments[s];
                List<UnrealTreeNode> children = ExpandNode(current, maxArrayElements: 512);
                if (children.Count == 0)
                    return false;

                UnrealTreeNode? next = MatchUnrealPathSegment(children, seg);
                if (next is null)
                    return false;

                current = next;
            }

            RefreshNodeValue(current);
            if (!_process.IsValidUserAddress(current.Address))
                return false;

            resolvedAddress = current.Address;
            resolvedNode = current;
            rebuiltChain = current.BuildPointerChain();
            return true;
        }

        private static UnrealTreeNode? MatchUnrealPathSegment(List<UnrealTreeNode> children, string segment)
        {
            for (int i = 0; i < children.Count; i++)
            {
                if (children[i].Label.Equals(segment, StringComparison.OrdinalIgnoreCase))
                    return children[i];
            }

            if (segment.StartsWith('[') && segment.EndsWith(']') && segment.Length > 2)
            {
                string cleanTarget = segment[1..^1].Trim().Trim('"');
                for (int i = 0; i < children.Count; i++)
                {
                    string lbl = children[i].Label;
                    if (lbl.StartsWith('[') && lbl.EndsWith(']') && lbl.Length > 2)
                    {
                        string cleanCand = lbl[1..^1].Trim().Trim('"');
                        if (cleanCand.Equals(cleanTarget, StringComparison.OrdinalIgnoreCase))
                            return children[i];
                    }
                }
            }

            return null;
        }

        public List<UnrealTreeNode> ExpandNode(UnrealTreeNode node, int maxArrayElements = 128)
        {
            var children = new List<UnrealTreeNode>();
            if (!IsReady || !_process.IsAttached) return children;

            if (node.Kind == UnrealPropertyKind.Array && node.PropertyMeta is not null)
            {
                ExpandArrayNode(node, children, maxArrayElements);
                node.ChildrenLoaded = true;
                return children;
            }

            if (node.Kind == UnrealPropertyKind.Map && node.PropertyMeta is not null)
            {
                ExpandMapNode(node, children, maxArrayElements);
                node.ChildrenLoaded = true;
                return children;
            }

            if (node.Kind == UnrealPropertyKind.Struct)
            {
                ulong structMeta = node.StructMetaAddress;
                if (structMeta < 0x10000UL && node.PropertyMeta is not null)
                    structMeta = node.PropertyMeta.TargetStructAddress;

                if (_process.IsValidUserAddress(structMeta) && _process.IsValidUserAddress(node.Address))
                {
                    UnrealStructInfo info = GetOrReadStructInfo(structMeta);
                    AppendPropertiesAsNodes(node, node.Address, info, derefParentBeforeField: false, children);
                }

                node.ChildrenLoaded = true;
                return children;
            }

            ulong liveObj = node.DerefObjectAddress;
            bool isRootObject = node.PathHops.Count == 0 || (node.PathHops.Count == 1 && node.PathHops[0].Dereference && node.OffsetFromParent == 0);
            bool needDerefHop = !isRootObject;

            if (liveObj < 0x10000UL)
            {
                if (node.Kind == UnrealPropertyKind.WeakObject)
                {
                    liveObj = ResolveWeakObjectPtr(node.Address);
                    needDerefHop = false;
                }
                else if (_process.ReadPointer(node.Address, out ulong ptr) && _process.IsValidUserAddress(ptr))
                {
                    liveObj = ptr;
                }
            }

            if (!_process.IsValidUserAddress(liveObj))
            {
                node.ChildrenLoaded = true;
                return children;
            }

            node.DerefObjectAddress = liveObj;

            ulong runtimeClass = ReadObjectClass(liveObj);
            if (!_process.IsValidUserAddress(runtimeClass))
                runtimeClass = node.StructMetaAddress;

            if (_process.IsValidUserAddress(runtimeClass))
            {
                node.StructMetaAddress = runtimeClass;
                UnrealStructInfo info = GetOrReadStructInfo(runtimeClass);
                AppendPropertiesAsNodes(node, liveObj, info, derefParentBeforeField: needDerefHop, children);
            }

            node.ChildrenLoaded = true;
            return children;
        }

        private void ExpandArrayNode(UnrealTreeNode arrayNode, List<UnrealTreeNode> output, int maxElements)
        {
            byte[]? header = _process.ReadBytesExact(arrayNode.Address, 16);
            if (header is null) return;

            ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(header.AsSpan(0, 8));
            int num = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8, 4));
            int max = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12, 4));

            arrayNode.ArrayCount = num;
            if (!_process.IsValidUserAddress(dataPtr) || num <= 0 || num > 100_000 || max < num)
                return;

            UnrealPropertyMeta? inner = arrayNode.PropertyMeta?.InnerProperty;
            int elemSize = inner is not null && inner.ElementSize > 0 ? inner.ElementSize : 8;
            int cap = Math.Min(num, maxElements);

            var baseArrayHops = CloneHopsWithTrailingDeref(arrayNode.PathHops);

            for (int i = 0; i < cap; i++)
            {
                int elemOff = i * elemSize;
                ulong elemAddr = dataPtr + (ulong)elemOff;

                var elemHops = new List<UnrealChainHop>(baseArrayHops.Count + 1);
                elemHops.AddRange(baseArrayHops);
                elemHops.Add(new UnrealChainHop(elemOff, dereference: false));

                UnrealPropertyKind elemKind = inner?.Kind ?? UnrealPropertyKind.Object;
                string elemType = inner?.DisplayType ?? "UObject*";

                var elemNode = new UnrealTreeNode
                {
                    Label = $"[{i}]",
                    TypeLabel = elemType,
                    OwnerClassName = arrayNode.Label,
                    Address = elemAddr,
                    StructMetaAddress = inner?.TargetStructAddress ?? inner?.TargetClassAddress ?? 0,
                    OffsetFromParent = elemOff,
                    Kind = elemKind,
                    PropertyMeta = inner,
                    IsArrayElement = true,
                    CanExpand = inner is null || inner.IsExpandable,
                    IsEditable = IsKindEditable(elemKind),
                    RootAnchorKey = arrayNode.RootAnchorKey,
                    RootModuleName = arrayNode.RootModuleName,
                    RootModuleOffset = arrayNode.RootModuleOffset,
                    PathHops = elemHops
                };

                RefreshNodeValue(elemNode);
                output.Add(elemNode);
            }
        }

        private void ExpandMapNode(UnrealTreeNode mapNode, List<UnrealTreeNode> output, int maxElements)
        {
            UnrealPropertyMeta? mapMeta = mapNode.PropertyMeta;
            if (mapMeta is null || mapMeta.MapSetElementSize <= 0) return;

            if (!TryReadScriptMapHeader(
                mapNode.Address,
                out ulong dataPtr,
                out int arrayNum,
                out int activeCount,
                out uint[]? allocBitWords,
                out int allocBitCount,
                out _))
                return;

            mapNode.ArrayCount = activeCount;
            int stride = mapMeta.MapSetElementSize;
            int valOffset = mapMeta.MapValueOffset;
            if (stride <= 0 || stride > 0x10000 || valOffset < 0 || valOffset >= stride)
                return;

            UnrealPropertyMeta? keyProp = mapMeta.KeyProperty;
            UnrealPropertyMeta? valProp = mapMeta.ValueProperty;
            UnrealPropertyKind valKind = valProp?.Kind ?? UnrealPropertyKind.Int32;
            string valType = valProp?.DisplayType ?? "Value";

            var baseMapHops = CloneHopsWithTrailingDeref(mapNode.PathHops);
            int scanSlots = Math.Min(arrayNum, 4096);
            int shown = 0;

            for (int i = 0; i < scanSlots && shown < maxElements; i++)
            {
                if (allocBitWords is not null && i < allocBitCount)
                {
                    if (((allocBitWords[i >> 5] >> (i & 31)) & 1u) == 0)
                        continue;
                }

                ulong slotAddr = dataPtr + (ulong)(i * stride);
                int valRelOff = (i * stride) + valOffset;
                ulong valAddr = dataPtr + (ulong)valRelOff;

                string keyText = FormatPropertyPreview(slotAddr, keyProp);
                string label = string.IsNullOrWhiteSpace(keyText) ? $"[{i}]" : $"[{keyText}]";

                var valHops = new List<UnrealChainHop>(baseMapHops.Count + 1);
                valHops.AddRange(baseMapHops);
                valHops.Add(new UnrealChainHop(valRelOff, dereference: false));

                var valNode = new UnrealTreeNode
                {
                    Label = label,
                    TypeLabel = valType,
                    OwnerClassName = mapNode.Label,
                    Address = valAddr,
                    StructMetaAddress = valProp?.TargetStructAddress ?? valProp?.TargetClassAddress ?? 0,
                    OffsetFromParent = valRelOff,
                    Kind = valKind,
                    PropertyMeta = valProp,
                    IsArrayElement = true,
                    CanExpand = valProp is not null && valProp.IsExpandable,
                    IsEditable = IsKindEditable(valKind),
                    RootAnchorKey = mapNode.RootAnchorKey,
                    RootModuleName = mapNode.RootModuleName,
                    RootModuleOffset = mapNode.RootModuleOffset,
                    PathHops = valHops
                };

                RefreshNodeValue(valNode);
                output.Add(valNode);
                shown++;
            }
        }

        private bool TryReadScriptMapHeader(
            ulong mapAddr,
            out ulong dataPtr,
            out int arrayNum,
            out int activeCount,
            out uint[]? allocBitWords,
            out int allocBitCount,
            out int arrayMax)
        {
            dataPtr = 0;
            arrayNum = 0;
            activeCount = 0;
            allocBitWords = null;
            allocBitCount = 0;
            arrayMax = 0;

            byte[]? hdr = _process.ReadBytesExact(mapAddr, 0x38);
            if (hdr is null) return false;

            dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x00, 8));
            arrayNum = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x08, 4));
            arrayMax = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x0C, 4));

            if (!_process.IsValidUserAddress(dataPtr) || arrayNum <= 0 || arrayNum > 100_000 || arrayMax < arrayNum)
                return false;

            ulong secondaryFlags = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x20, 8));
            int numBits = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x28, 4));
            int maxBits = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x2C, 4));
            int numFree = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x34, 4));

            bool flagsMatch = numBits == arrayNum && maxBits >= numBits && maxBits <= 1_000_000;
            if (flagsMatch && numFree >= 0 && numFree <= arrayNum)
                activeCount = arrayNum - numFree;
            else
                activeCount = arrayNum;

            if (flagsMatch && numBits > 0)
            {
                int wordCount = Math.Min((numBits + 31) / 32, 4096);
                if (maxBits <= 128 && secondaryFlags == 0)
                {
                    allocBitWords = new uint[Math.Min(4, wordCount)];
                    for (int w = 0; w < allocBitWords.Length; w++)
                        allocBitWords[w] = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(0x10 + (w * 4), 4));
                    allocBitCount = numBits;
                }
                else if (_process.IsValidUserAddress(secondaryFlags))
                {
                    byte[]? rawBits = _process.ReadBytesExact(secondaryFlags, wordCount * 4);
                    if (rawBits is not null)
                    {
                        allocBitWords = new uint[wordCount];
                        for (int w = 0; w < wordCount; w++)
                            allocBitWords[w] = BinaryPrimitives.ReadUInt32LittleEndian(rawBits.AsSpan(w * 4, 4));
                        allocBitCount = numBits;
                    }
                }
            }

            return true;
        }

        private string FormatPropertyPreview(ulong addr, UnrealPropertyMeta? prop)
        {
            if (prop is null || !_process.IsValidUserAddress(addr))
                return string.Empty;

            switch (prop.Kind)
            {
                case UnrealPropertyKind.Name:
                    return ReadFNameAt(addr);

                case UnrealPropertyKind.String:
                    return ReadFString(addr).Trim('"');

                case UnrealPropertyKind.Bool:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 1);
                        return b is not null ? (b[0] != 0 ? "True" : "False") : string.Empty;
                    }

                case UnrealPropertyKind.Byte:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 1);
                        return b is not null ? b[0].ToString(CultureInfo.InvariantCulture) : string.Empty;
                    }

                case UnrealPropertyKind.Int8:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 1);
                        return b is not null ? unchecked((sbyte)b[0]).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    }

                case UnrealPropertyKind.Int16:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 2);
                        return b is not null ? BinaryPrimitives.ReadInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    }

                case UnrealPropertyKind.UInt16:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 2);
                        return b is not null ? BinaryPrimitives.ReadUInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    }

                case UnrealPropertyKind.Int32:
                case UnrealPropertyKind.Enum:
                    {
                        int sz = prop.ElementSize > 0 ? prop.ElementSize : 4;
                        byte[]? b = _process.ReadBytesExact(addr, sz);
                        if (b is null) return string.Empty;
                        long v = sz switch
                        {
                            1 => b[0],
                            2 => BinaryPrimitives.ReadInt16LittleEndian(b),
                            8 => BinaryPrimitives.ReadInt64LittleEndian(b),
                            _ => BinaryPrimitives.ReadInt32LittleEndian(b)
                        };
                        return v.ToString(CultureInfo.InvariantCulture);
                    }

                case UnrealPropertyKind.UInt32:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 4);
                        return b is not null ? BinaryPrimitives.ReadUInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    }

                case UnrealPropertyKind.Int64:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 8);
                        return b is not null ? BinaryPrimitives.ReadInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    }

                case UnrealPropertyKind.UInt64:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 8);
                        return b is not null ? $"0x{BinaryPrimitives.ReadUInt64LittleEndian(b):X}" : string.Empty;
                    }

                case UnrealPropertyKind.Float:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 4);
                        if (b is null) return string.Empty;
                        float f = BinaryPrimitives.ReadSingleLittleEndian(b);
                        return float.IsFinite(f) ? f.ToString("0.##", CultureInfo.InvariantCulture) : "NaN";
                    }

                case UnrealPropertyKind.Object:
                case UnrealPropertyKind.Class:
                    {
                        if (_process.ReadPointer(addr, out ulong ptr) && _process.IsValidUserAddress(ptr))
                        {
                            string oName = ReadObjectName(ptr);
                            return !string.IsNullOrEmpty(oName) ? oName : $"0x{ptr:X}";
                        }
                        return "NULL";
                    }

                case UnrealPropertyKind.Struct:
                    {
                        string stName = prop.TargetTypeName;
                        if (stName.Contains("GameplayTag", StringComparison.OrdinalIgnoreCase))
                        {
                            string tag = ReadFNameAt(addr);
                            if (!string.IsNullOrEmpty(tag)) return tag;
                        }
                        else if (stName.Equals("Guid", StringComparison.OrdinalIgnoreCase))
                        {
                            byte[]? g = _process.ReadBytesExact(addr, 16);
                            if (g is not null)
                                return $"{BinaryPrimitives.ReadUInt32LittleEndian(g.AsSpan(0, 4)):X8}-{BinaryPrimitives.ReadUInt32LittleEndian(g.AsSpan(4, 4)):X8}";
                        }
                        else if (_process.IsValidUserAddress(prop.TargetStructAddress))
                        {
                            UnrealStructInfo sub = GetOrReadStructInfo(prop.TargetStructAddress);
                            UnrealPropertyMeta? first = sub.Properties.FirstOrDefault(p => p.Offset == 0 &&
                                p.Kind is UnrealPropertyKind.Name or UnrealPropertyKind.String or UnrealPropertyKind.Int32 or UnrealPropertyKind.Enum);
                            if (first is not null)
                                return FormatPropertyPreview(addr, first);
                        }
                        return stName;
                    }

                default:
                    return string.Empty;
            }
        }

        private void AppendPropertiesAsNodes(
            UnrealTreeNode parent,
            ulong instanceBase,
            UnrealStructInfo structInfo,
            bool derefParentBeforeField,
            List<UnrealTreeNode> output)
        {
            List<UnrealChainHop> parentBaseHops = derefParentBeforeField
                ? CloneHopsWithTrailingDeref(parent.PathHops)
                : new List<UnrealChainHop>(parent.PathHops);

            for (int i = 0; i < structInfo.Properties.Count; i++)
            {
                UnrealPropertyMeta prop = structInfo.Properties[i];
                int effectiveOff = prop.EffectiveByteOffset;
                ulong fieldAddr = instanceBase + (ulong)effectiveOff;

                var childHops = new List<UnrealChainHop>(parentBaseHops.Count + 1);
                childHops.AddRange(parentBaseHops);
                childHops.Add(new UnrealChainHop(effectiveOff, dereference: false));

                var child = new UnrealTreeNode
                {
                    Label = prop.Name,
                    TypeLabel = prop.DisplayType,
                    OwnerClassName = prop.OwnerClassName,
                    Address = fieldAddr,
                    StructMetaAddress = prop.Kind == UnrealPropertyKind.Struct ? prop.TargetStructAddress : prop.TargetClassAddress,
                    OffsetFromParent = effectiveOff,
                    Kind = prop.Kind,
                    PropertyMeta = prop,
                    CanExpand = prop.IsExpandable,
                    IsEditable = IsKindEditable(prop.Kind),
                    RootAnchorKey = parent.RootAnchorKey,
                    RootModuleName = parent.RootModuleName,
                    RootModuleOffset = parent.RootModuleOffset,
                    PathHops = childHops
                };

                RefreshNodeValue(child);
                output.Add(child);
            }
        }

        public void RefreshNodeValue(UnrealTreeNode node)
        {
            if (!_process.IsAttached || node.Address < 0x10000UL)
            {
                node.ValueText = "UNREADABLE";
                return;
            }

            switch (node.Kind)
            {
                case UnrealPropertyKind.Bool:
                    if (node.IsPackedBit)
                    {
                        if (_process.ReadBit(node.Address, node.BitMask, out bool bitVal))
                            node.ValueText = bitVal ? "1 (True)" : "0 (False)";
                        else
                            node.ValueText = "?";
                    }
                    else
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 1);
                        node.ValueText = b is not null ? (b[0] != 0 ? "1 (True)" : "0 (False)") : "?";
                    }
                    break;

                case UnrealPropertyKind.Byte:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 1);
                        node.ValueText = b is not null ? b[0].ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.Int8:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 1);
                        node.ValueText = b is not null ? unchecked((sbyte)b[0]).ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.Int16:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 2);
                        node.ValueText = b is not null ? BinaryPrimitives.ReadInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.UInt16:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 2);
                        node.ValueText = b is not null ? BinaryPrimitives.ReadUInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.Int32:
                case UnrealPropertyKind.Enum:
                    {
                        int sz = node.PropertyMeta is not null && node.PropertyMeta.ElementSize > 0 ? node.PropertyMeta.ElementSize : 4;
                        byte[]? b = _process.ReadBytesExact(node.Address, sz);
                        if (b is null) { node.ValueText = "?"; break; }
                        long v = sz switch
                        {
                            1 => b[0],
                            2 => BinaryPrimitives.ReadInt16LittleEndian(b),
                            8 => BinaryPrimitives.ReadInt64LittleEndian(b),
                            _ => BinaryPrimitives.ReadInt32LittleEndian(b)
                        };
                        node.ValueText = v.ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnrealPropertyKind.UInt32:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        node.ValueText = b is not null ? BinaryPrimitives.ReadUInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.Int64:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 8);
                        node.ValueText = b is not null ? BinaryPrimitives.ReadInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.UInt64:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 8);
                        node.ValueText = b is not null ? BinaryPrimitives.ReadUInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture) : "?";
                        break;
                    }

                case UnrealPropertyKind.Float:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        if (b is null) { node.ValueText = "?"; break; }
                        float f = BinaryPrimitives.ReadSingleLittleEndian(b);
                        node.ValueText = float.IsFinite(f) ? f.ToString("0.###", CultureInfo.InvariantCulture) : "NaN";
                        break;
                    }

                case UnrealPropertyKind.Double:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 8);
                        if (b is null) { node.ValueText = "?"; break; }
                        double d = BinaryPrimitives.ReadDoubleLittleEndian(b);
                        node.ValueText = double.IsFinite(d) ? d.ToString("0.###", CultureInfo.InvariantCulture) : "NaN";
                        break;
                    }

                case UnrealPropertyKind.Object:
                case UnrealPropertyKind.Class:
                    {
                        if (node.DerefObjectAddress == node.Address && node.OffsetFromParent == 0 && !node.IsArrayElement)
                        {
                            string ownName = ReadObjectName(node.Address);
                            node.ValueText = $"0x{node.Address:X}" + (!string.IsNullOrEmpty(ownName) ? $" ({ownName})" : string.Empty);
                            break;
                        }

                        if (_process.ReadPointer(node.Address, out ulong ptr) && _process.IsValidUserAddress(ptr))
                        {
                            node.DerefObjectAddress = ptr;
                            ulong cAddr = ReadObjectClass(ptr);
                            string cName = cAddr >= 0x10000UL ? ReadObjectName(cAddr) : string.Empty;
                            string oName = ReadObjectName(ptr);
                            node.ValueText = $"-> 0x{ptr:X} ({(string.IsNullOrEmpty(cName) ? "Obj" : cName)} :: {oName})";
                            node.CanExpand = true;
                        }
                        else
                        {
                            node.DerefObjectAddress = 0;
                            node.ValueText = "NULL";
                            node.CanExpand = false;
                        }
                        break;
                    }

                case UnrealPropertyKind.WeakObject:
                    {
                        ulong target = ResolveWeakObjectPtr(node.Address);
                        if (_process.IsValidUserAddress(target))
                        {
                            node.DerefObjectAddress = target;
                            string oName = ReadObjectName(target);
                            node.ValueText = $"-> 0x{target:X} ({oName})";
                            node.CanExpand = true;
                        }
                        else
                        {
                            node.DerefObjectAddress = 0;
                            node.ValueText = "NULL (Weak)";
                            node.CanExpand = false;
                        }
                        break;
                    }

                case UnrealPropertyKind.Array:
                    {
                        byte[]? hdr = _process.ReadBytesExact(node.Address, 16);
                        if (hdr is null) { node.ValueText = "[?]"; break; }
                        ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0, 8));
                        int num = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(8, 4));
                        int max = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(12, 4));
                        node.ArrayCount = num;
                        bool valid = _process.IsValidUserAddress(dataPtr) && num > 0 && num <= 100_000 && max >= num;
                        node.CanExpand = valid;
                        node.ValueText = valid ? $"[{num} / {max}] @ 0x{dataPtr:X}" : $"[{num} / {max}] (Empty)";
                        break;
                    }

                case UnrealPropertyKind.Map:
                    {
                        if (TryReadScriptMapHeader(node.Address, out ulong dataPtr, out _, out int activeCount, out _, out _, out _))
                        {
                            node.ArrayCount = activeCount;
                            bool valid = activeCount > 0 && (node.PropertyMeta?.MapSetElementSize ?? 0) > 0;
                            node.CanExpand = valid;
                            node.ValueText = valid ? $"[{activeCount} entries] @ 0x{dataPtr:X}" : $"[{activeCount} entries] (Empty)";
                        }
                        else
                        {
                            node.ArrayCount = 0;
                            node.CanExpand = false;
                            node.ValueText = "[0 entries] (Empty)";
                        }
                        break;
                    }

                case UnrealPropertyKind.Struct:
                    node.ValueText = FormatStructPreview(node);
                    break;

                case UnrealPropertyKind.Name:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        if (b is null) { node.ValueText = "?"; break; }
                        uint idx = BinaryPrimitives.ReadUInt32LittleEndian(b);
                        string name = ReadFName(idx);
                        node.ValueText = string.IsNullOrEmpty(name) ? $"FName({idx})" : $"\"{name}\"";
                        break;
                    }

                case UnrealPropertyKind.String:
                    node.ValueText = ReadFString(node.Address);
                    break;

                default:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        node.ValueText = b is not null ? $"0x{BinaryPrimitives.ReadUInt32LittleEndian(b):X8}" : "?";
                        break;
                    }
            }
        }

        public bool WriteNodeValue(UnrealTreeNode node, string textValue, MemoryEditHistory editHistory, out string message)
        {
            message = string.Empty;
            if (!_process.IsAttached || node.Address < 0x10000UL)
            {
                message = "INVALID TARGET ADDRESS";
                return false;
            }

            string clean = textValue.Trim();

            if (node.Kind == UnrealPropertyKind.Bool)
            {
                bool targetBool = clean is "1" or "true" or "True" or "TRUE" or "yes" or "on";
                if (clean is not ("0" or "1" or "true" or "True" or "TRUE" or "false" or "False" or "FALSE" or "yes" or "no" or "on" or "off"))
                {
                    message = "ENTER 0 / 1 OR FALSE / TRUE FOR BOOL FIELD";
                    return false;
                }

                bool ok = node.IsPackedBit
                    ? editHistory.WriteBitWithUndo(node.Address, node.BitMask, node.BitIndex, targetBool, node.Label)
                    : editHistory.WriteNumberWithUndo(node.Address, ScanValueType.Byte, targetBool ? 1 : 0, node.Label);

                if (ok)
                {
                    RefreshNodeValue(node);
                    message = node.IsPackedBit
                        ? $"SET {node.Label} (BIT {node.BitIndex}, MASK 0x{node.BitMask:X2}) = {(targetBool ? 1 : 0)} (UNDO SAVED)"
                        : $"SET {node.Label} = {(targetBool ? 1 : 0)} (UNDO SAVED)";
                }
                else
                {
                    message = $"WRITE FAILED AT 0x{node.Address:X}";
                }
                return ok;
            }

            if (!ValueCodec.TryParseDouble(clean, out double parsed))
            {
                message = "ENTER A VALID NUMBER";
                return false;
            }

            ScanValueType vt = node.PropertyMeta?.ToScanValueType() ?? ScanValueType.Int32;
            if (node.Kind == UnrealPropertyKind.Enum && node.PropertyMeta is not null)
            {
                vt = node.PropertyMeta.ElementSize switch
                {
                    1 => ScanValueType.Byte,
                    2 => ScanValueType.Int16,
                    8 => ScanValueType.Int64,
                    _ => ScanValueType.Int32
                };
            }

            bool written = editHistory.WriteNumberWithUndo(node.Address, vt, parsed, node.Label);
            if (written)
            {
                RefreshNodeValue(node);
                message = $"SET {node.Label} = {node.ValueText} (UNDO SAVED)";
            }
            else
            {
                message = $"WRITE FAILED AT 0x{node.Address:X}";
            }
            return written;
        }

        public UnrealStructInfo GetOrReadStructInfo(ulong structAddress)
        {
            if (_structCache.TryGetValue(structAddress, out UnrealStructInfo? cached))
                return cached;

            var info = new UnrealStructInfo
            {
                StructAddress = structAddress,
                Name = ReadObjectName(structAddress)
            };

            if (string.IsNullOrEmpty(info.Name)) info.Name = $"Struct_0x{structAddress:X}";

            byte[]? propSizeBytes = _process.ReadBytesExact(structAddress + (ulong)Layout.UStructPropertiesSizeOffset, 4);
            if (propSizeBytes is not null)
                info.PropertiesSize = BinaryPrimitives.ReadInt32LittleEndian(propSizeBytes);

            var visited = new HashSet<ulong>();
            var props = new List<UnrealPropertyMeta>(64);
            ulong cursor = structAddress;

            for (int depth = 0; depth < 24 && _process.IsValidUserAddress(cursor) && visited.Add(cursor); depth++)
            {
                string ownerName = ReadObjectName(cursor);
                if (string.IsNullOrEmpty(ownerName)) ownerName = $"Class_0x{cursor:X}";
                info.InheritanceChain.Add(ownerName);

                if (Layout.UsesFProperty)
                    ReadFPropertiesOnStruct(cursor, ownerName, props);
                else
                    ReadLegacyUPropertiesOnStruct(cursor, ownerName, props);

                if (!_process.ReadPointer(cursor + (ulong)Layout.UStructSuperStructOffset, out ulong superPtr) ||
                    !_process.IsValidUserAddress(superPtr) || superPtr == cursor)
                    break;

                if (depth == 0)
                {
                    info.SuperAddress = superPtr;
                    info.SuperName = ReadObjectName(superPtr);
                }

                cursor = superPtr;
            }

            info.Properties = props
                .OrderBy(p => p.EffectiveByteOffset)
                .ThenBy(p => p.BitIndex)
                .ToList();

            _structCache[structAddress] = info;
            return info;
        }

        public List<UnrealPropertyMeta> ReadDirectStructProperties(
            ulong structAddress,
            out ulong superAddress,
            out string superName,
            out int propertiesSize)
        {
            superAddress = 0;
            superName = string.Empty;
            propertiesSize = 0;

            var ownProps = new List<UnrealPropertyMeta>(32);
            if (!IsReady || !_process.IsValidUserAddress(structAddress))
                return ownProps;

            string ownerName = ReadObjectName(structAddress);
            if (string.IsNullOrEmpty(ownerName)) ownerName = $"Struct_0x{structAddress:X}";

            byte[]? sizeBytes = _process.ReadBytesExact(structAddress + (ulong)Layout.UStructPropertiesSizeOffset, 4);
            if (sizeBytes is not null)
                propertiesSize = BinaryPrimitives.ReadInt32LittleEndian(sizeBytes);

            if (_process.ReadPointer(structAddress + (ulong)Layout.UStructSuperStructOffset, out ulong superPtr) &&
                _process.IsValidUserAddress(superPtr) && superPtr != structAddress)
            {
                superAddress = superPtr;
                superName = ReadObjectName(superPtr);
            }

            if (Layout.UsesFProperty)
                ReadFPropertiesOnStruct(structAddress, ownerName, ownProps);
            else
                ReadLegacyUPropertiesOnStruct(structAddress, ownerName, ownProps);

            return ownProps
                .OrderBy(p => p.EffectiveByteOffset)
                .ThenBy(p => p.BitIndex)
                .ToList();
        }

        private void ReadFPropertiesOnStruct(ulong structAddr, string ownerName, List<UnrealPropertyMeta> output)
        {
            if (!_process.ReadPointer(structAddr + (ulong)Layout.UStructChildPropertiesOffset, out ulong fieldPtr) ||
                !_process.IsValidUserAddress(fieldPtr))
                return;

            var seen = new HashSet<ulong>();
            int safety = 0;

            while (_process.IsValidUserAddress(fieldPtr) && seen.Add(fieldPtr) && safety++ < 1024)
            {
                UnrealPropertyMeta? prop = ReadSingleFProperty(fieldPtr, ownerName);
                if (prop is not null)
                    output.Add(prop);

                if (!_process.ReadPointer(fieldPtr + (ulong)Layout.FFieldNextOffset, out ulong nextPtr))
                    break;
                fieldPtr = nextPtr;
            }
        }

        private UnrealPropertyMeta? ReadSingleFProperty(ulong fieldPtr, string ownerName, int recursionDepth = 0)
        {
            if (recursionDepth > 2) return null;

            byte[]? buf = _process.ReadBytesExact(fieldPtr, 0x90);
            if (buf is null) return null;

            ulong fieldClassPtr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(Layout.FFieldClassOffset, 8));
            if (!_process.IsValidUserAddress(fieldClassPtr)) return null;

            string typeName = ReadFNameAt(fieldClassPtr + (ulong)Layout.FFieldClassNameOffset);
            if (string.IsNullOrEmpty(typeName)) return null;

            uint nameIdx = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(Layout.FFieldNameOffset, 4));
            string propName = ReadFName(nameIdx);
            if (string.IsNullOrEmpty(propName)) propName = $"Prop_0x{fieldPtr:X}";

            int arrayDim = Layout.FPropertyArrayDimOffset + 4 <= buf.Length
                ? BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(Layout.FPropertyArrayDimOffset, 4))
                : 1;
            if (arrayDim < 1 || arrayDim > 255) arrayDim = 1;
            int elemSize = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(Layout.FPropertyElementSizeOffset, 4));
            int offsetInternal = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(Layout.FPropertyOffsetInternalOffset, 4));

            if (offsetInternal < 0 || offsetInternal > 0x200000 || elemSize < 0 || elemSize > 0x100000)
                return null;

            UnrealPropertyKind kind = ClassifyPropertyTypeName(typeName);
            var meta = new UnrealPropertyMeta
            {
                PropertyAddress = fieldPtr,
                Name = propName,
                TypeName = typeName,
                OwnerClassName = ownerName,
                Kind = kind,
                Offset = offsetInternal,
                ArrayDim = arrayDim,
                ElementSize = elemSize
            };

            if (kind == UnrealPropertyKind.Bool && Layout.FBoolPropertyFieldMaskOffset < buf.Length)
            {
                byte fieldSize = buf[Layout.FBoolPropertyFieldSizeOffset];
                byte byteOff = buf[Layout.FBoolPropertyByteOffsetOffset];
                byte byteMask = buf[Layout.FBoolPropertyByteMaskOffset];
                byte fieldMask = buf[Layout.FBoolPropertyFieldMaskOffset];

                if (fieldSize > 0 && fieldSize <= 8 && byteOff < 8 && byteMask != 0)
                {
                    meta.BoolByteOffset = byteOff;
                    meta.BoolByteMask = byteMask;
                    meta.BoolFieldMask = fieldMask;
                }
            }
            else if ((kind == UnrealPropertyKind.Object || kind == UnrealPropertyKind.WeakObject || kind == UnrealPropertyKind.Class) &&
                     Layout.FObjectPropertyClassOffset + 8 <= buf.Length)
            {
                ulong targetCls = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(Layout.FObjectPropertyClassOffset, 8));
                if (_process.IsValidUserAddress(targetCls))
                {
                    meta.TargetClassAddress = targetCls;
                    meta.TargetTypeName = ReadObjectName(targetCls);
                }
            }
            else if (kind == UnrealPropertyKind.Struct && Layout.FStructPropertyStructOffset + 8 <= buf.Length)
            {
                ulong targetStruct = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(Layout.FStructPropertyStructOffset, 8));
                if (_process.IsValidUserAddress(targetStruct))
                {
                    meta.TargetStructAddress = targetStruct;
                    meta.TargetTypeName = ReadObjectName(targetStruct);
                }
            }
            else if (kind == UnrealPropertyKind.Array && Layout.FArrayPropertyInnerOffset + 8 <= buf.Length)
            {
                ulong innerPtr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(Layout.FArrayPropertyInnerOffset, 8));
                if (_process.IsValidUserAddress(innerPtr))
                    meta.InnerProperty = ReadSingleFProperty(innerPtr, ownerName, recursionDepth + 1);
            }
            else if (kind == UnrealPropertyKind.Map)
            {
                PopulateFMapPropertyMeta(fieldPtr, meta, ownerName, recursionDepth);
            }

            return meta;
        }

        private void PopulateFMapPropertyMeta(ulong fieldPtr, UnrealPropertyMeta meta, string ownerName, int recursionDepth)
        {
            byte[]? mapBuf = _process.ReadBytesExact(fieldPtr, 0xB0);
            if (mapBuf is null) return;

            int[] keyCandidates = { Layout.FMapPropertyKeyPropOffset, 0x78, 0x70, 0x80 };
            int matchedKeyOff = -1;
            ulong keyPtr = 0;
            ulong valPtr = 0;

            foreach (int off in keyCandidates.Distinct())
            {
                if (off < 0x60 || off + 0x10 > mapBuf.Length) continue;
                ulong candKey = BinaryPrimitives.ReadUInt64LittleEndian(mapBuf.AsSpan(off, 8));
                ulong candVal = BinaryPrimitives.ReadUInt64LittleEndian(mapBuf.AsSpan(off + 8, 8));

                if (candKey != candVal && IsValidFPropertyPointer(candKey) && IsValidFPropertyPointer(candVal))
                {
                    matchedKeyOff = off;
                    keyPtr = candKey;
                    valPtr = candVal;
                    Layout.FMapPropertyKeyPropOffset = off;
                    Layout.FMapPropertyValuePropOffset = off + 8;
                    Layout.FMapPropertyMapLayoutOffset = off + 16;
                    break;
                }
            }

            if (matchedKeyOff < 0) return;

            meta.KeyProperty = ReadSingleFProperty(keyPtr, ownerName, recursionDepth + 1);
            meta.ValueProperty = ReadSingleFProperty(valPtr, ownerName, recursionDepth + 1);

            int keySz = Math.Max(1, meta.KeyProperty?.ElementSize ?? 8);
            int valSz = Math.Max(1, meta.ValueProperty?.ElementSize ?? 8);
            int keyAlign = InferPropertyAlignment(meta.KeyProperty);
            int valAlign = InferPropertyAlignment(meta.ValueProperty);

            int calcValOff = AlignUp(keySz, valAlign);
            int pairAlign = Math.Max(keyAlign, valAlign);
            int pairSize = AlignUp(calcValOff + valSz, pairAlign);
            int calcHashNextOff = AlignUp(pairSize, 4);
            int calcHashIdxOff = calcHashNextOff + 4;
            int setAlign = Math.Max(4, pairAlign);
            int calcStride = Math.Max(16, AlignUp(calcHashIdxOff + 4, setAlign));

            int layoutOff = matchedKeyOff + 16;
            if (layoutOff + 20 <= mapBuf.Length)
            {
                int vOff = BinaryPrimitives.ReadInt32LittleEndian(mapBuf.AsSpan(layoutOff + 0x00, 4));
                int w1 = BinaryPrimitives.ReadInt32LittleEndian(mapBuf.AsSpan(layoutOff + 0x04, 4));
                int w2 = BinaryPrimitives.ReadInt32LittleEndian(mapBuf.AsSpan(layoutOff + 0x08, 4));
                int w3 = BinaryPrimitives.ReadInt32LittleEndian(mapBuf.AsSpan(layoutOff + 0x0C, 4));
                int w4 = BinaryPrimitives.ReadInt32LittleEndian(mapBuf.AsSpan(layoutOff + 0x10, 4));

                bool modernLayout =
                    vOff >= keySz && vOff <= keySz + 16 &&
                    w1 >= vOff + valSz &&
                    w2 == w1 + 4 &&
                    w3 > 0 && w3 <= 64 && BitOperations.IsPow2((uint)w3) &&
                    w4 >= w2 + 4 && w4 <= 0x10000;

                bool legacyLayout =
                    !modernLayout &&
                    vOff >= keySz && vOff <= keySz + 16 &&
                    w2 >= vOff + valSz &&
                    w3 == w2 + 4 &&
                    w1 >= w3 + 4 && w1 <= 0x10000;

                if (modernLayout)
                {
                    meta.MapValueOffset = vOff;
                    meta.MapSetElementSize = w4;
                    return;
                }

                if (legacyLayout)
                {
                    meta.MapValueOffset = vOff;
                    meta.MapSetElementSize = w1;
                    return;
                }
            }

            meta.MapValueOffset = calcValOff;
            meta.MapSetElementSize = calcStride;
        }

        private bool IsValidFPropertyPointer(ulong ptr)
        {
            if (!_process.IsValidUserAddress(ptr)) return false;
            if (!_process.ReadPointer(ptr + (ulong)Layout.FFieldClassOffset, out ulong fCls) ||
                !_process.IsValidUserAddress(fCls))
                return false;

            string clsName = ReadFNameAt(fCls + (ulong)Layout.FFieldClassNameOffset);
            return clsName.EndsWith("Property", StringComparison.Ordinal);
        }

        private static int InferPropertyAlignment(UnrealPropertyMeta? prop)
        {
            if (prop is null) return 8;
            return prop.Kind switch
            {
                UnrealPropertyKind.Bool or UnrealPropertyKind.Byte or UnrealPropertyKind.Int8 => 1,
                UnrealPropertyKind.Int16 or UnrealPropertyKind.UInt16 => 2,
                UnrealPropertyKind.Int32 or UnrealPropertyKind.UInt32 or UnrealPropertyKind.Float or UnrealPropertyKind.Name => 4,
                UnrealPropertyKind.Enum => Math.Clamp(prop.ElementSize > 0 ? prop.ElementSize : 4, 1, 8),
                UnrealPropertyKind.Struct => prop.ElementSize >= 8 ? 8 : (prop.ElementSize >= 4 ? 4 : Math.Max(1, prop.ElementSize)),
                _ => 8
            };
        }

        private static int AlignUp(int value, int align)
        {
            if (align <= 1) return value;
            int rem = value % align;
            return rem == 0 ? value : value + (align - rem);
        }

        private void ReadLegacyUPropertiesOnStruct(ulong structAddr, string ownerName, List<UnrealPropertyMeta> output)
        {
            if (!_process.ReadPointer(structAddr + (ulong)Layout.UStructChildrenOffset, out ulong childPtr) ||
                !_process.IsValidUserAddress(childPtr))
                return;

            var seen = new HashSet<ulong>();
            int safety = 0;

            while (_process.IsValidUserAddress(childPtr) && seen.Add(childPtr) && safety++ < 1024)
            {
                ulong clsPtr = ReadObjectClass(childPtr);
                string typeName = clsPtr >= 0x10000UL ? ReadObjectName(clsPtr) : string.Empty;

                if (typeName.EndsWith("Property", StringComparison.Ordinal))
                {
                    byte[]? buf = _process.ReadBytesExact(childPtr, 0x90);
                    if (buf is not null)
                    {
                        string propName = ReadObjectName(childPtr);
                        int elemSize = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(0x34, 4));
                        int offset = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(0x44, 4));

                        if (offset >= 0 && offset < 0x100000)
                        {
                            UnrealPropertyKind kind = ClassifyPropertyTypeName(typeName);
                            var meta = new UnrealPropertyMeta
                            {
                                PropertyAddress = childPtr,
                                Name = propName,
                                TypeName = typeName,
                                OwnerClassName = ownerName,
                                Kind = kind,
                                Offset = offset,
                                ElementSize = Math.Max(1, elemSize)
                            };

                            if (kind == UnrealPropertyKind.Bool)
                            {
                                meta.BoolByteOffset = buf[0x71];
                                meta.BoolByteMask = buf[0x72];
                                meta.BoolFieldMask = buf[0x73];
                            }
                            else if (kind == UnrealPropertyKind.Object)
                            {
                                ulong tCls = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(0x70, 8));
                                if (_process.IsValidUserAddress(tCls))
                                {
                                    meta.TargetClassAddress = tCls;
                                    meta.TargetTypeName = ReadObjectName(tCls);
                                }
                            }
                            else if (kind == UnrealPropertyKind.Struct)
                            {
                                ulong tStruct = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(0x70, 8));
                                if (_process.IsValidUserAddress(tStruct))
                                {
                                    meta.TargetStructAddress = tStruct;
                                    meta.TargetTypeName = ReadObjectName(tStruct);
                                }
                            }

                            output.Add(meta);
                        }
                    }
                }

                if (!_process.ReadPointer(childPtr + 0x28UL, out ulong nextPtr))
                    break;
                childPtr = nextPtr;
            }
        }

        private bool DiscoverFNamePool(ModuleEntry mainExe, ulong hintGNames, UnrealLayoutOffsets layout, CancellationToken ct)
        {
            if (hintGNames >= 0x10000UL && ValidateFNamePoolCandidate(hintGNames, layout))
                return true;

            for (int p = 0; p < GNamesAobPatterns.Length && !ct.IsCancellationRequested; p++)
            {
                List<ulong> matches = _aobScanner.FindModulePatternMatches(mainExe.Name, GNamesAobPatterns[p], 8, ct);
                for (int m = 0; m < matches.Count; m++)
                {
                    if (TryResolveRipOperandInPattern(matches[m], GNamesAobPatterns[p], out ulong target))
                    {
                        if (ValidateFNamePoolCandidate(target, layout))
                            return true;

                        if (target > 0x10UL && ValidateFNamePoolCandidate(target - 0x10UL, layout))
                            return true;
                    }
                }
            }

            return ScanModuleDataForFNamePool(mainExe, layout, ct);
        }

        private bool ValidateFNamePoolCandidate(ulong poolAddr, UnrealLayoutOffsets layout)
        {
            if (!_process.IsValidUserAddress(poolAddr)) return false;

            int[] blockOffsets = { 0x10, 0x00, 0x08 };
            int[] lenShifts = { 6, 1, 5 };

            for (int bo = 0; bo < blockOffsets.Length; bo++)
            {
                int blockOff = blockOffsets[bo];
                if (!_process.ReadPointer(poolAddr + (ulong)blockOff, out ulong block0) ||
                    !_process.IsValidUserAddress(block0))
                    continue;

                byte[]? probe = _process.ReadBytesExact(block0, 64);
                if (probe is null) continue;

                ushort hdr0 = BinaryPrimitives.ReadUInt16LittleEndian(probe.AsSpan(0, 2));
                bool isWide0 = (hdr0 & 1) != 0;
                if (isWide0) continue;

                for (int ls = 0; ls < lenShifts.Length; ls++)
                {
                    int shift = lenShifts[ls];
                    int len0 = (hdr0 >> shift) & 0x3FF;
                    if (len0 != 4) continue;

                    if (probe[2] == 'N' && probe[3] == 'o' && probe[4] == 'n' && probe[5] == 'e')
                    {
                        int nextOff = (2 + 4 + 1) & ~1;
                        if (nextOff + 8 <= probe.Length)
                        {
                            ushort hdr1 = BinaryPrimitives.ReadUInt16LittleEndian(probe.AsSpan(nextOff, 2));
                            int len1 = (hdr1 >> shift) & 0x3FF;
                            if (len1 >= 4 && len1 <= 32 && nextOff + 2 + len1 <= probe.Length)
                            {
                                string second = Encoding.ASCII.GetString(probe, nextOff + 2, len1);
                                if (IsPlausibleAsciiIdentifier(second))
                                {
                                    layout.GNamesAddress = poolAddr;
                                    layout.FNamePoolBlocksOffset = blockOff;
                                    layout.FNameEntryLenShift = shift;
                                    layout.FNameEntryStride = 2;
                                    layout.FNameEntryHeaderSize = 2;
                                    layout.UsesFNamePool = true;
                                    return true;
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }

        private bool ScanModuleDataForFNamePool(ModuleEntry mainExe, UnrealLayoutOffsets layout, CancellationToken ct)
        {
            List<MemoryRegion> regions = _process.QueryRegions(writableOnly: true, includeImages: true, includeMapped: false)
                .Where(r => r.BaseAddress >= mainExe.BaseAddress && r.BaseAddress < mainExe.EndAddress)
                .ToList();

            foreach (MemoryRegion reg in regions)
            {
                if (ct.IsCancellationRequested) return false;
                if (reg.RegionSize > 64UL * 1024UL * 1024UL) continue;

                byte[]? buf = _process.ReadBytesExact(reg.BaseAddress, (int)reg.RegionSize);
                if (buf is null) continue;

                for (int i = 0; i + 16 <= buf.Length; i += 8)
                {
                    ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(i, 8));
                    if (ptr < 0x10000000UL || !_process.IsValidUserAddress(ptr)) continue;
                    if (_process.FindModuleContaining(ptr) is not null) continue;

                    byte[]? head = _process.ReadBytesExact(ptr, 8);
                    if (head is null) continue;

                    if (head[2] == 'N' && head[3] == 'o' && head[4] == 'n' && head[5] == 'e')
                    {
                        ulong candidateBase = reg.BaseAddress + (ulong)i;
                        if (candidateBase >= 0x10UL && ValidateFNamePoolCandidate(candidateBase - 0x10UL, layout))
                            return true;
                        if (ValidateFNamePoolCandidate(candidateBase, layout))
                            return true;
                    }
                }
            }

            return false;
        }

        private bool DiscoverGObjects(
            ModuleEntry mainExe,
            ulong hintGObjects,
            UnrealLayoutOffsets layout,
            out string diagnostics,
            CancellationToken ct)
        {
            Layout = layout;
            diagnostics = string.Empty;

            int[] probeOffsets = { 0, 0x10, -0x10, -0x14, -0x18, -0x1C };

            bool TryAround(ulong addr)
            {
                for (int i = 0; i < probeOffsets.Length; i++)
                {
                    long shifted = unchecked((long)addr + probeOffsets[i]);
                    if (shifted < 0x10000L) continue;
                    if (ValidateGObjectsCandidate((ulong)shifted, mainExe, layout))
                        return true;
                }
                return false;
            }

            if (hintGObjects >= 0x10000UL && TryAround(hintGObjects))
                return true;

            for (int p = 0; p < GObjectsAobPatterns.Length && !ct.IsCancellationRequested; p++)
            {
                List<ulong> matches = _aobScanner.FindModulePatternMatches(mainExe.Name, GObjectsAobPatterns[p], 48, ct);
                for (int m = 0; m < matches.Count; m++)
                {
                    if (TryResolveRipOperandInPattern(matches[m], GObjectsAobPatterns[p], out ulong target) &&
                        TryAround(target))
                    {
                        return true;
                    }
                }
            }

            return ScanModuleDataForGObjects(mainExe, layout, out diagnostics, ct);
        }

        private bool ValidateGObjectsCandidate(ulong objObjectsAddr, ModuleEntry mainExe, UnrealLayoutOffsets layout)
        {
            if (!_process.IsValidUserAddress(objObjectsAddr) || (objObjectsAddr & 7UL) != 0)
                return false;

            byte[]? hdr = _process.ReadBytesExact(objObjectsAddr, 0x28);
            if (hdr is null) return false;

            ulong objectsPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x00, 8));
            if (!_process.IsValidUserAddress(objectsPtr) || (objectsPtr & 7UL) != 0)
                return false;

            if (objectsPtr >= mainExe.BaseAddress && objectsPtr < mainExe.EndAddress)
                return false;

            int matchedNumElements = -1;
            int matchedChunkSize = 65536;
            int[] countBases = { 0x10, 0x08, 0x18 };
            int[] chunkSizes = { 65536, 32768, 131072, 16384 };

            for (int cb = 0; cb < countBases.Length && matchedNumElements < 0; cb++)
            {
                int off = countBases[cb];
                int maxElements = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(off + 0x00, 4));
                int numElements = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(off + 0x04, 4));
                int maxChunks = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(off + 0x08, 4));
                int numChunks = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(off + 0x0C, 4));

                if (numElements < 1000 || numElements > 33_554_432) continue;
                if (maxElements < numElements || maxElements > 67_108_864) continue;
                if (maxChunks < 1 || maxChunks > 2048) continue;
                if (numChunks < 1 || numChunks > maxChunks) continue;

                for (int csIdx = 0; csIdx < chunkSizes.Length; csIdx++)
                {
                    int cs = chunkSizes[csIdx];
                    int minChunks = (numElements + cs - 1) / cs;
                    int expMaxChunks = (maxElements + cs - 1) / cs;
                    if (numChunks >= minChunks && Math.Abs(maxChunks - expMaxChunks) <= 2)
                    {
                        matchedNumElements = numElements;
                        matchedChunkSize = cs;
                        break;
                    }
                }
            }

            if (matchedNumElements < 0) return false;

            if (!_process.ReadPointer(objectsPtr, out ulong chunk0) ||
                !_process.IsValidUserAddress(chunk0) ||
                (chunk0 & 7UL) != 0)
                return false;

            byte[] sample = new byte[256 * 32];
            if (!_process.ReadBytes(chunk0, sample, sample.Length, out int sampleRead) || sampleRead < 24 * 8)
                return false;

            byte[] objHdr = new byte[0x20];
            int[] strides = { 24, 16, 32 };

            foreach (int stride in strides)
            {
                int validStructural = 0;
                int validNamed = 0;
                int maxItems = Math.Min(256, sampleRead / stride);

                for (int i = 0; i < maxItems; i++)
                {
                    ulong uobj = BinaryPrimitives.ReadUInt64LittleEndian(sample.AsSpan(i * stride, 8));
                    if (!_process.IsValidUserAddress(uobj) || (uobj & 7UL) != 0) continue;

                    if (!_process.ReadBytes(uobj, objHdr, 0x20, out int objRead) || objRead < 0x20)
                        continue;

                    ulong vtable = BinaryPrimitives.ReadUInt64LittleEndian(objHdr.AsSpan(0x00, 8));
                    int internalIndex = BinaryPrimitives.ReadInt32LittleEndian(objHdr.AsSpan(0x0C, 4));
                    ulong clsPtr = BinaryPrimitives.ReadUInt64LittleEndian(objHdr.AsSpan(0x10, 8));
                    uint nameIdx = BinaryPrimitives.ReadUInt32LittleEndian(objHdr.AsSpan(0x18, 4));

                    if (!_process.IsValidUserAddress(clsPtr) || (clsPtr & 7UL) != 0)
                        continue;

                    bool vtableInExe = (vtable >= mainExe.BaseAddress && vtable < mainExe.EndAddress) ||
                                       _process.FindModuleContaining(vtable) is not null;

                    if (vtableInExe && internalIndex == i)
                        validStructural++;

                    string name = ReadFName(nameIdx);
                    if (name.Length >= 2 && IsPlausibleUnrealName(name))
                        validNamed++;

                    if (validStructural >= 6 || validNamed >= 6)
                        break;
                }

                if (validStructural >= 6 || validNamed >= 6)
                {
                    layout.GObjectsAddress = objObjectsAddr;
                    layout.FUObjectObjectsPtr = objectsPtr;
                    layout.FUObjectNumElements = matchedNumElements;
                    layout.FUObjectItemSize = stride;
                    layout.FUObjectChunkSize = matchedChunkSize;
                    return true;
                }
            }

            return false;
        }

        private bool ScanModuleDataForGObjects(
            ModuleEntry mainExe,
            UnrealLayoutOffsets layout,
            out string diagnostics,
            CancellationToken ct)
        {
            List<(ulong Start, ulong Size)> ranges = ReadWritablePeSections(mainExe.BaseAddress);

            if (ranges.Count == 0)
            {
                ranges = _process.QueryRegions(writableOnly: true, includeImages: true, includeMapped: false)
                    .Where(r => r.BaseAddress >= mainExe.BaseAddress && r.BaseAddress < mainExe.EndAddress)
                    .Select(r => (r.BaseAddress, r.RegionSize))
                    .ToList();
            }

            const int chunkSize = 2 * 1024 * 1024;
            const int overlap = 0x30;
            byte[] buf = new byte[chunkSize + overlap];
            int[] countBases = { 0x10, 0x08, 0x18 };

            long bytesScanned = 0;
            int candidatesTested = 0;

            for (int r = 0; r < ranges.Count && !ct.IsCancellationRequested; r++)
            {
                var (secStart, secSize) = ranges[r];
                if (secSize < 0x28UL || secSize > 512UL * 1024UL * 1024UL) continue;

                ulong offset = 0;
                while (offset < secSize && !ct.IsCancellationRequested)
                {
                    ulong remaining = secSize - offset;
                    int toRead = (int)Math.Min((ulong)(chunkSize + overlap), remaining);
                    int advance = (int)Math.Min((ulong)chunkSize, remaining);
                    ulong chunkBase = secStart + offset;

                    if (_process.ReadBytes(chunkBase, buf, toRead, out int read) && read >= 0x28)
                    {
                        bytesScanned += Math.Min(read, advance);
                        ReadOnlySpan<byte> span = buf.AsSpan(0, read);
                        int maxStart = Math.Min(advance - 1, read - 0x28);

                        for (int i = 0; i <= maxStart; i += 8)
                        {
                            ulong objectsPtr = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i, 8));
                            if (!_process.IsValidUserAddress(objectsPtr) || (objectsPtr & 7UL) != 0)
                                continue;
                            if (objectsPtr >= mainExe.BaseAddress && objectsPtr < mainExe.EndAddress)
                                continue;

                            bool plausible = false;
                            for (int cb = 0; cb < countBases.Length; cb++)
                            {
                                int off = i + countBases[cb];
                                int maxElems = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(off + 0x00, 4));
                                int numElems = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(off + 0x04, 4));
                                int maxChunks = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(off + 0x08, 4));
                                int numChunks = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(off + 0x0C, 4));

                                if (numElems < 2000 || numElems > 33_554_432) continue;
                                if (maxElems < numElems || maxElems > 67_108_864) continue;
                                if (maxChunks < 1 || maxChunks > 2048) continue;
                                if (numChunks < 1 || numChunks > maxChunks) continue;

                                plausible = true;
                                break;
                            }

                            if (!plausible) continue;

                            candidatesTested++;
                            ulong candidate = chunkBase + (ulong)i;
                            if (ValidateGObjectsCandidate(candidate, mainExe, layout))
                            {
                                diagnostics = "OK";
                                return true;
                            }
                        }
                    }

                    if (advance <= 0) break;
                    offset += (ulong)advance;
                }
            }

            string fn0 = ReadFName(0);
            diagnostics = $"secs:{ranges.Count}, read:{bytesScanned / (1024 * 1024)}MB, cands:{candidatesTested}, fn0:'{fn0}'";
            return false;
        }

        private List<(ulong Start, ulong Size)> ReadWritablePeSections(ulong moduleBase)
        {
            var list = new List<(ulong, ulong)>();
            byte[]? dos = _process.ReadBytesExact(moduleBase, 0x40);
            if (dos is null || BinaryPrimitives.ReadUInt16LittleEndian(dos) != 0x5A4D) return list;

            int eLfanew = BinaryPrimitives.ReadInt32LittleEndian(dos.AsSpan(0x3C, 4));
            if (eLfanew < 0x40 || eLfanew > 0x1000) return list;

            ulong peAddr = moduleBase + (ulong)eLfanew;
            byte[]? peHdr = _process.ReadBytesExact(peAddr, 24);
            if (peHdr is null || BinaryPrimitives.ReadUInt32LittleEndian(peHdr) != 0x00004550) return list;

            ushort numSections = BinaryPrimitives.ReadUInt16LittleEndian(peHdr.AsSpan(6, 2));
            ushort optSize = BinaryPrimitives.ReadUInt16LittleEndian(peHdr.AsSpan(20, 2));
            if (numSections == 0 || numSections > 96 || optSize < 0x60 || optSize > 0x400) return list;

            byte[]? tableBytes = _process.ReadBytesExact(peAddr + 24UL + optSize, numSections * 40);
            if (tableBytes is null) return list;

            for (int i = 0; i < numSections; i++)
            {
                int off = i * 40;
                uint vSize = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(off + 8, 4));
                uint rva = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(off + 12, 4));
                uint flags = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(off + 36, 4));

                if ((flags & 0x80000000U) != 0 && vSize > 0 && vSize <= 0x20000000U && rva < 0x40000000U)
                    list.Add((moduleBase + rva, vSize));
            }

            return list;
        }

        private void ProbeStructAndPropertyOffsets(UnrealLayoutOffsets layout, CancellationToken ct)
        {
            ulong clsActor = 0;
            ulong clsObject = 0;
            ulong structVector = 0;

            int total = Math.Min(layout.FUObjectNumElements, 200_000);
            int chunkSize = layout.FUObjectChunkSize;
            int itemSize = layout.FUObjectItemSize;
            int chunks = (total + chunkSize - 1) / chunkSize;
            byte[] buf = new byte[chunkSize * itemSize];

            for (int c = 0; c < chunks && !ct.IsCancellationRequested && (clsActor == 0 || clsObject == 0 || structVector == 0); c++)
            {
                if (!_process.ReadPointer(layout.FUObjectObjectsPtr + (ulong)(c * 8), out ulong chunkPtr) ||
                    !_process.IsValidUserAddress(chunkPtr))
                    continue;

                int items = Math.Min(chunkSize, total - (c * chunkSize));
                if (!_process.ReadBytes(chunkPtr, buf, items * itemSize, out int read)) continue;

                int n = read / itemSize;
                for (int i = 0; i < n; i++)
                {
                    ulong obj = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(i * itemSize, 8));
                    if (!_process.IsValidUserAddress(obj)) continue;

                    string name = ReadObjectName(obj);
                    if (name == "Actor" && clsActor == 0 && ReadObjectClassName(obj) == "Class")
                        clsActor = obj;
                    else if (name == "Object" && clsObject == 0 && ReadObjectClassName(obj) == "Class")
                        clsObject = obj;
                    else if (name == "Vector" && structVector == 0 && ReadObjectClassName(obj) == "ScriptStruct")
                        structVector = obj;

                    if (clsActor != 0 && clsObject != 0 && structVector != 0) break;
                }
            }

            if (clsActor != 0 && clsObject != 0)
            {
                for (int off = 0x28; off <= 0x60; off += 8)
                {
                    if (_process.ReadPointer(clsActor + (ulong)off, out ulong ptr) && ptr == clsObject)
                    {
                        layout.UStructSuperStructOffset = off;
                        layout.UStructChildrenOffset = off + 0x08;
                        layout.UStructChildPropertiesOffset = off + 0x10;
                        layout.UStructPropertiesSizeOffset = off + 0x18;
                        break;
                    }
                }
            }

            if (clsActor != 0)
            {
                bool foundFProp = ProbeFFieldOffsetsOnStruct(clsActor, layout);
                layout.UsesFProperty = foundFProp;

                if (foundFProp)
                {
                    ProbePropertyInternalOffsets(clsActor, structVector, layout);
                }
            }
        }

        private bool ProbeFFieldOffsetsOnStruct(ulong clsActor, UnrealLayoutOffsets layout)
        {
            int[] childPropCandidates = { layout.UStructSuperStructOffset + 0x10, 0x50, 0x48, 0x58 };
            int[] nextCandidates = { 0x20, 0x18, 0x28 };
            int[] nameCandidates = { 0x28, 0x20, 0x30 };

            foreach (int cpOff in childPropCandidates.Distinct())
            {
                if (!_process.ReadPointer(clsActor + (ulong)cpOff, out ulong firstField) ||
                    !_process.IsValidUserAddress(firstField))
                    continue;

                byte[]? fBuf = _process.ReadBytesExact(firstField, 0x40);
                if (fBuf is null) continue;

                ulong fClassPtr = BinaryPrimitives.ReadUInt64LittleEndian(fBuf.AsSpan(0x08, 8));
                if (!_process.IsValidUserAddress(fClassPtr)) continue;

                string fClassName = ReadFNameAt(fClassPtr);
                if (!fClassName.EndsWith("Property", StringComparison.Ordinal)) continue;

                foreach (int nextOff in nextCandidates)
                {
                    ulong secondField = BinaryPrimitives.ReadUInt64LittleEndian(fBuf.AsSpan(nextOff, 8));
                    if (!_process.IsValidUserAddress(secondField)) continue;

                    if (!_process.ReadPointer(secondField + 0x08UL, out ulong secondCls) || !_process.IsValidUserAddress(secondCls))
                        continue;

                    string secondType = ReadFNameAt(secondCls);
                    if (!secondType.EndsWith("Property", StringComparison.Ordinal)) continue;

                    foreach (int nameOff in nameCandidates)
                    {
                        if (nameOff == nextOff) continue;
                        uint nIdx = BinaryPrimitives.ReadUInt32LittleEndian(fBuf.AsSpan(nameOff, 4));
                        string pName = ReadFName(nIdx);
                        if (pName.Length >= 2 && IsPlausibleAsciiIdentifier(pName))
                        {
                            layout.UStructChildPropertiesOffset = cpOff;
                            layout.FFieldClassOffset = 0x08;
                            layout.FFieldNextOffset = nextOff;
                            layout.FFieldNameOffset = nameOff;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void ProbePropertyInternalOffsets(ulong clsActor, ulong structVector, UnrealLayoutOffsets layout)
        {
            if (structVector != 0 &&
                _process.ReadPointer(structVector + (ulong)layout.UStructChildPropertiesOffset, out ulong pX) &&
                _process.IsValidUserAddress(pX) &&
                _process.ReadPointer(pX + (ulong)layout.FFieldNextOffset, out ulong pY) &&
                _process.IsValidUserAddress(pY) &&
                _process.ReadPointer(pY + (ulong)layout.FFieldNextOffset, out ulong pZ) &&
                _process.IsValidUserAddress(pZ))
            {
                byte[]? bx = _process.ReadBytesExact(pX, 0x70);
                byte[]? by = _process.ReadBytesExact(pY, 0x70);
                byte[]? bz = _process.ReadBytesExact(pZ, 0x70);

                if (bx is not null && by is not null && bz is not null)
                {
                    for (int off = 0x3C; off <= 0x60; off += 4)
                    {
                        int ox = BinaryPrimitives.ReadInt32LittleEndian(bx.AsSpan(off, 4));
                        int oy = BinaryPrimitives.ReadInt32LittleEndian(by.AsSpan(off, 4));
                        int oz = BinaryPrimitives.ReadInt32LittleEndian(bz.AsSpan(off, 4));

                        if (ox == 0 && ((oy == 4 && oz == 8) || (oy == 8 && oz == 16)))
                        {
                            layout.FPropertyOffsetInternalOffset = off;
                            layout.IsUE5 = oy == 8;

                            int expectedSz = oy;
                            for (int es = off - 0x18; es < off; es += 4)
                            {
                                if (es >= 0x30 && BinaryPrimitives.ReadInt32LittleEndian(bx.AsSpan(es, 4)) == expectedSz)
                                {
                                    layout.FPropertyElementSizeOffset = es;
                                    break;
                                }
                            }
                            break;
                        }
                    }
                }
            }

            if (!_process.ReadPointer(clsActor + (ulong)layout.UStructChildPropertiesOffset, out ulong cursor) ||
                !_process.IsValidUserAddress(cursor))
                return;

            bool gotBool = false, gotObj = false, gotStruct = false, gotArr = false;
            int safety = 0;

            while (_process.IsValidUserAddress(cursor) && safety++ < 256 && !(gotBool && gotObj && gotStruct && gotArr))
            {
                byte[]? b = _process.ReadBytesExact(cursor, 0x90);
                if (b is null) break;

                ulong fCls = BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(layout.FFieldClassOffset, 8));
                string tName = _process.IsValidUserAddress(fCls) ? ReadFNameAt(fCls) : string.Empty;

                if (!gotBool && tName == "BoolProperty")
                {
                    for (int off = 0x70; off <= 0x84; off++)
                    {
                        byte fSize = b[off];
                        byte bOff = b[off + 1];
                        byte bMask = b[off + 2];
                        byte fMask = b[off + 3];
                        if (fSize == 1 && bOff < 8 && bMask != 0 && BitOperations.IsPow2((uint)bMask) &&
                            (fMask == bMask || fMask == 0xFF))
                        {
                            layout.FBoolPropertyFieldSizeOffset = off;
                            layout.FBoolPropertyByteOffsetOffset = off + 1;
                            layout.FBoolPropertyByteMaskOffset = off + 2;
                            layout.FBoolPropertyFieldMaskOffset = off + 3;
                            gotBool = true;
                            break;
                        }
                    }
                }
                else if (!gotObj && tName == "ObjectProperty")
                {
                    for (int off = 0x70; off <= 0x80; off += 8)
                    {
                        ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8));
                        if (_process.IsValidUserAddress(ptr) && ReadObjectClassName(ptr) == "Class")
                        {
                            layout.FObjectPropertyClassOffset = off;
                            gotObj = true;
                            break;
                        }
                    }
                }
                else if (!gotStruct && tName == "StructProperty")
                {
                    for (int off = 0x70; off <= 0x80; off += 8)
                    {
                        ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8));
                        if (_process.IsValidUserAddress(ptr) && ReadObjectClassName(ptr) == "ScriptStruct")
                        {
                            layout.FStructPropertyStructOffset = off;
                            gotStruct = true;
                            break;
                        }
                    }
                }
                else if (!gotArr && tName == "ArrayProperty")
                {
                    for (int off = 0x70; off <= 0x80; off += 8)
                    {
                        ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(off, 8));
                        if (_process.IsValidUserAddress(ptr) &&
                            _process.ReadPointer(ptr + (ulong)layout.FFieldClassOffset, out ulong innerCls) &&
                            _process.IsValidUserAddress(innerCls) &&
                            ReadFNameAt(innerCls).EndsWith("Property", StringComparison.Ordinal))
                        {
                            layout.FArrayPropertyInnerOffset = off;
                            layout.FMapPropertyKeyPropOffset = off;
                            layout.FMapPropertyValuePropOffset = off + 8;
                            layout.FMapPropertyMapLayoutOffset = off + 16;
                            gotArr = true;
                            break;
                        }
                    }
                }

                cursor = BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(layout.FFieldNextOffset, 8));
            }
        }

        private void DiscoverLiveAnchors(ModuleEntry mainExe, UnrealLayoutOffsets layout, CancellationToken ct)
        {
            ulong liveEngine = 0;

            for (int p = 0; p < GEngineAobPatterns.Length && liveEngine == 0 && !ct.IsCancellationRequested; p++)
            {
                List<ulong> matches = _aobScanner.FindModulePatternMatches(mainExe.Name, GEngineAobPatterns[p], 6, ct);
                for (int m = 0; m < matches.Count; m++)
                {
                    if (TryResolveRipOperandInPattern(matches[m], GEngineAobPatterns[p], out ulong slot) &&
                        _process.ReadPointer(slot, out ulong inst) &&
                        _process.IsValidUserAddress(inst))
                    {
                        string cName = ReadObjectClassName(inst);
                        if (cName.Contains("Engine", StringComparison.OrdinalIgnoreCase))
                        {
                            liveEngine = inst;
                            break;
                        }
                    }
                }
            }

            if (liveEngine == 0)
            {
                List<UnrealObjectHit> engines = SearchObjects("GameEngine", 16, includeDefaults: false, ct);
                UnrealObjectHit? best = engines.FirstOrDefault(e =>
                    e.ClassName.Contains("GameEngine", StringComparison.OrdinalIgnoreCase) &&
                    !e.Name.StartsWith("Default__", StringComparison.Ordinal));
                if (best is not null)
                    liveEngine = best.Address;
            }

            layout.GEngineAddress = liveEngine;
            if (liveEngine >= 0x10000UL)
            {
                lock (_sync) _knownAnchors["UE:GEngine"] = liveEngine;
            }

            if (layout.GWorldAddress >= 0x10000UL)
            {
                lock (_sync) _knownAnchors["UE:GWorld"] = layout.GWorldAddress;
            }

            RefreshPlayerAnchorsLive();
        }

        private ulong ResolveLiveGEngine()
        {
            if (Layout.GEngineAddress >= 0x10000UL && _process.IsValidUserAddress(Layout.GEngineAddress))
            {
                string cName = ReadObjectClassName(Layout.GEngineAddress);
                if (cName.Contains("Engine", StringComparison.OrdinalIgnoreCase))
                    return Layout.GEngineAddress;
            }

            List<UnrealObjectHit> engines = SearchObjects("GameEngine", 8, includeDefaults: false);
            UnrealObjectHit? found = engines.FirstOrDefault(e => e.ClassName.Contains("GameEngine", StringComparison.OrdinalIgnoreCase));
            if (found is not null)
            {
                Layout.GEngineAddress = found.Address;
                lock (_sync) _knownAnchors["UE:GEngine"] = found.Address;
                return found.Address;
            }
            return 0;
        }

        private ulong ResolveLiveGWorld()
        {
            ulong engine = ResolveLiveGEngine();
            if (engine >= 0x10000UL)
            {
                if (TryReadObjectProperty(engine, "GameViewport", out ulong viewport) &&
                    TryReadObjectProperty(viewport, "World", out ulong vpWorld))
                {
                    Layout.GWorldAddress = vpWorld;
                    lock (_sync) _knownAnchors["UE:GWorld"] = vpWorld;
                    return vpWorld;
                }
            }

            return Layout.GWorldAddress;
        }

        public void RefreshPlayerAnchorsLive()
        {
            if (!IsReady || !_process.IsAttached) return;

            ulong gEngine = ResolveLiveGEngine();
            ulong gInstance = 0;

            if (gEngine >= 0x10000UL)
            {
                TryReadObjectProperty(gEngine, "GameInstance", out gInstance);
            }

            ulong gWorld = ResolveLiveGWorld();
            if (gInstance < 0x10000UL && gWorld >= 0x10000UL)
            {
                TryReadObjectProperty(gWorld, "OwningGameInstance", out gInstance);
            }

            ulong localPlayer = 0;
            ulong playerController = 0;
            ulong pawn = 0;

            if (gInstance >= 0x10000UL)
            {
                if (TryReadArrayFirstPointer(gInstance, "LocalPlayers", out localPlayer) && localPlayer >= 0x10000UL)
                {
                    if (TryReadObjectProperty(localPlayer, "PlayerController", out playerController) && playerController >= 0x10000UL)
                    {
                        if (!TryReadObjectProperty(playerController, "Character", out pawn) || pawn < 0x10000UL)
                        {
                            if (!TryReadObjectProperty(playerController, "AcknowledgedPawn", out pawn) || pawn < 0x10000UL)
                                TryReadObjectProperty(playerController, "Pawn", out pawn);
                        }
                    }
                }
            }

            lock (_sync)
            {
                if (gEngine >= 0x10000UL) _knownAnchors["UE:GEngine"] = gEngine;
                if (gWorld >= 0x10000UL) _knownAnchors["UE:GWorld"] = gWorld;
                if (gInstance >= 0x10000UL) _knownAnchors["UE:GameInstance"] = gInstance;
                if (localPlayer >= 0x10000UL) _knownAnchors["UE:LocalPlayer"] = localPlayer;
                if (playerController >= 0x10000UL) _knownAnchors["UE:PlayerController"] = playerController;
                if (pawn >= 0x10000UL) _knownAnchors["UE:Pawn"] = pawn;
            }
        }

        public bool TryReadObjectProperty(ulong objectInstance, string propertyName, out ulong targetObject)
        {
            targetObject = 0;
            ulong cls = ReadObjectClass(objectInstance);
            if (!_process.IsValidUserAddress(cls)) return false;

            UnrealStructInfo info = GetOrReadStructInfo(cls);
            UnrealPropertyMeta? prop = info.Properties.FirstOrDefault(p =>
                p.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase) &&
                p.Kind == UnrealPropertyKind.Object);

            if (prop is null) return false;
            return _process.ReadPointer(objectInstance + (ulong)prop.Offset, out targetObject) &&
                   _process.IsValidUserAddress(targetObject);
        }

        private bool TryReadArrayFirstPointer(ulong objectInstance, string propertyName, out ulong firstPtr)
        {
            firstPtr = 0;
            ulong cls = ReadObjectClass(objectInstance);
            if (!_process.IsValidUserAddress(cls)) return false;

            UnrealStructInfo info = GetOrReadStructInfo(cls);
            UnrealPropertyMeta? prop = info.Properties.FirstOrDefault(p =>
                p.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase) &&
                p.Kind == UnrealPropertyKind.Array);

            if (prop is null) return false;

            byte[]? hdr = _process.ReadBytesExact(objectInstance + (ulong)prop.Offset, 12);
            if (hdr is null) return false;

            ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0, 8));
            int num = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(8, 4));
            if (num <= 0 || !_process.IsValidUserAddress(dataPtr)) return false;

            return _process.ReadPointer(dataPtr, out firstPtr) && _process.IsValidUserAddress(firstPtr);
        }

        public string ReadFName(uint comparisonIndex)
        {
            if (Layout.GNamesAddress < 0x10000UL) return string.Empty;
            if (_fnameCache.TryGetValue(comparisonIndex, out string? cached))
                return cached;

            uint blockIdx = comparisonIndex >> 16;
            uint blockOffset = (comparisonIndex & 0xFFFFU) * (uint)Layout.FNameEntryStride;
            if (blockIdx >= 8192) return string.Empty;

            ulong blockPtrSlot = Layout.GNamesAddress + (ulong)Layout.FNamePoolBlocksOffset + (blockIdx * 8UL);
            if (!_process.ReadPointer(blockPtrSlot, out ulong blockBase) || !_process.IsValidUserAddress(blockBase))
                return string.Empty;

            ulong entryAddr = blockBase + blockOffset;
            byte[]? hdrBytes = _process.ReadBytesExact(entryAddr, Layout.FNameEntryHeaderSize);
            if (hdrBytes is null) return string.Empty;

            ushort hdr = BinaryPrimitives.ReadUInt16LittleEndian(hdrBytes);
            bool isWide = (hdr & 1) != 0;
            int len = (hdr >> Layout.FNameEntryLenShift) & 0x3FF;
            if (len <= 0 || len > 512) return string.Empty;

            int byteLen = isWide ? len * 2 : len;
            byte[]? strBytes = _process.ReadBytesExact(entryAddr + (ulong)Layout.FNameEntryHeaderSize, byteLen);
            if (strBytes is null) return string.Empty;

            string text = isWide
                ? Encoding.Unicode.GetString(strBytes)
                : Encoding.ASCII.GetString(strBytes);

            if (_fnameCache.Count < 100_000)
                _fnameCache[comparisonIndex] = text;

            return text;
        }

        private string ReadFNameAt(ulong address)
        {
            byte[]? b = _process.ReadBytesExact(address, 4);
            if (b is null) return string.Empty;
            return ReadFName(BinaryPrimitives.ReadUInt32LittleEndian(b));
        }

        public ulong ReadObjectClass(ulong uobjectAddr)
        {
            return _process.ReadPointer(uobjectAddr + (ulong)Layout.UObjectClassOffset, out ulong cls) ? cls : 0UL;
        }

        public ulong ReadObjectOuter(ulong uobjectAddr)
        {
            return _process.ReadPointer(uobjectAddr + (ulong)Layout.UObjectOuterOffset, out ulong outer) ? outer : 0UL;
        }

        public string ReadObjectName(ulong uobjectAddr)
        {
            return ReadFNameAt(uobjectAddr + (ulong)Layout.UObjectNameOffset);
        }

        public string ReadObjectClassName(ulong uobjectAddr)
        {
            ulong cls = ReadObjectClass(uobjectAddr);
            return _process.IsValidUserAddress(cls) ? ReadObjectName(cls) : string.Empty;
        }

        private string ReadFString(ulong fstringAddr)
        {
            byte[]? hdr = _process.ReadBytesExact(fstringAddr, 12);
            if (hdr is null) return "\"\"";

            ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0, 8));
            int numChars = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(8, 4));
            if (!_process.IsValidUserAddress(dataPtr) || numChars <= 0 || numChars > 1024)
                return "\"\"";

            int chars = Math.Min(numChars - 1, 128);
            if (chars <= 0) return "\"\"";

            byte[]? raw = _process.ReadBytesExact(dataPtr, chars * 2);
            if (raw is null) return "\"\"";

            string s = Encoding.Unicode.GetString(raw).TrimEnd('\0');
            return $"\"{s}\"";
        }

        private ulong ResolveWeakObjectPtr(ulong weakPtrAddr)
        {
            if (Layout.FUObjectObjectsPtr < 0x10000UL) return 0;
            byte[]? b = _process.ReadBytesExact(weakPtrAddr, 8);
            if (b is null) return 0;

            int objIdx = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(0, 4));
            int serial = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(4, 4));
            if (objIdx < 0 || objIdx >= Layout.FUObjectNumElements || serial <= 0) return 0;

            int chunkIdx = objIdx / Layout.FUObjectChunkSize;
            int withinChunk = objIdx % Layout.FUObjectChunkSize;
            if (!_process.ReadPointer(Layout.FUObjectObjectsPtr + (ulong)(chunkIdx * 8), out ulong chunkPtr) ||
                !_process.IsValidUserAddress(chunkPtr))
                return 0;

            ulong itemAddr = chunkPtr + (ulong)(withinChunk * Layout.FUObjectItemSize);
            return _process.ReadPointer(itemAddr, out ulong objAddr) && _process.IsValidUserAddress(objAddr)
                ? objAddr
                : 0UL;
        }

        private string FormatStructPreview(UnrealTreeNode node)
        {
            string tName = node.PropertyMeta?.TargetTypeName ?? string.Empty;
            if (tName is "Vector" or "Rotator")
            {
                if (Layout.IsUE5)
                {
                    byte[]? d = _process.ReadBytesExact(node.Address, 24);
                    if (d is not null)
                    {
                        double x = BinaryPrimitives.ReadDoubleLittleEndian(d.AsSpan(0, 8));
                        double y = BinaryPrimitives.ReadDoubleLittleEndian(d.AsSpan(8, 8));
                        double z = BinaryPrimitives.ReadDoubleLittleEndian(d.AsSpan(16, 8));
                        return $"({x:0.##}, {y:0.##}, {z:0.##})";
                    }
                }
                else
                {
                    byte[]? f = _process.ReadBytesExact(node.Address, 12);
                    if (f is not null)
                    {
                        float x = BinaryPrimitives.ReadSingleLittleEndian(f.AsSpan(0, 4));
                        float y = BinaryPrimitives.ReadSingleLittleEndian(f.AsSpan(4, 4));
                        float z = BinaryPrimitives.ReadSingleLittleEndian(f.AsSpan(8, 4));
                        return $"({x:0.##}, {y:0.##}, {z:0.##})";
                    }
                }
            }
            else if (tName == "GameplayAttributeData")
            {
                byte[]? f = _process.ReadBytesExact(node.Address + 0x08UL, 8);
                if (f is not null)
                {
                    float baseVal = BinaryPrimitives.ReadSingleLittleEndian(f.AsSpan(0, 4));
                    float curVal = BinaryPrimitives.ReadSingleLittleEndian(f.AsSpan(4, 4));
                    return $"Base={baseVal:0.##}, Current={curVal:0.##}";
                }
            }
            else if (tName.Contains("GameplayTag", StringComparison.OrdinalIgnoreCase))
            {
                string tag = ReadFNameAt(node.Address);
                if (!string.IsNullOrEmpty(tag)) return $"\"{tag}\"";
            }

            return $"{{Struct @ 0x{node.Address:X}}}";
        }

        private ModuleEntry? GetMainExecutableModule()
        {
            return _process.GetModule(_process.ProcessName + ".exe")
                ?? _process.Modules.FirstOrDefault(m => m.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                ?? _process.Modules.FirstOrDefault();
        }

        private bool TryScanModuleDataForPointer(ModuleEntry mod, ulong targetPtr, out ulong slotAddress)
        {
            slotAddress = 0;
            List<MemoryRegion> regions = _process.QueryRegions(writableOnly: true, includeImages: true, includeMapped: false)
                .Where(r => r.BaseAddress >= mod.BaseAddress && r.BaseAddress < mod.EndAddress)
                .ToList();

            foreach (MemoryRegion reg in regions)
            {
                if (reg.RegionSize > 64UL * 1024UL * 1024UL) continue;
                byte[]? buf = _process.ReadBytesExact(reg.BaseAddress, (int)reg.RegionSize);
                if (buf is null) continue;

                for (int i = 0; i + 8 <= buf.Length; i += 8)
                {
                    if (BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(i, 8)) == targetPtr)
                    {
                        slotAddress = reg.BaseAddress + (ulong)i;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryResolveRipOperandInPattern(ulong matchAddr, string pattern, out ulong resolved)
        {
            resolved = 0;
            string[] tokens = pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int dispIndex = -1;

            for (int i = 0; i + 3 < tokens.Length; i++)
            {
                if (tokens[i] == "??" && tokens[i + 1] == "??" && tokens[i + 2] == "??" && tokens[i + 3] == "??")
                {
                    dispIndex = i;
                    break;
                }
            }

            if (dispIndex < 0) return false;
            byte[]? dispBytes = _process.ReadBytesExact(matchAddr + (ulong)dispIndex, 4);
            if (dispBytes is null) return false;

            int disp = BinaryPrimitives.ReadInt32LittleEndian(dispBytes);
            ulong nextRip = matchAddr + (ulong)(dispIndex + 4);
            long target = unchecked((long)nextRip + disp);
            if (target < 0x10000L) return false;

            resolved = (ulong)target;
            return _process.IsValidUserAddress(resolved);
        }

        private static List<UnrealChainHop> CloneHopsWithTrailingDeref(List<UnrealChainHop> source)
        {
            var copy = new List<UnrealChainHop>(source.Count + 1);
            copy.AddRange(source);

            if (copy.Count > 0 && !copy[^1].Dereference)
            {
                UnrealChainHop last = copy[^1];
                copy[^1] = new UnrealChainHop(last.Offset, dereference: true);
            }
            else
            {
                copy.Add(new UnrealChainHop(0, dereference: true));
            }
            return copy;
        }

        private static UnrealPropertyKind ClassifyPropertyTypeName(string typeName) => typeName switch
        {
            "BoolProperty" => UnrealPropertyKind.Bool,
            "ByteProperty" => UnrealPropertyKind.Byte,
            "Int8Property" => UnrealPropertyKind.Int8,
            "Int16Property" => UnrealPropertyKind.Int16,
            "UInt16Property" => UnrealPropertyKind.UInt16,
            "IntProperty" => UnrealPropertyKind.Int32,
            "UInt32Property" => UnrealPropertyKind.UInt32,
            "Int64Property" => UnrealPropertyKind.Int64,
            "UInt64Property" => UnrealPropertyKind.UInt64,
            "FloatProperty" => UnrealPropertyKind.Float,
            "DoubleProperty" => UnrealPropertyKind.Double,
            "ObjectProperty" or "ObjectPtrProperty" or "LazyObjectProperty" => UnrealPropertyKind.Object,
            "WeakObjectProperty" => UnrealPropertyKind.WeakObject,
            "SoftObjectProperty" => UnrealPropertyKind.SoftObject,
            "ClassProperty" or "SoftClassProperty" => UnrealPropertyKind.Class,
            "StructProperty" => UnrealPropertyKind.Struct,
            "ArrayProperty" => UnrealPropertyKind.Array,
            "MapProperty" => UnrealPropertyKind.Map,
            "NameProperty" => UnrealPropertyKind.Name,
            "StrProperty" => UnrealPropertyKind.String,
            "EnumProperty" => UnrealPropertyKind.Enum,
            _ => UnrealPropertyKind.Unknown
        };

        private static bool IsKindEditable(UnrealPropertyKind kind) => kind is
            UnrealPropertyKind.Bool or UnrealPropertyKind.Byte or UnrealPropertyKind.Int8 or
            UnrealPropertyKind.Int16 or UnrealPropertyKind.UInt16 or UnrealPropertyKind.Int32 or
            UnrealPropertyKind.UInt32 or UnrealPropertyKind.Int64 or UnrealPropertyKind.UInt64 or
            UnrealPropertyKind.Float or UnrealPropertyKind.Double or UnrealPropertyKind.Enum;

        private static bool MatchesAnyKeyword(string text, string[] keywords)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (text.Contains(keywords[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsPlausibleAsciiIdentifier(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < 0x20 || c > 0x7E) return false;
            }
            return true;
        }

        private static bool IsPlausibleUnrealName(string s)
        {
            if (s.Length < 2 || s.Length > 128) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
                          c == '_' || c == '/' || c == '.' || c == '-' || c == ':';
                if (!ok) return false;
            }
            return true;
        }

        private static string NormalizeAnchorKey(string raw)
        {
            string clean = raw.Trim().Trim('[', ']');
            return clean.ToUpperInvariant() switch
            {
                "GENGINE" or "UE:GENGINE" => "UE:GEngine",
                "GWORLD" or "UE:GWORLD" => "UE:GWorld",
                "GAMEINSTANCE" or "UE:GAMEINSTANCE" => "UE:GameInstance",
                "LOCALPLAYER" or "UE:LOCALPLAYER" => "UE:LocalPlayer",
                "PLAYERCONTROLLER" or "UE:PLAYERCONTROLLER" => "UE:PlayerController",
                "PAWN" or "CHARACTER" or "UE:PAWN" => "UE:Pawn",
                _ => clean
            };
        }
    }
}