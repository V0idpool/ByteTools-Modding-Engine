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
            "48 8B 05 ?? ?? ?? ?? 48 8D 14 C8",
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 4C 8D 04 D1"
        };

        private static readonly string[] GEngineAobPatterns =
        {
            "48 8B 05 ?? ?? ?? ?? 48 8B 88 ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 01",
            "48 89 05 ?? ?? ?? ?? 48 85 C9 74 05 E8 ?? ?? ?? ?? 48 8B 0D",
            "48 8B 0D ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 01 FF 90 ?? ?? 00 00 48 8B"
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
            if (!DiscoverGObjects(mainExe, hintGObjects, layout, ct))
            {
                layout.StatusMessage = $"Found GNames (0x{layout.GNamesAddress:X}), but GObjects was not located.";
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

            return meta;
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

        private bool DiscoverGObjects(ModuleEntry mainExe, ulong hintGObjects, UnrealLayoutOffsets layout, CancellationToken ct)
        {
            Layout = layout;

            if (hintGObjects >= 0x10000UL)
            {
                if (ValidateGObjectsCandidate(hintGObjects, layout)) return true;
                if (ValidateGObjectsCandidate(hintGObjects + 0x10UL, layout)) return true;
            }

            for (int p = 0; p < GObjectsAobPatterns.Length && !ct.IsCancellationRequested; p++)
            {
                List<ulong> matches = _aobScanner.FindModulePatternMatches(mainExe.Name, GObjectsAobPatterns[p], 8, ct);
                for (int m = 0; m < matches.Count; m++)
                {
                    if (TryResolveRipOperandInPattern(matches[m], GObjectsAobPatterns[p], out ulong target))
                    {
                        if (ValidateGObjectsCandidate(target, layout)) return true;
                        if (ValidateGObjectsCandidate(target + 0x10UL, layout)) return true;
                        if (target >= 0x10UL && ValidateGObjectsCandidate(target - 0x10UL, layout)) return true;
                    }
                }
            }

            return ScanModuleDataForGObjects(mainExe, layout, ct);
        }

        private bool ValidateGObjectsCandidate(ulong objObjectsAddr, UnrealLayoutOffsets layout)
        {
            byte[]? hdr = _process.ReadBytesExact(objObjectsAddr, 0x28);
            if (hdr is null) return false;

            ulong objectsPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x00, 8));
            int maxElements = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x10, 4));
            int numElements = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x14, 4));
            int maxChunks = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x18, 4));
            int numChunks = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x1C, 4));

            if (!_process.IsValidUserAddress(objectsPtr)) return false;
            if (numElements < 1000 || numElements > 4_000_000 || maxElements < numElements || maxElements > 16_000_000)
                return false;
            if (numChunks < 1 || numChunks > 512 || maxChunks < numChunks || maxChunks > 1024)
                return false;

            int expectedChunks = (numElements + 65535) / 65536;
            if (Math.Abs(numChunks - expectedChunks) > 2) return false;

            if (!_process.ReadPointer(objectsPtr, out ulong chunk0) || !_process.IsValidUserAddress(chunk0))
                return false;

            byte[]? sample = _process.ReadBytesExact(chunk0, 24 * 24);
            if (sample is null) return false;

            int[] strides = { 24, 16 };
            foreach (int stride in strides)
            {
                int validNamed = 0;
                for (int i = 0; i < 16 && (i * stride) + 8 <= sample.Length; i++)
                {
                    ulong uobj = BinaryPrimitives.ReadUInt64LittleEndian(sample.AsSpan(i * stride, 8));
                    if (!_process.IsValidUserAddress(uobj)) continue;

                    string name = ReadFNameAt(uobj + 0x18UL);
                    if (name.Length >= 3 && IsPlausibleUnrealName(name))
                        validNamed++;
                }

                if (validNamed >= 6)
                {
                    layout.GObjectsAddress = objObjectsAddr;
                    layout.FUObjectObjectsPtr = objectsPtr;
                    layout.FUObjectNumElements = numElements;
                    layout.FUObjectItemSize = stride;
                    layout.FUObjectChunkSize = 65536;
                    return true;
                }
            }

            return false;
        }

        private bool ScanModuleDataForGObjects(ModuleEntry mainExe, UnrealLayoutOffsets layout, CancellationToken ct)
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

                for (int i = 0; i + 0x24 <= buf.Length; i += 8)
                {
                    int maxElems = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(i + 0x10, 4));
                    int numElems = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(i + 0x14, 4));
                    int maxChunks = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(i + 0x18, 4));
                    int numChunks = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(i + 0x1C, 4));

                    if (numElems < 2000 || numElems > 4_000_000 || maxElems < numElems || maxElems > 16_000_000) continue;
                    if (numChunks < 1 || numChunks > 512 || maxChunks < numChunks || maxChunks > 1024) continue;
                    if (numChunks != (numElems + 65535) / 65536) continue;

                    ulong candidate = reg.BaseAddress + (ulong)i;
                    if (ValidateGObjectsCandidate(candidate, layout))
                        return true;
                }
            }

            return false;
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

                    ulong secondCls = 0;
                    if (!_process.ReadPointer(secondField + 0x08UL, out secondCls) || !_process.IsValidUserAddress(secondCls))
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