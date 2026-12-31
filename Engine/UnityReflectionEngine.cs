#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class UnityReflectionEngine
    {
        private readonly struct RipPattern
        {
            public readonly string Pattern;
            public readonly int DispOffset;
            public readonly int InstrLen;

            public RipPattern(string pattern, int dispOffset, int instrLen)
            {
                Pattern = pattern;
                DispOffset = dispOffset;
                InstrLen = instrLen;
            }
        }

        private static readonly RipPattern[] GomPatterns =
        {
            new("48 8B 05 ?? ?? ?? ?? 48 85 C0 74 ?? 48 8B 40 28", 3, 7),
            new("48 8B 0D ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 49 28", 3, 7),
            new("48 8B 15 ?? ?? ?? ?? 48 85 D2 74 ?? 48 8B 42 28", 3, 7),
            new("48 8B 05 ?? ?? ?? ?? 48 8B 40 28 48 85 C0", 3, 7),
            new("48 8B 0D ?? ?? ?? ?? 48 8B 41 28 48 85 C0", 3, 7),
            new("48 8B 1D ?? ?? ?? ?? 48 85 DB 74 ?? 48 8B 43 28", 3, 7),
            new("48 8B 05 ?? ?? ?? ?? 48 83 C0 20", 3, 7),
            new("4C 8B 05 ?? ?? ?? ?? 4D 85 C0 74 ?? 49 8B", 3, 7),
            new("48 8D 05 ?? ?? ?? ?? 48 8B 50 28", 3, 7),
            new("48 8D 0D ?? ?? ?? ?? 48 8B 41 28", 3, 7)
        };

        private static readonly string[] HighPriorityKeywords =
        {
            "player", "character", "hero", "avatar", "local", "health", "vitals", "hp",
            "stamina", "mana", "energy", "shield", "stats", "stat", "attribute",
            "inventory", "currency", "gold", "money", "wallet", "resource", "xp", "level",
            "game", "manager", "controller", "combat", "weapon", "ammo", "skill", "ability",
            "damage", "save", "progression", "upgrade"
        };

        private static readonly string[] CheatFieldKeywords =
        {
            "health", "maxhealth", "curhp", "hp", "godmode", "god", "invinc", "immortal",
            "stamina", "mana", "energy", "shield", "armor", "ammo", "clip", "magazine",
            "money", "gold", "coin", "cash", "currency", "soul", "scrap", "xp", "exp",
            "level", "skillpoint", "damage", "attack", "cooldown", "movespeed", "speed",
            "jump", "dash", "charge", "infinite", "unlimited", "noclip", "cheat", "debug",
            "unlock", "free", "crit", "multiplier", "mult"
        };

        private static readonly string[] SingletonFieldKeywords =
        {
            "instance", "_instance", "s_instance", "m_instance", "current", "_current",
            "singleton", "main", "local", "active", "shared", "default"
        };

        private static readonly string[] IgnoredThirdPartyPrefixes =
        {
            "Sirenix", "Newtonsoft", "DOTween", "DG.Tweening", "FMOD", "TMPro",
            "Cinemachine", "Rewired", "UniTask", "Cysharp", "Spine", "ProBuilder",
            "BehaviorDesigner", "InControl", "Steamworks", "Facepunch", "LitJson",
            "Mono.", "Microsoft.", "I18N", "Accessibility", "mscorlib", "Febucci",
            "Odin", "Amplify", "PostProcessing", "URP", "HDRP", "Burst", "Jobs",
            "Addressables", "ResourceManagement", "InputSystem", "Analytics"
        };

        private readonly MemoryProcess _process;
        private readonly AobScanner _aob;
        private readonly object _sync = new();

        private List<UnitySingletonHit> _singletons = new();
        private Dictionary<string, UnitySingletonHit> _singletonsByKey = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<ulong, string> _singletonKeyByInstance = new();
        private List<UnityLiveInstanceHit> _liveInstances = new();
        private Dictionary<string, (ulong ManagedAddr, ulong ClassAddr)> _cachedGoAnchors = new(StringComparer.OrdinalIgnoreCase);

        public UnityMetadataReader Metadata { get; }
        public UnityLayoutInfo Layout => Metadata.Layout;
        public bool IsReady => Metadata.IsReady;

        public UnityReflectionEngine(MemoryProcess process, AobScanner aobScanner)
        {
            _process = process;
            _aob = aobScanner;
            Metadata = new UnityMetadataReader(process);
        }

        public void Reset()
        {
            Metadata.Reset();
            lock (_sync)
            {
                _singletons.Clear();
                _singletonsByKey.Clear();
                _singletonKeyByInstance.Clear();
                _liveInstances.Clear();
                _cachedGoAnchors.Clear();
            }
        }

        public async Task<bool> InitializeAsync(
            Action<string, int>? reportStatus = null,
            CancellationToken ct = default)
        {
            Reset();

            bool metaOk = await Metadata.InitializeAsync(reportStatus, ct);
            if (!metaOk || ct.IsCancellationRequested)
                return false;

            await Task.Run(() =>
            {
                ThreadPriority prev = Thread.CurrentThread.Priority;
                try
                {
                    Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;

                    reportStatus?.Invoke("SCANNING UNITY SINGLETONS...", 86);
                    DiscoverSingletons(maxSingletons: 2000, includeStaticOnly: false, ct);

                    reportStatus?.Invoke("SCANNING LIVE UNITY GC HEAP OBJECTS...", 91);
                    ScanLiveInstances(query: string.Empty, maxInstances: 2500, includeDestroyed: false, ct);

                    ProbeGameObjectManager(ct);
                }
                finally
                {
                    Thread.CurrentThread.Priority = prev;
                }
            }, ct);

            int singCount;
            int liveCount;
            lock (_sync)
            {
                singCount = _singletons.Count;
                liveCount = _liveInstances.Count;
            }

            Layout.LiveInstanceCount = liveCount;
            string gomTag = Layout.GameObjectManagerAddress >= 0x10000UL ? "  |  GOM" : string.Empty;
            string backendLabel = Layout.Backend == UnityBackendKind.Il2Cpp
                ? $"IL2CPP v{Layout.MetadataVersion}"
                : "MONO";

            Layout.StatusMessage =
                $"UNITY {backendLabel} READY  |  {Layout.ClassCount:N0} CLASSES  |  {liveCount:N0} LIVE  |  {singCount} SINGLETONS{gomTag}";

            reportStatus?.Invoke(Layout.StatusMessage, 100);
            return true;
        }

        public UnityOwnerHit? FindOwningObject(ulong targetAddress)
        {
            if (!IsReady || !_process.HasHandle || !_process.IsValidUserAddress(targetAddress))
                return null;

            Dictionary<ulong, string> singMap;
            List<UnityLiveInstanceHit> cachedLive;
            lock (_sync)
            {
                singMap = new Dictionary<ulong, string>(_singletonKeyByInstance);
                cachedLive = _liveInstances.ToList();
            }

            UnityOwnerHit? bestCached = null;
            int bestCachedDist = int.MaxValue;

            for (int i = 0; i < cachedLive.Count; i++)
            {
                UnityLiveInstanceHit h = cachedLive[i];
                if (h.IsDestroyed || targetAddress < h.InstanceAddress + 0x10UL) continue;

                ulong delta = targetAddress - h.InstanceAddress;
                if (delta > 0x4000UL || (int)delta >= bestCachedDist) continue;

                UnityClassInfo? cls = Metadata.GetClassByAddress(h.ClassAddress);
                if (cls is null) continue;
                Metadata.EnsureClassRuntimeMeta(cls);

                int maxSpan = cls.InstanceSize >= 0x18 ? cls.InstanceSize : 0x1000;
                if ((int)delta >= maxSpan) continue;

                if (Metadata.ReadObjectClassAddress(h.InstanceAddress) != cls.ClassAddress)
                    continue;

                if (TryMatchFieldAtOffset(cls, (int)delta, out string fName, out string fPath, out UnityFieldMeta? fMeta))
                {
                    bestCachedDist = (int)delta;
                    bestCached = new UnityOwnerHit
                    {
                        InstanceAddress = h.InstanceAddress,
                        ClassAddress = cls.ClassAddress,
                        ClassFullName = cls.FullName,
                        GameObjectName = h.GameObjectName,
                        OffsetInInstance = (int)delta,
                        FieldName = fName,
                        FieldPath = fPath,
                        FieldMeta = fMeta,
                        AnchorKey = h.AnchorKey,
                        IsDestroyed = false
                    };
                }
            }

            if (bestCached is not null)
                return bestCached;

            const ulong maxLookback = 0x4000UL;
            ulong alignedTarget = targetAddress & ~7UL;
            ulong scanStart = alignedTarget > maxLookback + 0x10000UL
                ? alignedTarget - maxLookback
                : 0x10000UL;

            int windowLen = (int)(alignedTarget - scanStart) + 8;
            if (windowLen < 24) return null;

            byte[] buf = new byte[windowLen];
            if (!_process.ReadBytes(scanStart, buf, windowLen, out int read) || read < 16)
            {
                ulong tightStart = alignedTarget > 0x1000UL + 0x10000UL ? alignedTarget - 0x1000UL : 0x10000UL;
                int tightLen = (int)(alignedTarget - tightStart) + 8;
                buf = new byte[tightLen];
                if (!_process.ReadBytes(tightStart, buf, tightLen, out read) || read < 16)
                    return null;
                scanStart = tightStart;
            }

            ulong typeTableStart = Layout.TypeInfoTableAddress;
            ulong typeTableEnd = typeTableStart >= 0x10000UL
                ? typeTableStart + ((ulong)Math.Max(1, Layout.ClassCount) * 8UL) + 0x10000UL
                : 0UL;

            UnityOwnerHit? fallbackOwner = null;
            int maxOff = Math.Min(read - 16, (int)(alignedTarget - scanStart));

            for (int off = maxOff; off >= 0; off -= 8)
            {
                ulong header = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(off, 8));
                ulong monitor = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(off + 8, 8));
                if (monitor != 0 || header < 0x10000UL || (header & 7UL) != 0)
                    continue;

                UnityClassInfo? cls = Metadata.ResolveHeaderToClass(header);
                if (cls is null || cls.IsValueType || cls.IsEnum)
                    continue;

                if (cls.FullName is "System.Object" or "System.String")
                    continue;

                ulong candAddr = scanStart + (ulong)off;
                if (typeTableEnd > 0 && candAddr >= typeTableStart && candAddr < typeTableEnd)
                    continue;
                if (candAddr >= cls.ClassAddress && candAddr < cls.ClassAddress + 0x200UL)
                    continue;
                if (off >= 8 && BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(off - 8, 8)) == header)
                    continue;

                int dist = (int)(targetAddress - candAddr);
                if (dist < 0x10) continue;

                Metadata.EnsureClassRuntimeMeta(cls);
                if (cls.InstanceSize >= 0x18 && dist >= cls.InstanceSize + 0x10)
                    continue;

                bool isUnityObj = Metadata.IsUnityObjectClass(cls);
                bool isDestroyed = false;
                string goName = string.Empty;

                if (isUnityObj)
                {
                    ulong nativePtr = Metadata.ReadUnityNativeObjectPtr(candAddr);
                    isDestroyed = nativePtr < 0x10000UL;
                    if (!isDestroyed)
                        Metadata.TryReadManagedUnityObjectName(candAddr, cls.IsMonoBehaviour, out goName);
                }

                bool matchedField = TryMatchFieldAtOffset(cls, dist, out string fName, out string fPath, out UnityFieldMeta? fMeta);

                string anchorKey;
                if (singMap.TryGetValue(candAddr, out string? sKey))
                    anchorKey = sKey;
                else if (!string.IsNullOrWhiteSpace(goName))
                    anchorKey = $"UNITY:GO:{goName}.{cls.Name}";
                else
                    anchorKey = $"UNITY:Heap:{cls.FullName}";

                var hit = new UnityOwnerHit
                {
                    InstanceAddress = candAddr,
                    ClassAddress = cls.ClassAddress,
                    ClassFullName = cls.FullName,
                    GameObjectName = goName,
                    OffsetInInstance = dist,
                    FieldName = fName,
                    FieldPath = fPath,
                    FieldMeta = fMeta,
                    AnchorKey = anchorKey,
                    IsDestroyed = isDestroyed
                };

                if (matchedField && !isDestroyed)
                    return hit;

                if (fallbackOwner is null && (matchedField || cls.InstanceSize > dist))
                    fallbackOwner = hit;
            }

            return fallbackOwner;
        }

        private bool TryMatchFieldAtOffset(
            UnityClassInfo cls,
            int offsetInInstance,
            out string fieldName,
            out string fieldPath,
            out UnityFieldMeta? matchedMeta,
            int depth = 0)
        {
            fieldName = string.Empty;
            fieldPath = string.Empty;
            matchedMeta = null;

            if (depth > 3) return false;

            List<UnityFieldMeta> fields = Metadata.GetFields(cls, includeInherited: true)
                .Where(f => !f.IsStatic && !f.IsConst && !f.HasFieldRva && f.Offset >= 0)
                .OrderBy(f => f.Offset)
                .ToList();

            if (fields.Count == 0) return false;

            int headerAdjust = depth > 0 && fields.Min(f => f.Offset) >= 0x10 ? 0x10 : 0;

            for (int i = 0; i < fields.Count; i++)
            {
                UnityFieldMeta f = fields[i];
                int fOff = f.Offset - headerAdjust;
                if (fOff < 0) continue;

                int nextOff = i + 1 < fields.Count
                    ? Math.Max(fOff + 1, fields[i + 1].Offset - headerAdjust)
                    : fOff + EstimateFieldByteSize(f);

                if (offsetInInstance == fOff)
                {
                    if (f.Kind == UnityFieldKind.Struct)
                    {
                        UnityClassInfo? subCls = Metadata.GetClassByAddress(f.TargetClassAddress)
                                                 ?? Metadata.GetClassByTypeDefIndex(f.TargetTypeDefIndex);
                        if (subCls is not null &&
                            TryMatchFieldAtOffset(subCls, 0, out string subName, out string subPath, out UnityFieldMeta? subMeta, depth + 1))
                        {
                            fieldName = subName;
                            fieldPath = $"{f.DisplayName}.{subPath}";
                            matchedMeta = subMeta;
                            return true;
                        }
                    }

                    fieldName = f.DisplayName;
                    fieldPath = f.DisplayName;
                    matchedMeta = f;
                    return true;
                }

                if (f.Kind == UnityFieldKind.Struct && offsetInInstance > fOff && offsetInInstance < nextOff)
                {
                    UnityClassInfo? subCls = Metadata.GetClassByAddress(f.TargetClassAddress)
                                             ?? Metadata.GetClassByTypeDefIndex(f.TargetTypeDefIndex);
                    if (subCls is not null &&
                        TryMatchFieldAtOffset(subCls, offsetInInstance - fOff, out string subName, out string subPath, out UnityFieldMeta? subMeta, depth + 1))
                    {
                        fieldName = subName;
                        fieldPath = $"{f.DisplayName}.{subPath}";
                        matchedMeta = subMeta;
                        return true;
                    }

                    fieldName = f.DisplayName;
                    fieldPath = $"{f.DisplayName}+0x{offsetInInstance - fOff:X}";
                    matchedMeta = f;
                    return true;
                }
            }

            return false;
        }

        public List<UnityLiveFieldHit> SearchLiveFields(
            string query = "",
            int maxResults = 300,
            CancellationToken ct = default)
        {
            var results = new List<UnityLiveFieldHit>(Math.Min(maxResults, 256));
            if (!IsReady || !_process.HasHandle || ct.IsCancellationRequested)
                return results;

            string q = (query ?? string.Empty).Trim();
            bool hasQuery = !string.IsNullOrEmpty(q);

            List<UnityLiveInstanceHit> liveSnap;
            List<UnitySingletonHit> singSnap;
            lock (_sync)
            {
                liveSnap = _liveInstances.ToList();
                singSnap = _singletons.ToList();
            }

            if (liveSnap.Count == 0)
                liveSnap = ScanLiveInstances(string.Empty, maxInstances: 2500, includeDestroyed: false, ct);

            var targets = new List<(ulong InstAddr, ulong ClsAddr, string GoName, string AnchorKey, int BasePrio)>(liveSnap.Count + singSnap.Count);
            var seenInst = new HashSet<ulong>();

            for (int i = 0; i < singSnap.Count; i++)
            {
                UnitySingletonHit s = singSnap[i];
                if (s.IsStaticClass || s.InstanceAddress < 0x10000UL || !seenInst.Add(s.InstanceAddress))
                    continue;
                targets.Add((s.InstanceAddress, s.ClassAddress, string.Empty, s.AnchorKey, 20 + ScoreClassPriority(s.ClassFullName)));
            }

            for (int i = 0; i < liveSnap.Count; i++)
            {
                UnityLiveInstanceHit h = liveSnap[i];
                if (h.IsDestroyed || h.InstanceAddress < 0x10000UL || !seenInst.Add(h.InstanceAddress))
                    continue;
                targets.Add((h.InstanceAddress, h.ClassAddress, h.GameObjectName, h.AnchorKey, h.Priority));
            }

            var matchingFieldsByClass = new Dictionary<ulong, List<UnityFieldMeta>>(256);

            for (int t = 0; t < targets.Count && results.Count < maxResults && !ct.IsCancellationRequested; t++)
            {
                var (instAddr, clsAddr, goName, anchorKey, basePrio) = targets[t];

                if (!matchingFieldsByClass.TryGetValue(clsAddr, out List<UnityFieldMeta>? matchedFields))
                {
                    UnityClassInfo? cls = Metadata.GetClassByAddress(clsAddr);
                    if (cls is null)
                    {
                        matchingFieldsByClass[clsAddr] = new List<UnityFieldMeta>();
                        continue;
                    }

                    List<UnityFieldMeta> allFields = Metadata.GetFields(cls, includeInherited: true);
                    matchedFields = new List<UnityFieldMeta>();

                    for (int f = 0; f < allFields.Count; f++)
                    {
                        UnityFieldMeta fm = allFields[f];
                        if (fm.IsStatic || fm.IsConst || fm.HasFieldRva || fm.Offset < 0) continue;
                        if (fm.Name.Equals("m_CachedPtr", StringComparison.Ordinal)) continue;
                        if (fm.Name.StartsWith('<') && !fm.Name.EndsWith(">k__BackingField", StringComparison.Ordinal))
                            continue;
                        if (!IsScalarEditableKind(fm.Kind) && fm.Kind != UnityFieldKind.String)
                            continue;

                        string dispName = fm.DisplayName;
                        if (hasQuery)
                        {
                            bool hit = fm.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                       dispName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                       cls.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                       goName.Contains(q, StringComparison.OrdinalIgnoreCase);
                            if (!hit) continue;
                        }
                        else
                        {
                            if (!IsCheatRelevantFieldName(fm.Name) && !IsCheatRelevantFieldName(dispName))
                                continue;
                        }

                        matchedFields.Add(fm);
                    }

                    matchingFieldsByClass[clsAddr] = matchedFields;
                }

                if (matchedFields.Count == 0) continue;

                UnityClassInfo? ownerCls = Metadata.GetClassByAddress(clsAddr);
                if (ownerCls is null) continue;

                for (int f = 0; f < matchedFields.Count && results.Count < maxResults; f++)
                {
                    UnityFieldMeta fm = matchedFields[f];
                    ulong fieldAddr = instAddr + (ulong)fm.Offset;
                    if (!TryReadScalarFieldPreview(fieldAddr, fm, out string valText, out bool isNonZero))
                        continue;

                    int score = basePrio +
                                (isNonZero ? 6 : 0) +
                                (fm.Kind is UnityFieldKind.Float or UnityFieldKind.Int32 or UnityFieldKind.Bool ? 4 : 0) +
                                (IsCheatRelevantFieldName(fm.Name) ? 8 : 0);

                    results.Add(new UnityLiveFieldHit
                    {
                        InstanceAddress = instAddr,
                        ClassAddress = clsAddr,
                        FieldAddress = fieldAddr,
                        ClassFullName = ownerCls.FullName,
                        GameObjectName = goName,
                        FieldName = fm.Name,
                        FieldDisplayName = fm.DisplayName,
                        FieldType = fm.DisplayType,
                        FieldKind = fm.Kind,
                        FieldOffset = fm.Offset,
                        ValueText = valText,
                        AnchorKey = anchorKey,
                        FieldMeta = fm,
                        Score = score
                    });
                }
            }

            return results
                .OrderByDescending(r => r.Score)
                .ThenBy(r => r.ClassFullName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.FieldDisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public List<UnityLiveInstanceHit> ScanLiveInstances(
            string query = "",
            int maxInstances = 2500,
            bool includeDestroyed = false,
            CancellationToken ct = default)
        {
            var found = new List<UnityLiveInstanceHit>(Math.Min(maxInstances, 1024));
            if (!IsReady || !_process.HasHandle || ct.IsCancellationRequested)
                return found;

            string q = (query ?? string.Empty).Trim();
            bool hasQuery = !string.IsNullOrEmpty(q);
            int maxPerClass = hasQuery ? 250 : 24;

            IReadOnlyList<UnityClassInfo> allClasses = Metadata.GetAllClasses();
            var candidates = allClasses
                .Where(c => IsEligibleGameplayClass(c, hasQuery, q))
                .ToList();

            if (candidates.Count == 0 && hasQuery)
            {
                candidates = allClasses
                    .Where(c => c.ClassAddress >= 0x10000UL &&
                                !c.IsEnum &&
                                !c.IsValueType &&
                                !c.Name.StartsWith('<') &&
                                !c.Name.Contains("<>", StringComparison.Ordinal) &&
                                (c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                 c.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
            }

            if (candidates.Count == 0) return found;

            Dictionary<ulong, UnityClassInfo> headerMap = Metadata.BuildLiveHeaderLookup(candidates, ct);
            if (headerMap.Count == 0 || ct.IsCancellationRequested) return found;

            ulong minHeader = ulong.MaxValue;
            ulong maxHeader = 0;
            ulong[] bloom = new ulong[1024];

            foreach (ulong h in headerMap.Keys)
            {
                if (h < minHeader) minHeader = h;
                if (h > maxHeader) maxHeader = h;
                uint slot = (uint)(((h >> 4) ^ (h >> 20)) & 0xFFFF);
                bloom[slot >> 6] |= 1UL << (int)(slot & 63);
            }

            ulong typeTableStart = Layout.TypeInfoTableAddress;
            ulong typeTableEnd = typeTableStart >= 0x10000UL
                ? typeTableStart + ((ulong)Math.Max(1, Layout.ClassCount) * 8UL) + 0x10000UL
                : 0UL;

            ModuleEntry? unityPlayer = _process.GetModule("UnityPlayer.dll");
            ulong upBase = unityPlayer?.BaseAddress ?? 0UL;
            ulong upEnd = unityPlayer?.EndAddress ?? 0UL;

            List<MemoryRegion> regions = _process.QueryRegions(
                writableOnly: true,
                includeImages: false,
                includeMapped: false);

            Dictionary<ulong, string> singletonMap;
            lock (_sync) singletonMap = new Dictionary<ulong, string>(_singletonKeyByInstance);

            int chunkSize = Math.Clamp(AppSettings.Current.ScanChunkSizeMB, 2, 8) * 1024 * 1024;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize + 24);
            var seenInstances = new HashSet<ulong>(2048);
            var perClassCount = new Dictionary<ulong, int>(512);
            long bytesSinceYield = 0;

            try
            {
                for (int r = 0; r < regions.Count && found.Count < maxInstances && !ct.IsCancellationRequested; r++)
                {
                    MemoryRegion reg = regions[r];
                    if (reg.Type != 0x20000 || reg.RegionSize < 0x1000UL || reg.RegionSize > 512UL * 1024 * 1024)
                        continue;

                    ulong offset = 0;
                    while (offset < reg.RegionSize && found.Count < maxInstances && !ct.IsCancellationRequested)
                    {
                        ulong remaining = reg.RegionSize - offset;
                        int toRead = (int)Math.Min((ulong)(chunkSize + 24), remaining);
                        int advance = (int)Math.Min((ulong)chunkSize, remaining);
                        ulong chunkBase = reg.BaseAddress + offset;

                        if (_process.ReadBytes(chunkBase, buffer, toRead, out int read) && read >= 24)
                        {
                            ReadOnlySpan<byte> span = buffer.AsSpan(0, read);
                            int maxStart = Math.Min(advance - 1, read - 24);

                            for (int i = 0; i <= maxStart && found.Count < maxInstances; i += 8)
                            {
                                ulong header = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i, 8));
                                if (header < minHeader || header > maxHeader || (header & 7UL) != 0)
                                    continue;

                                uint slot = (uint)(((header >> 4) ^ (header >> 20)) & 0xFFFF);
                                if ((bloom[slot >> 6] & (1UL << (int)(slot & 63))) == 0)
                                    continue;

                                if (!headerMap.TryGetValue(header, out UnityClassInfo? cls))
                                    continue;

                                ulong instAddr = chunkBase + (ulong)i;

                                if (typeTableEnd > 0 && instAddr >= typeTableStart && instAddr < typeTableEnd)
                                    continue;
                                if (instAddr >= cls.ClassAddress && instAddr < cls.ClassAddress + 0x200UL)
                                    continue;
                                if (i >= 8 && BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i - 8, 8)) == header)
                                    continue;

                                ulong monitor = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i + 8, 8));
                                if (monitor != 0)
                                    continue;

                                if (perClassCount.TryGetValue(cls.ClassAddress, out int clsHits) && clsHits >= maxPerClass)
                                    continue;

                                if (!seenInstances.Add(instAddr))
                                    continue;

                                bool isUnityObj = Metadata.IsUnityObjectClass(cls);
                                ulong nativePtr = 0;
                                string goName = string.Empty;

                                if (isUnityObj)
                                {
                                    ulong cachedPtr = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i + 16, 8));
                                    bool hasValidNative = cachedPtr >= 0x10000UL &&
                                                          cachedPtr < 0x00007FFFFFFFFFFFUL &&
                                                          (cachedPtr & 7UL) == 0 &&
                                                          !headerMap.ContainsKey(cachedPtr);

                                    if (hasValidNative)
                                    {
                                        if (_process.ReadPointer(cachedPtr, out ulong nativeVtable) &&
                                            ((upEnd > 0 && nativeVtable >= upBase && nativeVtable < upEnd) ||
                                             (upEnd == 0 && _process.FindModuleContaining(nativeVtable) is not null)))
                                        {
                                            nativePtr = cachedPtr;
                                        }
                                        else
                                        {
                                            continue;
                                        }
                                    }

                                    if (nativePtr == 0 && !includeDestroyed)
                                        continue;

                                    if (nativePtr >= 0x10000UL)
                                        Metadata.TryReadManagedUnityObjectName(instAddr, cls.IsMonoBehaviour, out goName);
                                }
                                else if (cls.InstanceSize > 0 && cls.InstanceSize < 0x18)
                                {
                                    continue;
                                }

                                if (hasQuery &&
                                    !cls.Name.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                                    !cls.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                                    !goName.Contains(q, StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }

                                perClassCount[cls.ClassAddress] = clsHits + 1;

                                string anchorKey;
                                if (singletonMap.TryGetValue(instAddr, out string? singKey))
                                    anchorKey = singKey;
                                else if (!string.IsNullOrWhiteSpace(goName))
                                    anchorKey = $"UNITY:GO:{goName}.{cls.Name}";
                                else
                                    anchorKey = $"UNITY:Heap:{cls.FullName}";

                                int priority = ScoreClassPriority(cls.FullName) +
                                               ScoreClassPriority(goName) +
                                               (singletonMap.ContainsKey(instAddr) ? 12 : 0) +
                                               (cls.IsMonoBehaviour && nativePtr >= 0x10000UL ? 6 : 0) +
                                               (!string.IsNullOrWhiteSpace(goName) ? 3 : 0);

                                found.Add(new UnityLiveInstanceHit
                                {
                                    InstanceAddress = instAddr,
                                    ClassAddress = cls.ClassAddress,
                                    ClassName = cls.Name,
                                    ClassFullName = cls.FullName,
                                    AssemblyName = cls.AssemblyName,
                                    GameObjectName = goName,
                                    NativeObjectPtr = nativePtr,
                                    IsUnityObject = isUnityObj,
                                    AnchorKey = anchorKey,
                                    Priority = priority
                                });

                                if (!string.IsNullOrWhiteSpace(goName))
                                {
                                    lock (_sync)
                                        _cachedGoAnchors[$"UNITY:GO:{goName}.{cls.Name}"] = (instAddr, cls.ClassAddress);
                                }
                            }
                        }

                        offset += (ulong)advance;
                        bytesSinceYield += advance;
                        if (bytesSinceYield >= 64L * 1024 * 1024)
                        {
                            bytesSinceYield = 0;
                            Thread.Sleep(1);
                        }
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            found = found
                .OrderBy(x => x.IsDestroyed ? 1 : 0)
                .ThenByDescending(x => x.Priority)
                .ThenBy(x => x.ClassFullName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.GameObjectName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (!hasQuery)
            {
                lock (_sync) _liveInstances = found;
                Layout.LiveInstanceCount = found.Count;
            }

            return found;
        }

        public List<UnityLiveInstanceHit> GetCachedLiveInstances(string query = "", int maxResults = 500)
        {
            string q = (query ?? string.Empty).Trim();
            List<UnityLiveInstanceHit> snapshot;
            lock (_sync) snapshot = _liveInstances.ToList();

            IEnumerable<UnityLiveInstanceHit> filtered = string.IsNullOrEmpty(q)
                ? snapshot
                : snapshot.Where(h =>
                    h.ClassName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    h.ClassFullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    h.GameObjectName.Contains(q, StringComparison.OrdinalIgnoreCase));

            return filtered.Take(maxResults).ToList();
        }

        private bool IsEligibleGameplayClass(UnityClassInfo c, bool hasQuery, string query)
        {
            if (c.ClassAddress < 0x10000UL || c.IsEnum || c.IsValueType) return false;
            if (c.Name.StartsWith('<') || c.Name.Contains("<>", StringComparison.Ordinal)) return false;
            if (!c.IsGameScript) return false;

            if (IgnoredThirdPartyPrefixes.Any(p =>
                    c.AssemblyName.StartsWith(p, StringComparison.OrdinalIgnoreCase) ||
                    c.Namespace.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                return false;

            if (hasQuery)
            {
                if (c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    c.FullName.Contains(query, StringComparison.OrdinalIgnoreCase))
                    return true;

                return c.AssemblyName.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }

        public List<UnitySingletonHit> DiscoverSingletons(
            int maxSingletons = 2000,
            CancellationToken ct = default)
        {
            return DiscoverSingletons(maxSingletons, includeStaticOnly: false, ct);
        }

        public List<UnitySingletonHit> DiscoverSingletons(
            int maxSingletons,
            bool includeStaticOnly,
            CancellationToken ct = default)
        {
            var found = new List<UnitySingletonHit>();
            if (!IsReady || !_process.HasHandle) return found;

            if (Layout.Backend == UnityBackendKind.Il2Cpp && !Layout.Il2CppStaticFieldsVerified)
                return found;

            IReadOnlyList<UnityClassInfo> classes = Metadata.GetAllClasses();
            var prioritized = classes
                .Where(c => c.ClassAddress >= 0x10000UL &&
                            c.IsGameScript &&
                            !c.IsEnum &&
                            !c.IsValueType &&
                            !c.Name.StartsWith('<') &&
                            !c.Name.Contains("<>", StringComparison.Ordinal) &&
                            !IgnoredThirdPartyPrefixes.Any(p =>
                                c.AssemblyName.StartsWith(p, StringComparison.OrdinalIgnoreCase) ||
                                c.Namespace.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(c => c.AssemblyName.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(c => ScoreClassPriority(c.FullName))
                .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < prioritized.Count && found.Count < maxSingletons && !ct.IsCancellationRequested; i++)
            {
                UnityClassInfo cls = prioritized[i];

                bool mightInheritGenericSingleton = cls.Fields.Count == 0 &&
                    (cls.Name.Contains("Manager", StringComparison.OrdinalIgnoreCase) ||
                     cls.Name.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
                     cls.Name.Contains("Player", StringComparison.OrdinalIgnoreCase) ||
                     cls.Name.Contains("System", StringComparison.OrdinalIgnoreCase));

                if (Layout.Backend == UnityBackendKind.Il2Cpp && cls.Fields.Count == 0 && !mightInheritGenericSingleton)
                    continue;

                ulong staticBase = Metadata.RefreshStaticFieldsAddress(cls);
                UnityClassInfo? fieldOwner = cls;

                if (!_process.IsValidUserAddress(staticBase))
                {
                    Metadata.EnsureClassRuntimeMeta(cls);
                    if (cls.ParentAddress >= 0x10000UL &&
                        cls.ParentName.Contains("Singleton", StringComparison.OrdinalIgnoreCase))
                    {
                        UnityClassInfo? parentCls = Metadata.GetClassByAddress(cls.ParentAddress);
                        if (parentCls is not null)
                        {
                            staticBase = Metadata.RefreshStaticFieldsAddress(parentCls);
                            if (_process.IsValidUserAddress(staticBase))
                                fieldOwner = parentCls;
                        }
                    }
                }

                if (!_process.IsValidUserAddress(staticBase)) continue;

                List<UnityFieldMeta> staticFields = Metadata.GetStaticFieldsFast(fieldOwner, skipReadOnlyPrimitives: true);
                bool hasWritableStaticPrimitives = false;

                for (int f = 0; f < staticFields.Count && found.Count < maxSingletons; f++)
                {
                    UnityFieldMeta field = staticFields[f];
                    if (!field.IsStatic || field.IsConst || field.HasFieldRva || field.Offset < 0 || field.Offset > 0x4000)
                        continue;

                    if (field.Kind == UnityFieldKind.Class)
                    {
                        ulong slotAddr = staticBase + (ulong)field.Offset;
                        if (!_process.ReadPointer(slotAddr, out ulong instAddr) || !_process.IsValidUserAddress(instAddr))
                            continue;

                        ulong runtimeClsAddr = Metadata.ReadObjectClassAddress(instAddr);
                        if (!_process.IsValidUserAddress(runtimeClsAddr)) continue;

                        UnityClassInfo? runtimeCls = Metadata.GetClassByAddress(runtimeClsAddr);
                        if (runtimeCls is null) continue;

                        if (Metadata.IsUnityObjectClass(runtimeCls) &&
                            Metadata.ReadUnityNativeObjectPtr(instAddr) < 0x10000UL)
                            continue;

                        bool isSelfOrDerived = runtimeClsAddr == cls.ClassAddress ||
                                               Metadata.IsDerivedFrom(runtimeCls, cls.ClassAddress);
                        bool looksLikeSingletonName = SingletonFieldKeywords.Any(k =>
                            field.Name.Contains(k, StringComparison.OrdinalIgnoreCase));

                        if (!isSelfOrDerived && !looksLikeSingletonName) continue;

                        string key = $"UNITY:Singleton:{cls.FullName}.{field.Name}";
                        if (!seenKeys.Add(key)) continue;

                        found.Add(new UnitySingletonHit
                        {
                            AnchorKey = key,
                            ClassFullName = cls.FullName,
                            FieldName = field.Name,
                            ClassAddress = runtimeClsAddr,
                            StaticSlotAddress = slotAddr,
                            InstanceAddress = instAddr,
                            FieldOffset = field.Offset,
                            IsStaticClass = false
                        });
                    }
                    else if (includeStaticOnly && fieldOwner == cls && !field.IsReadOnly && IsScalarEditableKind(field.Kind))
                    {
                        hasWritableStaticPrimitives = true;
                    }
                }

                if (includeStaticOnly && hasWritableStaticPrimitives && found.Count < maxSingletons)
                {
                    string key = $"UNITY:Static:{cls.FullName}";
                    if (seenKeys.Add(key))
                    {
                        found.Add(new UnitySingletonHit
                        {
                            AnchorKey = key,
                            ClassFullName = cls.FullName,
                            FieldName = "<static>",
                            ClassAddress = cls.ClassAddress,
                            StaticSlotAddress = staticBase,
                            InstanceAddress = staticBase,
                            FieldOffset = 0,
                            IsStaticClass = true
                        });
                    }
                }
            }

            found = found
                .OrderByDescending(s => !s.IsStaticClass)
                .ThenByDescending(s => ScoreClassPriority(s.ClassFullName))
                .ThenBy(s => s.ClassFullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            lock (_sync)
            {
                _singletons = found;
                _singletonsByKey = found.ToDictionary(s => s.AnchorKey, s => s, StringComparer.OrdinalIgnoreCase);
                _singletonKeyByInstance.Clear();
                foreach (UnitySingletonHit s in found)
                {
                    if (!s.IsStaticClass && s.InstanceAddress >= 0x10000UL)
                        _singletonKeyByInstance.TryAdd(s.InstanceAddress, s.AnchorKey);
                }
            }

            return found;
        }

        public List<UnitySingletonHit> SearchSingletons(string query, int maxResults = 500)
        {
            string q = (query ?? string.Empty).Trim();
            List<UnitySingletonHit> snapshot;
            lock (_sync) snapshot = _singletons.ToList();

            if (snapshot.Count == 0 && IsReady)
                snapshot = DiscoverSingletons(2000, includeStaticOnly: false, CancellationToken.None);

            IEnumerable<UnitySingletonHit> matches = string.IsNullOrEmpty(q)
                ? snapshot
                : snapshot.Where(s =>
                    s.ClassFullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.FieldName.Contains(q, StringComparison.OrdinalIgnoreCase));

            return matches.Take(maxResults).ToList();
        }

        public bool ProbeGameObjectManager(CancellationToken ct = default)
        {
            Layout.GameObjectManagerSlot = 0;
            Layout.GameObjectManagerAddress = 0;

            if (!_process.IsAttached || !_process.Is64Bit) return false;

            ModuleEntry? unityPlayer = _process.GetModule("UnityPlayer.dll");
            if (unityPlayer is null || unityPlayer.Size == 0) return false;

            var testedSlots = new HashSet<ulong>();

            for (int p = 0; p < GomPatterns.Length && !ct.IsCancellationRequested; p++)
            {
                RipPattern pat = GomPatterns[p];
                List<ulong> matches = ScanModulePattern(unityPlayer, pat.Pattern, 24, ct);

                for (int i = 0; i < matches.Count && !ct.IsCancellationRequested; i++)
                {
                    byte[]? dispBytes = _process.ReadBytesExact(matches[i] + (ulong)pat.DispOffset, 4);
                    if (dispBytes is null) continue;

                    int rel = BinaryPrimitives.ReadInt32LittleEndian(dispBytes);
                    long target = unchecked((long)matches[i] + pat.InstrLen + rel);
                    if (target <= 0x10000L) continue;

                    ulong slot = (ulong)target;
                    if (slot < unityPlayer.BaseAddress || slot >= unityPlayer.EndAddress) continue;
                    if (!testedSlots.Add(slot)) continue;

                    if (_process.ReadPointer(slot, out ulong gomPtr) && ValidateGomCandidate(gomPtr))
                    {
                        Layout.GameObjectManagerSlot = slot;
                        Layout.GameObjectManagerAddress = gomPtr;
                        return true;
                    }

                    if (ValidateGomCandidate(slot))
                    {
                        Layout.GameObjectManagerSlot = 0;
                        Layout.GameObjectManagerAddress = slot;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool ValidateGomCandidate(ulong gomPtr)
        {
            if (!_process.IsValidUserAddress(gomPtr)) return false;

            byte[]? hdr = _process.ReadBytesExact(gomPtr, 0x30);
            if (hdr is null) return false;

            int[] listHeadOffsets = { 0x28, 0x18, 0x08 };
            foreach (int off in listHeadOffsets)
            {
                ulong headNode = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(off, 8));
                if (!_process.IsValidUserAddress(headNode)) continue;

                int validObjects = 0;
                ulong cur = headNode;
                for (int step = 0; step < 12 && _process.IsValidUserAddress(cur); step++)
                {
                    byte[]? node = _process.ReadBytesExact(cur, 0x18);
                    if (node is null) break;

                    ulong next = BinaryPrimitives.ReadUInt64LittleEndian(node.AsSpan(0x08, 8));
                    ulong goPtr = BinaryPrimitives.ReadUInt64LittleEndian(node.AsSpan(0x10, 8));

                    if (Metadata.ReadNativeObjectNamePublic(goPtr, out string name) && name.Length >= 1)
                        validObjects++;

                    if (next == headNode || next == cur) break;
                    cur = next;
                }

                if (validObjects >= 2) return true;
            }

            return false;
        }

        public List<UnityGameObjectHit> SearchGameObjects(string query, int maxResults = 250, CancellationToken ct = default)
        {
            var results = new List<UnityGameObjectHit>();
            if (!_process.HasHandle) return results;

            ulong gomAddr = ResolveLiveGomAddress();
            if (!_process.IsValidUserAddress(gomAddr)) return results;

            string q = (query ?? string.Empty).Trim();
            var visitedGo = new HashSet<ulong>();

            int[] listPairs = { 0x28, 0x08, 0x18 };
            for (int p = 0; p < listPairs.Length && results.Count < maxResults && !ct.IsCancellationRequested; p++)
            {
                int listOff = listPairs[p];
                if (!_process.ReadPointer(gomAddr + (ulong)listOff, out ulong headNode) ||
                    !_process.IsValidUserAddress(headNode))
                    continue;

                ulong lastNode = 0;
                if (listOff >= 8) _process.ReadPointer(gomAddr + (ulong)(listOff - 8), out lastNode);

                var visitedNodes = new HashSet<ulong>();
                ulong cur = headNode;

                for (int step = 0; step < 4096 && results.Count < maxResults && !ct.IsCancellationRequested; step++)
                {
                    if (!_process.IsValidUserAddress(cur) || !visitedNodes.Add(cur)) break;

                    byte[]? node = _process.ReadBytesExact(cur, 0x18);
                    if (node is null) break;

                    ulong next = BinaryPrimitives.ReadUInt64LittleEndian(node.AsSpan(0x08, 8));
                    ulong goPtr = BinaryPrimitives.ReadUInt64LittleEndian(node.AsSpan(0x10, 8));

                    if (_process.IsValidUserAddress(goPtr) && visitedGo.Add(goPtr))
                    {
                        if (Metadata.ReadNativeObjectNamePublic(goPtr, out string goName))
                        {
                            bool nameMatch = string.IsNullOrEmpty(q) ||
                                             goName.Contains(q, StringComparison.OrdinalIgnoreCase);

                            List<(ulong ManagedAddress, ulong ClassAddress, string ClassName)> scripts = ReadGameObjectManagedScripts(goPtr);
                            bool scriptMatch = !nameMatch && scripts.Any(s =>
                                s.ClassName.Contains(q, StringComparison.OrdinalIgnoreCase));

                            if (nameMatch || scriptMatch)
                            {
                                byte[]? meta = _process.ReadBytesExact(goPtr + 0x50UL, 8);
                                int layer = meta is not null ? BinaryPrimitives.ReadInt32LittleEndian(meta.AsSpan(0, 4)) : 0;
                                ushort tag = meta is not null ? BinaryPrimitives.ReadUInt16LittleEndian(meta.AsSpan(4, 2)) : (ushort)0;

                                var hit = new UnityGameObjectHit
                                {
                                    NativeGameObjectAddress = goPtr,
                                    Name = goName,
                                    Layer = layer,
                                    Tag = tag,
                                    Components = scripts
                                };
                                results.Add(hit);

                                lock (_sync)
                                {
                                    foreach (var (mAddr, cAddr, cName) in scripts)
                                    {
                                        string key = $"UNITY:GO:{goName}.{cName}";
                                        _cachedGoAnchors[key] = (mAddr, cAddr);
                                    }
                                }
                            }
                        }
                    }

                    if (cur == lastNode || next == headNode) break;
                    cur = next;
                }
            }

            return results
                .OrderByDescending(g => g.Components.Count > 0)
                .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private ulong ResolveLiveGomAddress()
        {
            if (Layout.GameObjectManagerSlot >= 0x10000UL &&
                _process.ReadPointer(Layout.GameObjectManagerSlot, out ulong liveGom) &&
                _process.IsValidUserAddress(liveGom))
            {
                Layout.GameObjectManagerAddress = liveGom;
                return liveGom;
            }
            return Layout.GameObjectManagerAddress;
        }

        private List<(ulong ManagedAddress, ulong ClassAddress, string ClassName)> ReadGameObjectManagedScripts(ulong goPtr)
        {
            var scripts = new List<(ulong, ulong, string)>();
            if (!IsReady || !_process.IsValidUserAddress(goPtr)) return scripts;

            int compOff = Layout.NativeGameObjectComponentsOffset > 0 ? Layout.NativeGameObjectComponentsOffset : 0x30;
            byte[]? compArr = _process.ReadBytesExact(goPtr + (ulong)compOff, 0x18);
            if (compArr is null) return scripts;

            ulong dataPtr = BinaryPrimitives.ReadUInt64LittleEndian(compArr.AsSpan(0, 8));
            ulong count = BinaryPrimitives.ReadUInt64LittleEndian(compArr.AsSpan(0x10, 8));
            if (!_process.IsValidUserAddress(dataPtr) || count == 0 || count > 128) return scripts;

            byte[]? pairs = _process.ReadBytesExact(dataPtr, (int)(count * 16));
            if (pairs is null) return scripts;

            for (int i = 0; i < (int)count; i++)
            {
                ulong nativeComp = BinaryPrimitives.ReadUInt64LittleEndian(pairs.AsSpan(i * 16 + 8, 8));
                if (!_process.IsValidUserAddress(nativeComp)) continue;

                if (!_process.ReadPointer(nativeComp + 0x28UL, out ulong managedObj) ||
                    !_process.IsValidUserAddress(managedObj))
                    continue;

                ulong clsAddr = Metadata.ReadObjectClassAddress(managedObj);
                if (!_process.IsValidUserAddress(clsAddr)) continue;

                UnityClassInfo? cls = Metadata.GetClassByAddress(clsAddr);
                if (cls is null) continue;

                scripts.Add((managedObj, clsAddr, cls.Name));
            }

            return scripts;
        }

        public bool TryResolveAnchor(string anchorKey, out ulong address)
        {
            address = 0;
            if (!IsReady || !_process.HasHandle || string.IsNullOrWhiteSpace(anchorKey))
                return false;

            if (anchorKey.StartsWith("UNITY:Singleton:", StringComparison.OrdinalIgnoreCase))
            {
                string spec = anchorKey["UNITY:Singleton:".Length..];
                int dot = spec.LastIndexOf('.');
                if (dot <= 0 || dot >= spec.Length - 1) return false;

                string clsName = spec[..dot];
                string fieldName = spec[(dot + 1)..];

                UnityClassInfo? cls = Metadata.FindClass(clsName);
                if (cls is null || cls.ClassAddress < 0x10000UL) return false;

                ulong staticBase = Metadata.RefreshStaticFieldsAddress(cls);
                UnityFieldMeta? field = _process.IsValidUserAddress(staticBase)
                    ? Metadata.GetFields(cls, includeInherited: false)
                        .FirstOrDefault(f => f.IsStatic && f.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (field is null)
                {
                    Metadata.EnsureClassRuntimeMeta(cls);
                    if (cls.ParentAddress >= 0x10000UL)
                    {
                        UnityClassInfo? owner = Metadata.GetClassByAddress(cls.ParentAddress);
                        if (owner is not null)
                        {
                            staticBase = Metadata.RefreshStaticFieldsAddress(owner);
                            if (_process.IsValidUserAddress(staticBase))
                            {
                                field = Metadata.GetFields(owner, includeInherited: false)
                                    .FirstOrDefault(f => f.IsStatic && f.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase));
                            }
                        }
                    }
                }

                if (field is null || field.Offset < 0 || !_process.IsValidUserAddress(staticBase))
                    return false;

                if (_process.ReadPointer(staticBase + (ulong)field.Offset, out ulong inst) &&
                    _process.IsValidUserAddress(inst))
                {
                    address = inst;
                    return true;
                }

                return false;
            }

            if (anchorKey.StartsWith("UNITY:Static:", StringComparison.OrdinalIgnoreCase))
            {
                string clsName = anchorKey["UNITY:Static:".Length..];
                UnityClassInfo? cls = Metadata.FindClass(clsName);
                if (cls is null || cls.ClassAddress < 0x10000UL) return false;

                ulong staticBase = Metadata.RefreshStaticFieldsAddress(cls);
                if (_process.IsValidUserAddress(staticBase))
                {
                    address = staticBase;
                    return true;
                }
                return false;
            }

            if (anchorKey.StartsWith("UNITY:GO:", StringComparison.OrdinalIgnoreCase))
            {
                lock (_sync)
                {
                    if (_cachedGoAnchors.TryGetValue(anchorKey, out var cached) &&
                        _process.IsValidUserAddress(cached.ManagedAddr) &&
                        Metadata.ReadObjectClassAddress(cached.ManagedAddr) == cached.ClassAddr &&
                        Metadata.ReadUnityNativeObjectPtr(cached.ManagedAddr) >= 0x10000UL)
                    {
                        address = cached.ManagedAddr;
                        return true;
                    }
                }

                string spec = anchorKey["UNITY:GO:".Length..];
                int dot = spec.LastIndexOf('.');
                if (dot > 0 && dot < spec.Length - 1)
                {
                    string goName = spec[..dot];
                    string compName = spec[(dot + 1)..];

                    if (Layout.GameObjectManagerAddress >= 0x10000UL)
                    {
                        List<UnityGameObjectHit> hits = SearchGameObjects(goName, maxResults: 16);
                        foreach (UnityGameObjectHit h in hits)
                        {
                            if (!h.Name.Equals(goName, StringComparison.OrdinalIgnoreCase)) continue;
                            var match = h.Components.FirstOrDefault(c =>
                                c.ClassName.Equals(compName, StringComparison.OrdinalIgnoreCase));
                            if (_process.IsValidUserAddress(match.ManagedAddress))
                            {
                                address = match.ManagedAddress;
                                return true;
                            }
                        }
                    }

                    UnityLiveInstanceHit? heapHit = ScanLiveInstances(compName, maxInstances: 64, includeDestroyed: false)
                        .FirstOrDefault(x =>
                            x.ClassName.Equals(compName, StringComparison.OrdinalIgnoreCase) &&
                            x.GameObjectName.Equals(goName, StringComparison.OrdinalIgnoreCase));

                    if (heapHit is not null)
                    {
                        address = heapHit.InstanceAddress;
                        return true;
                    }
                }
            }

            if (anchorKey.StartsWith("UNITY:Heap:", StringComparison.OrdinalIgnoreCase))
            {
                string clsName = anchorKey["UNITY:Heap:".Length..];
                lock (_sync)
                {
                    UnityLiveInstanceHit? cached = _liveInstances.FirstOrDefault(x =>
                        !x.IsDestroyed &&
                        (x.ClassFullName.Equals(clsName, StringComparison.OrdinalIgnoreCase) ||
                         x.ClassName.Equals(clsName, StringComparison.OrdinalIgnoreCase)));

                    if (cached is not null &&
                        _process.IsValidUserAddress(cached.InstanceAddress) &&
                        Metadata.ReadObjectClassAddress(cached.InstanceAddress) == cached.ClassAddress &&
                        (!cached.IsUnityObject || Metadata.ReadUnityNativeObjectPtr(cached.InstanceAddress) >= 0x10000UL))
                    {
                        address = cached.InstanceAddress;
                        return true;
                    }
                }

                UnityLiveInstanceHit? fresh = ScanLiveInstances(clsName, maxInstances: 32, includeDestroyed: false)
                    .FirstOrDefault(x =>
                        x.ClassFullName.Equals(clsName, StringComparison.OrdinalIgnoreCase) ||
                        x.ClassName.Equals(clsName, StringComparison.OrdinalIgnoreCase));

                if (fresh is not null)
                {
                    address = fresh.InstanceAddress;
                    return true;
                }
            }

            return false;
        }

        public List<LiveAnchor> GetLiveAnchors(int maxAnchors = 64)
        {
            var list = new List<LiveAnchor>();
            if (!IsReady || !_process.HasHandle) return list;

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<UnitySingletonHit> singSnap;
            List<UnityLiveInstanceHit> liveSnap;

            lock (_sync)
            {
                singSnap = _singletons.ToList();
                liveSnap = _liveInstances.ToList();
            }

            for (int i = 0; i < singSnap.Count && list.Count < maxAnchors; i++)
            {
                UnitySingletonHit s = singSnap[i];
                if (s.IsStaticClass || !seenKeys.Add(s.AnchorKey)) continue;

                if (TryResolveAnchor(s.AnchorKey, out ulong liveInst))
                {
                    int prio = 88 + Math.Min(10, ScoreClassPriority(s.ClassFullName));
                    list.Add(new LiveAnchor { Key = s.AnchorKey, Address = liveInst, Priority = prio });
                }
            }

            for (int i = 0; i < liveSnap.Count && list.Count < maxAnchors; i++)
            {
                UnityLiveInstanceHit h = liveSnap[i];
                if (h.IsDestroyed || string.IsNullOrWhiteSpace(h.AnchorKey) || !seenKeys.Add(h.AnchorKey))
                    continue;

                if (h.Priority >= 6 && _process.IsValidUserAddress(h.InstanceAddress))
                {
                    list.Add(new LiveAnchor
                    {
                        Key = h.AnchorKey,
                        Address = h.InstanceAddress,
                        Priority = 75 + Math.Min(12, h.Priority)
                    });
                }
            }

            return list;
        }

        public UnityTreeNode? BuildInstanceRootNode(
            ulong instanceAddress,
            string displayLabel,
            string rootAnchorKey = "",
            string rootModuleName = "",
            ulong rootModuleOffset = 0,
            bool rootRequiresDeref = false,
            ulong explicitClassAddress = 0)
        {
            if (!IsReady || !_process.IsValidUserAddress(instanceAddress))
                return null;

            ulong clsAddr = explicitClassAddress >= 0x10000UL
                ? explicitClassAddress
                : Metadata.ReadObjectClassAddress(instanceAddress);

            UnityClassInfo? cls = Metadata.GetClassByAddress(clsAddr);
            if (cls is null) return null;

            bool isDestroyed = Metadata.IsUnityObjectClass(cls) &&
                               Metadata.ReadUnityNativeObjectPtr(instanceAddress) < 0x10000UL;

            var hops = new List<UnityChainHop>();
            if (rootRequiresDeref) hops.Add(new UnityChainHop(0, dereference: true));

            string label = string.IsNullOrWhiteSpace(displayLabel) ? cls.Name : displayLabel;

            return new UnityTreeNode
            {
                Label = label,
                DisplayLabel = label,
                TypeLabel = cls.FullName,
                OwnerClassName = cls.FullName,
                Address = instanceAddress,
                DerefObjectAddress = instanceAddress,
                ClassMetaAddress = cls.ClassAddress,
                TypeDefIndex = cls.TypeDefIndex,
                Kind = UnityFieldKind.Class,
                IsDestroyedUnityObject = isDestroyed,
                CanExpand = true,
                IsEditable = false,
                ValueText = $"0x{instanceAddress:X}",
                RootAnchorKey = rootAnchorKey,
                RootModuleName = rootModuleName,
                RootModuleOffset = rootModuleOffset,
                PathHops = hops
            };
        }

        public UnityTreeNode? BuildStaticClassRootNode(UnityClassInfo cls)
        {
            if (!IsReady || cls.ClassAddress < 0x10000UL) return null;

            ulong staticBase = Metadata.RefreshStaticFieldsAddress(cls);
            if (!_process.IsValidUserAddress(staticBase)) return null;

            return new UnityTreeNode
            {
                Label = $"[STATIC] {cls.Name}",
                DisplayLabel = $"[STATIC] {cls.Name}",
                TypeLabel = cls.FullName,
                OwnerClassName = cls.FullName,
                Address = staticBase,
                DerefObjectAddress = staticBase,
                ClassMetaAddress = cls.ClassAddress,
                TypeDefIndex = cls.TypeDefIndex,
                Kind = UnityFieldKind.Class,
                IsStaticField = true,
                CanExpand = true,
                IsEditable = false,
                ValueText = $"0x{staticBase:X}",
                RootAnchorKey = $"UNITY:Static:{cls.FullName}",
                PathHops = new List<UnityChainHop>()
            };
        }

        public bool TryResolveReflectionPath(
            string reflectionPath,
            out ulong resolvedAddress,
            out UnityTreeNode? resolvedNode,
            out PointerChain? rebuiltChain)
        {
            resolvedAddress = 0;
            resolvedNode = null;
            rebuiltChain = null;

            if (!IsReady || !_process.HasHandle)
                return false;

            if (!WatchEntry.TryParseAnchoredReflectionPath(reflectionPath, out string anchorKey, out List<string> segments))
                return false;

            if (!anchorKey.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase))
                return false;

            UnityTreeNode? current;
            if (anchorKey.StartsWith("UNITY:Static:", StringComparison.OrdinalIgnoreCase))
            {
                string clsName = anchorKey["UNITY:Static:".Length..].Trim();
                UnityClassInfo? staticCls = Metadata.FindClass(clsName);
                if (staticCls is null) return false;
                current = BuildStaticClassRootNode(staticCls);
            }
            else
            {
                if (!TryResolveAnchor(anchorKey, out ulong rootAddr) || !_process.IsValidUserAddress(rootAddr))
                    return false;
                current = BuildInstanceRootNode(rootAddr, $"[{anchorKey}]", anchorKey);
            }

            if (current is null)
                return false;

            for (int s = 0; s < segments.Count; s++)
            {
                string seg = segments[s];
                List<UnityTreeNode> children = ExpandNode(current, maxArrayElements: 512);
                if (children.Count == 0)
                    return false;

                UnityTreeNode? next = MatchUnityPathSegment(children, seg);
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

        private static UnityTreeNode? MatchUnityPathSegment(List<UnityTreeNode> children, string segment)
        {
            string cleanSeg = segment.Replace(" [prop]", string.Empty, StringComparison.Ordinal).Trim();

            for (int i = 0; i < children.Count; i++)
            {
                UnityTreeNode c = children[i];
                if (c.VirtualKind != UnityVirtualNodeKind.None) continue;

                if (c.Label.Equals(segment, StringComparison.OrdinalIgnoreCase))
                    return c;

                string cleanDisp = c.DisplayLabel.Replace(" [prop]", string.Empty, StringComparison.Ordinal).Trim();
                if (cleanDisp.Equals(cleanSeg, StringComparison.OrdinalIgnoreCase))
                    return c;
            }

            if (segment.StartsWith('[') && segment.EndsWith(']') && segment.Length > 2)
            {
                string cleanTarget = segment[1..^1].Trim().Trim('"');
                for (int i = 0; i < children.Count; i++)
                {
                    UnityTreeNode c = children[i];
                    if (c.VirtualKind != UnityVirtualNodeKind.None) continue;

                    string lbl = c.Label;
                    if (lbl.StartsWith('[') && lbl.EndsWith(']') && lbl.Length > 2)
                    {
                        string cleanCand = lbl[1..^1].Trim().Trim('"');
                        if (cleanCand.Equals(cleanTarget, StringComparison.OrdinalIgnoreCase))
                            return c;
                    }
                }
            }

            return null;
        }

        public UnityTreeNode BuildLiveFieldLeafNode(UnityLiveFieldHit hit)
        {
            string goPrefix = !string.IsNullOrWhiteSpace(hit.GameObjectName) ? $"{hit.GameObjectName} :: " : string.Empty;
            string shortCls = hit.ClassFullName.Contains('.')
                ? hit.ClassFullName[(hit.ClassFullName.LastIndexOf('.') + 1)..]
                : hit.ClassFullName;

            var node = new UnityTreeNode
            {
                Label = hit.FieldName,
                DisplayLabel = $"{goPrefix}{shortCls}.{hit.FieldDisplayName}",
                TypeLabel = hit.FieldType,
                OwnerClassName = hit.ClassFullName,
                Address = hit.FieldAddress,
                DerefObjectAddress = hit.InstanceAddress,
                ClassMetaAddress = hit.ClassAddress,
                OffsetFromParent = hit.FieldOffset,
                Kind = hit.FieldKind,
                FieldMeta = hit.FieldMeta,
                CanExpand = false,
                IsEditable = IsScalarEditableKind(hit.FieldKind),
                ValueText = hit.ValueText,
                RootAnchorKey = hit.AnchorKey,
                PathHops = new List<UnityChainHop> { new(hit.FieldOffset, dereference: false) }
            };

            RefreshNodeValue(node);
            return node;
        }

        public List<UnityTreeNode> ExpandNode(UnityTreeNode parent, int maxArrayElements = 128)
        {
            var children = new List<UnityTreeNode>();
            parent.ChildrenLoaded = true;

            if (!IsReady || !_process.HasHandle) return children;

            if (parent.VirtualKind == UnityVirtualNodeKind.GameObjectComponents)
            {
                ExpandSiblingGameObjectComponents(parent, children);
                return children;
            }

            if (parent.VirtualKind == UnityVirtualNodeKind.StaticFields)
            {
                UnityClassInfo? sCls = Metadata.GetClassByAddress(parent.ClassMetaAddress)
                                       ?? Metadata.GetClassByTypeDefIndex(parent.TypeDefIndex);
                if (sCls is not null)
                    ExpandStaticClassFields(parent, sCls, children);
                return children;
            }

            if (parent.Kind == UnityFieldKind.Array)
            {
                ExpandManagedArray(parent, parent.DerefObjectAddress, maxArrayElements, children);
                return children;
            }

            if (parent.Kind == UnityFieldKind.List)
            {
                ExpandManagedList(parent, parent.DerefObjectAddress, maxArrayElements, children);
                return children;
            }

            if (parent.Kind == UnityFieldKind.Dictionary)
            {
                ExpandManagedDictionary(parent, parent.DerefObjectAddress, maxArrayElements, children);
                return children;
            }

            if (parent.IsStaticField && parent.ClassMetaAddress >= 0x10000UL && parent.FieldMeta is null)
            {
                UnityClassInfo? staticCls = Metadata.GetClassByAddress(parent.ClassMetaAddress);
                if (staticCls is not null)
                    ExpandStaticClassFields(parent, staticCls, children);
                return children;
            }

            if (parent.Kind == UnityFieldKind.Struct)
            {
                UnityClassInfo? structCls = Metadata.GetClassByAddress(parent.ClassMetaAddress)
                                            ?? Metadata.GetClassByTypeDefIndex(parent.TypeDefIndex);
                if (structCls is not null)
                {
                    if (parent.ClassMetaAddress < 0x10000UL && structCls.ClassAddress >= 0x10000UL)
                        parent.ClassMetaAddress = structCls.ClassAddress;
                    ExpandInlineStructFields(parent, structCls, children);
                }
                return children;
            }

            ulong objAddr = parent.DerefObjectAddress >= 0x10000UL ? parent.DerefObjectAddress : parent.Address;
            if (!_process.IsValidUserAddress(objAddr)) return children;

            ulong runtimeClsAddr = Metadata.ReadObjectClassAddress(objAddr);
            UnityClassInfo? cls = Metadata.GetClassByAddress(runtimeClsAddr)
                                  ?? Metadata.GetClassByAddress(parent.ClassMetaAddress)
                                  ?? Metadata.GetClassByTypeDefIndex(parent.TypeDefIndex);
            if (cls is null) return children;

            Metadata.EnsureClassRuntimeMeta(cls);
            List<UnityFieldMeta> fields = Metadata.GetFields(cls, includeInherited: true);

            if (cls.IsMonoBehaviour && Metadata.ReadUnityNativeObjectPtr(objAddr) >= 0x10000UL)
            {
                children.Add(new UnityTreeNode
                {
                    Label = "[GameObject Components]",
                    DisplayLabel = "[GameObject Components]",
                    TypeLabel = "Sibling Scripts",
                    OwnerClassName = cls.FullName,
                    Address = objAddr,
                    DerefObjectAddress = objAddr,
                    ClassMetaAddress = cls.ClassAddress,
                    Kind = UnityFieldKind.Class,
                    VirtualKind = UnityVirtualNodeKind.GameObjectComponents,
                    CanExpand = true,
                    IsEditable = false,
                    ValueText = "(expand for attached scripts)"
                });
            }

            ulong staticBase = Metadata.RefreshStaticFieldsAddress(cls);
            if (_process.IsValidUserAddress(staticBase) &&
                fields.Any(f => f.IsStatic && !f.IsConst && !f.HasFieldRva && f.Offset >= 0 &&
                                (!f.IsReadOnly || f.Kind == UnityFieldKind.Class)))
            {
                children.Add(new UnityTreeNode
                {
                    Label = "[Static Fields]",
                    DisplayLabel = "[Static Fields]",
                    TypeLabel = cls.FullName,
                    OwnerClassName = cls.FullName,
                    Address = staticBase,
                    DerefObjectAddress = staticBase,
                    ClassMetaAddress = cls.ClassAddress,
                    TypeDefIndex = cls.TypeDefIndex,
                    Kind = UnityFieldKind.Class,
                    VirtualKind = UnityVirtualNodeKind.StaticFields,
                    IsStaticField = true,
                    CanExpand = true,
                    IsEditable = false,
                    ValueText = $"@ 0x{staticBase:X}",
                    RootAnchorKey = $"UNITY:Static:{cls.FullName}"
                });
            }

            for (int i = 0; i < fields.Count; i++)
            {
                UnityFieldMeta f = fields[i];
                if (f.IsStatic || f.IsConst || f.HasFieldRva || f.Offset < 0) continue;

                if (f.Name.Equals("m_CachedPtr", StringComparison.Ordinal)) continue;
                if (f.Name.StartsWith('<') && !f.Name.EndsWith(">k__BackingField", StringComparison.Ordinal))
                    continue;

                ulong fieldAddr = objAddr + (ulong)f.Offset;
                var childHops = new List<UnityChainHop>(parent.PathHops);

                if (parent.FieldMeta is not null && parent.Kind == UnityFieldKind.Class)
                    childHops.Add(new UnityChainHop(0, dereference: true));
                else if (parent.IsArrayElement && parent.Kind == UnityFieldKind.Class)
                    childHops.Add(new UnityChainHop(0, dereference: true));

                childHops.Add(new UnityChainHop(f.Offset, dereference: false));

                UnityTreeNode child = CreateFieldTreeNode(parent, f, fieldAddr, f.Offset, isStatic: false, childHops);
                RefreshNodeValue(child);
                children.Add(child);
            }

            return children;
        }

        private void ExpandSiblingGameObjectComponents(UnityTreeNode parent, List<UnityTreeNode> children)
        {
            if (!Metadata.TryReadSiblingComponents(
                parent.DerefObjectAddress,
                out _,
                out string goName,
                out var siblings))
            {
                parent.ValueText = "(native component list unavailable)";
                return;
            }

            parent.ValueText = !string.IsNullOrWhiteSpace(goName)
                ? $"({goName} | {siblings.Count} script(s))"
                : $"({siblings.Count} script(s))";

            foreach (var (mAddr, cAddr, cName) in siblings)
            {
                bool isSelf = mAddr == parent.DerefObjectAddress;
                string label = isSelf ? $"{cName} (this)" : cName;
                string anchorKey = !string.IsNullOrWhiteSpace(goName)
                    ? $"UNITY:GO:{goName}.{cName}"
                    : $"UNITY:Heap:{cName}";

                UnityTreeNode? compNode = BuildInstanceRootNode(
                    mAddr,
                    label,
                    anchorKey,
                    explicitClassAddress: cAddr);

                if (compNode is not null)
                    children.Add(compNode);
            }
        }

        private void ExpandStaticClassFields(UnityTreeNode parent, UnityClassInfo cls, List<UnityTreeNode> children)
        {
            ulong staticBase = Metadata.RefreshStaticFieldsAddress(cls);
            if (!_process.IsValidUserAddress(staticBase)) return;

            List<UnityFieldMeta> fields = Metadata.GetFields(cls, includeInherited: false);
            for (int i = 0; i < fields.Count; i++)
            {
                UnityFieldMeta f = fields[i];
                if (!f.IsStatic || f.IsConst || f.HasFieldRva || f.Offset < 0) continue;
                if (f.IsReadOnly && f.Kind != UnityFieldKind.Class) continue;
                if (f.Name.StartsWith('<') && !f.Name.EndsWith(">k__BackingField", StringComparison.Ordinal))
                    continue;

                ulong fieldAddr = staticBase + (ulong)f.Offset;
                var childHops = new List<UnityChainHop> { new(f.Offset, dereference: false) };

                var child = new UnityTreeNode
                {
                    Label = f.Name,
                    DisplayLabel = f.DisplayName,
                    TypeLabel = f.DisplayType,
                    OwnerClassName = f.OwnerClassName,
                    Address = fieldAddr,
                    ClassMetaAddress = f.TargetClassAddress,
                    TypeDefIndex = f.TargetTypeDefIndex,
                    OffsetFromParent = f.Offset,
                    Kind = f.Kind,
                    FieldMeta = f,
                    IsStaticField = true,
                    CanExpand = f.IsExpandable,
                    IsEditable = IsScalarEditableKind(f.Kind),
                    RootAnchorKey = $"UNITY:Static:{cls.FullName}",
                    PathHops = childHops
                };

                RefreshNodeValue(child);
                children.Add(child);
            }
        }

        private void ExpandInlineStructFields(UnityTreeNode parent, UnityClassInfo structCls, List<UnityTreeNode> children)
        {
            if (!_process.IsValidUserAddress(parent.Address)) return;

            List<UnityFieldMeta> fields = Metadata.GetFields(structCls, includeInherited: true)
                .Where(f => !f.IsStatic && !f.IsConst && !f.HasFieldRva && f.Offset >= 0)
                .ToList();

            if (fields.Count == 0) return;

            int headerAdjust = fields.Min(f => f.Offset) >= 0x10 ? 0x10 : 0;

            for (int i = 0; i < fields.Count; i++)
            {
                UnityFieldMeta f = fields[i];
                if (f.Name.StartsWith('<') && !f.Name.EndsWith(">k__BackingField", StringComparison.Ordinal))
                    continue;

                int relOffset = Math.Max(0, f.Offset - headerAdjust);
                ulong fieldAddr = parent.Address + (ulong)relOffset;

                var childHops = new List<UnityChainHop>(parent.PathHops)
                {
                    new(relOffset, dereference: false)
                };

                UnityTreeNode child = CreateFieldTreeNode(parent, f, fieldAddr, relOffset, isStatic: false, childHops);
                RefreshNodeValue(child);
                children.Add(child);
            }
        }

        private void ExpandManagedArray(
            UnityTreeNode parent,
            ulong arrayObjAddr,
            int maxElements,
            List<UnityTreeNode> children)
        {
            if (!_process.IsValidUserAddress(arrayObjAddr)) return;

            byte[]? lenBytes = _process.ReadBytesExact(arrayObjAddr + 0x18UL, 4);
            if (lenBytes is null) return;

            int count = BinaryPrimitives.ReadInt32LittleEndian(lenBytes);
            if (count <= 0 || count > 100_000) return;

            int showCount = Math.Min(count, maxElements);
            ResolveContainerElementInfo(parent, arrayObjAddr, out UnityFieldKind elemKind, out string elemTypeName, out ulong elemClsAddr, out int elemTypeDefIdx, out int elemStride);

            for (int i = 0; i < showCount; i++)
            {
                int elemOff = 0x20 + (i * elemStride);
                ulong elemAddr = arrayObjAddr + (ulong)elemOff;

                var elemHops = new List<UnityChainHop>(parent.PathHops)
                {
                    new(0, dereference: true),
                    new(elemOff, dereference: false)
                };

                var node = new UnityTreeNode
                {
                    Label = $"[{i}]",
                    DisplayLabel = $"[{i}]",
                    TypeLabel = elemTypeName,
                    OwnerClassName = parent.OwnerClassName,
                    Address = elemAddr,
                    ClassMetaAddress = elemClsAddr,
                    TypeDefIndex = elemTypeDefIdx,
                    OffsetFromParent = elemOff,
                    Kind = elemKind,
                    IsArrayElement = true,
                    CanExpand = elemKind is UnityFieldKind.Class or UnityFieldKind.Struct or UnityFieldKind.Array or UnityFieldKind.List or UnityFieldKind.Dictionary,
                    IsEditable = IsScalarEditableKind(elemKind),
                    RootAnchorKey = parent.RootAnchorKey,
                    RootModuleName = parent.RootModuleName,
                    RootModuleOffset = parent.RootModuleOffset,
                    PathHops = elemHops
                };

                RefreshNodeValue(node);
                children.Add(node);
            }
        }

        private void ExpandManagedList(
            UnityTreeNode parent,
            ulong listObjAddr,
            int maxElements,
            List<UnityTreeNode> children)
        {
            if (!_process.IsValidUserAddress(listObjAddr)) return;

            byte[]? hdr = _process.ReadBytesExact(listObjAddr + 0x10UL, 12);
            if (hdr is null) return;

            ulong itemsArray = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0, 8));
            int size = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(8, 4));
            if (!_process.IsValidUserAddress(itemsArray) || size <= 0 || size > 100_000) return;

            int showCount = Math.Min(size, maxElements);
            ResolveContainerElementInfo(parent, itemsArray, out UnityFieldKind elemKind, out string elemTypeName, out ulong elemClsAddr, out int elemTypeDefIdx, out int elemStride);

            for (int i = 0; i < showCount; i++)
            {
                int elemOff = 0x20 + (i * elemStride);
                ulong elemAddr = itemsArray + (ulong)elemOff;

                var elemHops = new List<UnityChainHop>(parent.PathHops)
                {
                    new(0, dereference: true),
                    new(0x10, dereference: true),
                    new(elemOff, dereference: false)
                };

                var node = new UnityTreeNode
                {
                    Label = $"[{i}]",
                    DisplayLabel = $"[{i}]",
                    TypeLabel = elemTypeName,
                    OwnerClassName = parent.OwnerClassName,
                    Address = elemAddr,
                    ClassMetaAddress = elemClsAddr,
                    TypeDefIndex = elemTypeDefIdx,
                    OffsetFromParent = elemOff,
                    Kind = elemKind,
                    IsArrayElement = true,
                    CanExpand = elemKind is UnityFieldKind.Class or UnityFieldKind.Struct or UnityFieldKind.Array or UnityFieldKind.List or UnityFieldKind.Dictionary,
                    IsEditable = IsScalarEditableKind(elemKind),
                    RootAnchorKey = parent.RootAnchorKey,
                    RootModuleName = parent.RootModuleName,
                    RootModuleOffset = parent.RootModuleOffset,
                    PathHops = elemHops
                };

                RefreshNodeValue(node);
                children.Add(node);
            }
        }

        private void ExpandManagedDictionary(
            UnityTreeNode parent,
            ulong dictObjAddr,
            int maxElements,
            List<UnityTreeNode> children)
        {
            if (!_process.IsValidUserAddress(dictObjAddr)) return;
            if (!TryReadDictionaryHeader(dictObjAddr, out ulong entriesArray, out int entriesOff, out int count, out _))
                return;

            byte[]? arrLenBytes = _process.ReadBytesExact(entriesArray + 0x18UL, 4);
            if (arrLenBytes is null) return;

            int arrLen = BinaryPrimitives.ReadInt32LittleEndian(arrLenBytes);
            if (arrLen <= 0 || arrLen > 100_000) return;

            int scanEntries = Math.Min(Math.Min(count, arrLen), 4096);
            if (scanEntries <= 0) return;

            UnityFieldKind keyKind = parent.FieldMeta is not null && parent.FieldMeta.KeyKind != UnityFieldKind.Unknown
                ? parent.FieldMeta.KeyKind
                : UnityFieldKind.Int32;
            int keySize = parent.FieldMeta is not null && parent.FieldMeta.KeySize > 0
                ? parent.FieldMeta.KeySize
                : 4;

            UnityFieldKind valKind = parent.FieldMeta is not null && parent.FieldMeta.ElementKind != UnityFieldKind.Unknown
                ? parent.FieldMeta.ElementKind
                : UnityFieldKind.Class;
            int valSize = parent.FieldMeta is not null && parent.FieldMeta.ElementSize > 0
                ? parent.FieldMeta.ElementSize
                : 8;
            string valTypeName = parent.FieldMeta is not null && !string.IsNullOrWhiteSpace(parent.FieldMeta.ElementTypeName)
                ? parent.FieldMeta.ElementTypeName
                : valKind.ToString();
            ulong valClsAddr = parent.FieldMeta?.ElementClassAddress ?? 0;
            int valTypeDefIdx = parent.FieldMeta?.ElementTypeDefIndex ?? -1;

            int keyAlign = GetFieldAlignment(keyKind, keySize);
            int valAlign = GetFieldAlignment(valKind, valSize);

            const int keyOff = 8;
            int valOff = AlignUp(keyOff + keySize, valAlign);
            int entryAlign = Math.Max(4, Math.Max(keyAlign, valAlign));
            int entryStride = AlignUp(valOff + valSize, entryAlign);

            int maxBytes = Math.Min(scanEntries * entryStride, 256 * 1024);
            int readableEntries = maxBytes / entryStride;
            if (readableEntries <= 0) return;

            byte[]? rawEntries = _process.ReadBytesExact(entriesArray + 0x20UL, readableEntries * entryStride);
            if (rawEntries is null) return;

            int shown = 0;
            for (int i = 0; i < readableEntries && shown < maxElements; i++)
            {
                int entryRel = i * entryStride;
                int hashCode = BinaryPrimitives.ReadInt32LittleEndian(rawEntries.AsSpan(entryRel, 4));
                if (hashCode < 0) continue;

                string keyLabel = FormatKeyPreview(rawEntries.AsSpan(entryRel + keyOff, keySize), keyKind);
                int elemValOff = 0x20 + entryRel + valOff;
                ulong valAddr = entriesArray + (ulong)elemValOff;

                var valHops = new List<UnityChainHop>(parent.PathHops)
                {
                    new(0, dereference: true),
                    new(entriesOff, dereference: true),
                    new(elemValOff, dereference: false)
                };

                var node = new UnityTreeNode
                {
                    Label = $"[{keyLabel}]",
                    DisplayLabel = $"[{keyLabel}]",
                    TypeLabel = valTypeName,
                    OwnerClassName = parent.OwnerClassName,
                    Address = valAddr,
                    ClassMetaAddress = valClsAddr,
                    TypeDefIndex = valTypeDefIdx,
                    OffsetFromParent = elemValOff,
                    Kind = valKind,
                    IsArrayElement = true,
                    CanExpand = valKind is UnityFieldKind.Class or UnityFieldKind.Struct or UnityFieldKind.Array or UnityFieldKind.List or UnityFieldKind.Dictionary,
                    IsEditable = IsScalarEditableKind(valKind),
                    RootAnchorKey = parent.RootAnchorKey,
                    RootModuleName = parent.RootModuleName,
                    RootModuleOffset = parent.RootModuleOffset,
                    PathHops = valHops
                };

                RefreshNodeValue(node);
                children.Add(node);
                shown++;
            }
        }

        private bool TryReadDictionaryHeader(
            ulong dictObjAddr,
            out ulong entriesArray,
            out int entriesOffset,
            out int count,
            out int activeCount)
        {
            entriesArray = 0;
            entriesOffset = 0x18;
            count = 0;
            activeCount = 0;

            int countOff = 0x20;
            int freeCountOff = -1;

            ulong rtClsAddr = Metadata.ReadObjectClassAddress(dictObjAddr);
            UnityClassInfo? rtCls = Metadata.GetClassByAddress(rtClsAddr);
            if (rtCls is not null)
            {
                List<UnityFieldMeta> fields = Metadata.GetFields(rtCls, includeInherited: false);
                foreach (UnityFieldMeta f in fields)
                {
                    if (f.IsStatic || f.Offset < 0) continue;
                    string n = f.Name.TrimStart('_');
                    if (n.Equals("entries", StringComparison.OrdinalIgnoreCase))
                        entriesOffset = f.Offset;
                    else if (n.Equals("count", StringComparison.OrdinalIgnoreCase))
                        countOff = f.Offset;
                    else if (n.Equals("freeCount", StringComparison.OrdinalIgnoreCase))
                        freeCountOff = f.Offset;
                }
            }

            if (!_process.ReadPointer(dictObjAddr + (ulong)entriesOffset, out entriesArray) ||
                !_process.IsValidUserAddress(entriesArray))
                return false;

            byte[]? cntBytes = _process.ReadBytesExact(dictObjAddr + (ulong)countOff, 4);
            if (cntBytes is null) return false;

            count = BinaryPrimitives.ReadInt32LittleEndian(cntBytes);
            if (count < 0 || count > 1_000_000) return false;

            int freeCount = 0;
            if (freeCountOff >= 0)
            {
                byte[]? fcBytes = _process.ReadBytesExact(dictObjAddr + (ulong)freeCountOff, 4);
                if (fcBytes is not null)
                {
                    int fc = BinaryPrimitives.ReadInt32LittleEndian(fcBytes);
                    if (fc >= 0 && fc <= count) freeCount = fc;
                }
            }

            activeCount = Math.Max(0, count - freeCount);
            return true;
        }

        private string FormatKeyPreview(ReadOnlySpan<byte> keyBytes, UnityFieldKind keyKind)
        {
            switch (keyKind)
            {
                case UnityFieldKind.String:
                    if (keyBytes.Length >= 8)
                    {
                        ulong strObj = BinaryPrimitives.ReadUInt64LittleEndian(keyBytes);
                        if (_process.IsValidUserAddress(strObj))
                            return $"\"{ReadManagedString(strObj, 48)}\"";
                    }
                    return "null";

                case UnityFieldKind.Bool: return keyBytes.Length >= 1 && keyBytes[0] != 0 ? "true" : "false";
                case UnityFieldKind.Byte: return keyBytes.Length >= 1 ? keyBytes[0].ToString(CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.Int8: return keyBytes.Length >= 1 ? ((sbyte)keyBytes[0]).ToString(CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.Int16: return keyBytes.Length >= 2 ? BinaryPrimitives.ReadInt16LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.UInt16: return keyBytes.Length >= 2 ? BinaryPrimitives.ReadUInt16LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.Int32:
                case UnityFieldKind.Enum:
                    return keyBytes.Length switch
                    {
                        1 => keyBytes[0].ToString(CultureInfo.InvariantCulture),
                        2 => BinaryPrimitives.ReadInt16LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture),
                        >= 8 => BinaryPrimitives.ReadInt64LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture),
                        >= 4 => BinaryPrimitives.ReadInt32LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture),
                        _ => "?"
                    };
                case UnityFieldKind.UInt32: return keyBytes.Length >= 4 ? BinaryPrimitives.ReadUInt32LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.Int64: return keyBytes.Length >= 8 ? BinaryPrimitives.ReadInt64LittleEndian(keyBytes).ToString(CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.UInt64:
                case UnityFieldKind.IntPtr:
                    return keyBytes.Length >= 8 ? $"0x{BinaryPrimitives.ReadUInt64LittleEndian(keyBytes):X}" : "?";
                case UnityFieldKind.Float:
                    return keyBytes.Length >= 4 ? BinaryPrimitives.ReadSingleLittleEndian(keyBytes).ToString("0.##", CultureInfo.InvariantCulture) : "?";
                case UnityFieldKind.Class:
                    if (keyBytes.Length >= 8)
                    {
                        ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(keyBytes);
                        if (_process.IsValidUserAddress(ptr))
                        {
                            ulong cAddr = Metadata.ReadObjectClassAddress(ptr);
                            UnityClassInfo? cls = Metadata.GetClassByAddress(cAddr);
                            if (cls is not null)
                            {
                                if (Metadata.IsUnityObjectClass(cls) &&
                                    Metadata.TryReadManagedUnityObjectName(ptr, cls.IsMonoBehaviour, out string objName))
                                    return $"{objName}:{cls.Name}";
                                return $"{cls.Name}@0x{ptr:X}";
                            }
                            return $"0x{ptr:X}";
                        }
                    }
                    return "null";
                default:
                    return keyBytes.Length >= 4 ? $"0x{BinaryPrimitives.ReadUInt32LittleEndian(keyBytes):X}" : "?";
            }
        }

        private void ResolveContainerElementInfo(
            UnityTreeNode parent,
            ulong backingArrayAddr,
            out UnityFieldKind elemKind,
            out string elemTypeName,
            out ulong elemClsAddr,
            out int elemTypeDefIdx,
            out int elemStride)
        {
            if (parent.FieldMeta is not null &&
                parent.FieldMeta.ElementKind != UnityFieldKind.Unknown &&
                parent.FieldMeta.ElementSize > 0)
            {
                elemKind = parent.FieldMeta.ElementKind;
                elemTypeName = !string.IsNullOrWhiteSpace(parent.FieldMeta.ElementTypeName)
                    ? parent.FieldMeta.ElementTypeName
                    : elemKind.ToString();
                elemClsAddr = parent.FieldMeta.ElementClassAddress;
                elemTypeDefIdx = parent.FieldMeta.ElementTypeDefIndex;
                elemStride = parent.FieldMeta.ElementSize;
                return;
            }

            elemTypeName = InferElementTypeName(parent.TypeLabel);
            elemClsAddr = 0;
            elemTypeDefIdx = -1;
            elemStride = InferElementStride(elemTypeName, backingArrayAddr, out elemKind);
        }

        private UnityTreeNode CreateFieldTreeNode(
            UnityTreeNode parent,
            UnityFieldMeta field,
            ulong fieldAddr,
            int offsetFromParent,
            bool isStatic,
            List<UnityChainHop> hops)
        {
            return new UnityTreeNode
            {
                Label = field.Name,
                DisplayLabel = field.DisplayName,
                TypeLabel = field.DisplayType,
                OwnerClassName = field.OwnerClassName,
                Address = fieldAddr,
                ClassMetaAddress = field.TargetClassAddress,
                TypeDefIndex = field.TargetTypeDefIndex,
                OffsetFromParent = offsetFromParent,
                Kind = field.Kind,
                FieldMeta = field,
                IsStaticField = isStatic,
                CanExpand = field.IsExpandable,
                IsEditable = IsScalarEditableKind(field.Kind),
                RootAnchorKey = parent.RootAnchorKey,
                RootModuleName = parent.RootModuleName,
                RootModuleOffset = parent.RootModuleOffset,
                PathHops = hops
            };
        }

        public void RefreshNodeValue(UnityTreeNode node)
        {
            if (node.VirtualKind != UnityVirtualNodeKind.None)
                return;

            if (!_process.HasHandle || !_process.IsValidUserAddress(node.Address))
            {
                node.ValueText = "???";
                return;
            }

            switch (node.Kind)
            {
                case UnityFieldKind.Bool:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 1);
                        node.ValueText = b is null ? "???" : (b[0] != 0 ? "1 (true)" : "0 (false)");
                        break;
                    }

                case UnityFieldKind.Byte:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 1);
                        node.ValueText = b is null ? "???" : b[0].ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.Int8:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 1);
                        node.ValueText = b is null ? "???" : ((sbyte)b[0]).ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.Char:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 2);
                        node.ValueText = b is null ? "???" : $"'{(char)BinaryPrimitives.ReadUInt16LittleEndian(b)}'";
                        break;
                    }

                case UnityFieldKind.Int16:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 2);
                        node.ValueText = b is null ? "???" : BinaryPrimitives.ReadInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.UInt16:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 2);
                        node.ValueText = b is null ? "???" : BinaryPrimitives.ReadUInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.Int32:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        node.ValueText = b is null ? "???" : BinaryPrimitives.ReadInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.Enum:
                    {
                        ResolveEnumLayout(node, out UnityFieldKind uKind, out int eSize);
                        byte[]? b = _process.ReadBytesExact(node.Address, eSize);
                        if (b is null) { node.ValueText = "???"; break; }
                        node.ValueText = uKind switch
                        {
                            UnityFieldKind.Byte => b[0].ToString(CultureInfo.InvariantCulture),
                            UnityFieldKind.Int8 => ((sbyte)b[0]).ToString(CultureInfo.InvariantCulture),
                            UnityFieldKind.Int16 => BinaryPrimitives.ReadInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture),
                            UnityFieldKind.UInt16 => BinaryPrimitives.ReadUInt16LittleEndian(b).ToString(CultureInfo.InvariantCulture),
                            UnityFieldKind.UInt32 => BinaryPrimitives.ReadUInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture),
                            UnityFieldKind.Int64 => BinaryPrimitives.ReadInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture),
                            UnityFieldKind.UInt64 => BinaryPrimitives.ReadUInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture),
                            _ => BinaryPrimitives.ReadInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture)
                        };
                        break;
                    }

                case UnityFieldKind.UInt32:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        node.ValueText = b is null ? "???" : BinaryPrimitives.ReadUInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.Int64:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 8);
                        node.ValueText = b is null ? "???" : BinaryPrimitives.ReadInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                case UnityFieldKind.UInt64:
                case UnityFieldKind.IntPtr:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 8);
                        node.ValueText = b is null ? "???" : $"0x{BinaryPrimitives.ReadUInt64LittleEndian(b):X}";
                        break;
                    }

                case UnityFieldKind.Float:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 4);
                        if (b is null) { node.ValueText = "???"; break; }
                        float f = BinaryPrimitives.ReadSingleLittleEndian(b);
                        node.ValueText = float.IsFinite(f) ? ValueCodec.FormatNumber(ScanValueType.Float, f) : "NaN";
                        break;
                    }

                case UnityFieldKind.Double:
                    {
                        byte[]? b = _process.ReadBytesExact(node.Address, 8);
                        if (b is null) { node.ValueText = "???"; break; }
                        double d = BinaryPrimitives.ReadDoubleLittleEndian(b);
                        node.ValueText = double.IsFinite(d) ? ValueCodec.FormatNumber(ScanValueType.Double, d) : "NaN";
                        break;
                    }

                case UnityFieldKind.String:
                    {
                        if (_process.ReadPointer(node.Address, out ulong strObj) && _process.IsValidUserAddress(strObj))
                        {
                            string s = ReadManagedString(strObj, 96);
                            node.ValueText = $"\"{s}\"";
                        }
                        else
                        {
                            node.ValueText = "null";
                        }
                        break;
                    }

                case UnityFieldKind.Struct:
                    {
                        if (node.ClassMetaAddress < 0x10000UL && node.TypeDefIndex >= 0)
                        {
                            UnityClassInfo? lazyCls = Metadata.GetClassByTypeDefIndex(node.TypeDefIndex);
                            if (lazyCls is not null && lazyCls.ClassAddress >= 0x10000UL)
                                node.ClassMetaAddress = lazyCls.ClassAddress;
                        }
                        node.CanExpand = node.ClassMetaAddress >= 0x10000UL || node.TypeDefIndex >= 0;
                        node.ValueText = FormatCommonUnityStruct(node.TypeLabel, node.Address);
                        break;
                    }

                case UnityFieldKind.Array:
                    {
                        if (_process.ReadPointer(node.Address, out ulong arrPtr) && _process.IsValidUserAddress(arrPtr))
                        {
                            node.DerefObjectAddress = arrPtr;
                            byte[]? lenBytes = _process.ReadBytesExact(arrPtr + 0x18UL, 4);
                            int len = lenBytes is not null ? BinaryPrimitives.ReadInt32LittleEndian(lenBytes) : 0;
                            if (len < 0 || len > 1_000_000) len = 0;
                            node.ArrayCount = len;
                            node.CanExpand = len > 0;
                            node.ValueText = $"0x{arrPtr:X} [{len}]";
                        }
                        else
                        {
                            node.DerefObjectAddress = 0;
                            node.ArrayCount = 0;
                            node.CanExpand = false;
                            node.ValueText = "null";
                        }
                        break;
                    }

                case UnityFieldKind.List:
                    {
                        if (_process.ReadPointer(node.Address, out ulong listPtr) && _process.IsValidUserAddress(listPtr))
                        {
                            node.DerefObjectAddress = listPtr;
                            byte[]? sizeBytes = _process.ReadBytesExact(listPtr + 0x18UL, 4);
                            int size = sizeBytes is not null ? BinaryPrimitives.ReadInt32LittleEndian(sizeBytes) : 0;
                            if (size < 0 || size > 1_000_000) size = 0;
                            node.ArrayCount = size;
                            node.CanExpand = size > 0;
                            node.ValueText = $"0x{listPtr:X} [{size}]";
                        }
                        else
                        {
                            node.DerefObjectAddress = 0;
                            node.ArrayCount = 0;
                            node.CanExpand = false;
                            node.ValueText = "null";
                        }
                        break;
                    }

                case UnityFieldKind.Dictionary:
                    {
                        if (_process.ReadPointer(node.Address, out ulong dictPtr) && _process.IsValidUserAddress(dictPtr))
                        {
                            node.DerefObjectAddress = dictPtr;
                            if (TryReadDictionaryHeader(dictPtr, out _, out _, out _, out int activeCount))
                            {
                                node.ArrayCount = activeCount;
                                node.CanExpand = activeCount > 0;
                                node.ValueText = $"0x{dictPtr:X} [{activeCount}]";
                            }
                            else
                            {
                                node.ArrayCount = 0;
                                node.CanExpand = false;
                                node.ValueText = $"0x{dictPtr:X} [0]";
                            }
                        }
                        else
                        {
                            node.DerefObjectAddress = 0;
                            node.ArrayCount = 0;
                            node.CanExpand = false;
                            node.ValueText = "null";
                        }
                        break;
                    }

                case UnityFieldKind.Class:
                    {
                        if (node.FieldMeta is null && !node.IsArrayElement)
                        {
                            node.DerefObjectAddress = node.Address;
                            node.CanExpand = true;
                            if (!node.IsStaticField && node.ClassMetaAddress >= 0x10000UL)
                            {
                                UnityClassInfo? rootCls = Metadata.GetClassByAddress(node.ClassMetaAddress);
                                node.IsDestroyedUnityObject = rootCls is not null &&
                                                              Metadata.IsUnityObjectClass(rootCls) &&
                                                              Metadata.ReadUnityNativeObjectPtr(node.Address) < 0x10000UL;
                            }
                            node.ValueText = $"0x{node.Address:X}";
                        }
                        else if (_process.ReadPointer(node.Address, out ulong ptr) && _process.IsValidUserAddress(ptr))
                        {
                            node.DerefObjectAddress = ptr;
                            ulong rtClsAddr = Metadata.ReadObjectClassAddress(ptr);
                            UnityClassInfo? rtCls = Metadata.GetClassByAddress(rtClsAddr);
                            if (rtCls is not null)
                            {
                                node.ClassMetaAddress = rtCls.ClassAddress;
                                node.CanExpand = true;
                                node.IsDestroyedUnityObject = Metadata.IsUnityObjectClass(rtCls) &&
                                                              Metadata.ReadUnityNativeObjectPtr(ptr) < 0x10000UL;
                                node.ValueText = $"0x{ptr:X} ({rtCls.Name})";
                            }
                            else
                            {
                                node.CanExpand = false;
                                node.IsDestroyedUnityObject = false;
                                node.ValueText = $"0x{ptr:X}";
                            }
                        }
                        else
                        {
                            node.DerefObjectAddress = 0;
                            node.CanExpand = false;
                            node.IsDestroyedUnityObject = false;
                            node.ValueText = "null";
                        }
                        break;
                    }

                default:
                    node.ValueText = $"0x{node.Address:X}";
                    break;
            }
        }

        public bool WriteNodeValue(
            UnityTreeNode node,
            string newValueText,
            MemoryEditHistory? editHistory,
            out string message)
        {
            message = string.Empty;
            if (!_process.IsAttached || !_process.IsValidUserAddress(node.Address))
            {
                message = "TARGET PROCESS NOT ATTACHED OR INVALID ADDRESS";
                return false;
            }

            if (node.VirtualKind != UnityVirtualNodeKind.None || !node.IsEditable)
            {
                message = $"FIELD '{node.DisplayLabel}' ({node.TypeLabel}) IS NOT DIRECTLY EDITABLE";
                return false;
            }

            string clean = (newValueText ?? string.Empty).Trim();
            string shownName = string.IsNullOrWhiteSpace(node.DisplayLabel) ? node.Label : node.DisplayLabel;

            if (node.Kind == UnityFieldKind.Bool)
            {
                bool targetBool;
                if (clean.Equals("flip", StringComparison.OrdinalIgnoreCase) ||
                    clean.Equals("toggle", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrEmpty(clean))
                {
                    byte[]? cur = _process.ReadBytesExact(node.Address, 1);
                    targetBool = cur is null || cur[0] == 0;
                }
                else if (clean.Equals("true", StringComparison.OrdinalIgnoreCase) || clean == "1")
                {
                    targetBool = true;
                }
                else if (clean.Equals("false", StringComparison.OrdinalIgnoreCase) || clean == "0")
                {
                    targetBool = false;
                }
                else
                {
                    message = "ENTER 0, 1, TRUE, OR FALSE FOR BOOL FIELDS";
                    return false;
                }

                double byteVal = targetBool ? 1.0 : 0.0;
                bool ok = editHistory is not null
                    ? editHistory.WriteNumberWithUndo(node.Address, ScanValueType.Byte, byteVal, shownName)
                    : _process.WriteNumber(node.Address, ScanValueType.Byte, byteVal);

                if (!ok)
                {
                    message = $"FAILED WRITING BOOL '{shownName}' AT 0x{node.Address:X}";
                    return false;
                }

                RefreshNodeValue(node);
                message = $"SET BOOL '{shownName}' = {(targetBool ? "true (1)" : "false (0)")}";
                return true;
            }

            if (!ValueCodec.TryParseDouble(clean, out double numVal))
            {
                message = $"INVALID NUMERIC VALUE '{clean}'";
                return false;
            }

            ScanValueType scanType;
            if (node.Kind == UnityFieldKind.Enum)
            {
                ResolveEnumLayout(node, out _, out int eSize);
                scanType = eSize switch
                {
                    1 => ScanValueType.Byte,
                    2 => ScanValueType.Int16,
                    8 => ScanValueType.Int64,
                    _ => ScanValueType.Int32
                };
            }
            else
            {
                scanType = node.FieldMeta?.ToScanValueType() ?? MapKindToScanType(node.Kind);
            }

            bool written = editHistory is not null
                ? editHistory.WriteNumberWithUndo(node.Address, scanType, numVal, shownName)
                : _process.WriteNumber(node.Address, scanType, numVal);

            if (!written)
            {
                message = $"FAILED WRITING '{shownName}' AT 0x{node.Address:X}";
                return false;
            }

            RefreshNodeValue(node);
            message = $"WROTE '{shownName}' = {node.ValueText} (UNDO SAVED)";
            return true;
        }

        private void ResolveEnumLayout(UnityTreeNode node, out UnityFieldKind underlyingKind, out int byteSize)
        {
            if (node.FieldMeta is not null && node.FieldMeta.EnumByteSize is 1 or 2 or 4 or 8)
            {
                underlyingKind = node.FieldMeta.EnumUnderlyingKind;
                byteSize = node.FieldMeta.EnumByteSize;
                return;
            }

            UnityClassInfo? enumCls = Metadata.GetClassByAddress(node.ClassMetaAddress)
                                      ?? Metadata.GetClassByTypeDefIndex(node.TypeDefIndex);
            if (enumCls is not null && Metadata.TryReadEnumUnderlyingInfo(enumCls, out underlyingKind, out byteSize))
                return;

            underlyingKind = UnityFieldKind.Int32;
            byteSize = 4;
        }

        private bool TryReadScalarFieldPreview(ulong addr, UnityFieldMeta fm, out string text, out bool isNonZero)
        {
            text = string.Empty;
            isNonZero = false;

            switch (fm.Kind)
            {
                case UnityFieldKind.Bool:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 1);
                        if (b is null) return false;
                        isNonZero = b[0] != 0;
                        text = isNonZero ? "1 (true)" : "0 (false)";
                        return true;
                    }
                case UnityFieldKind.Byte:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 1);
                        if (b is null) return false;
                        isNonZero = b[0] != 0;
                        text = b[0].ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.Int8:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 1);
                        if (b is null) return false;
                        sbyte v = (sbyte)b[0];
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.Int16:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 2);
                        if (b is null) return false;
                        short v = BinaryPrimitives.ReadInt16LittleEndian(b);
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.UInt16:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 2);
                        if (b is null) return false;
                        ushort v = BinaryPrimitives.ReadUInt16LittleEndian(b);
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.Int32:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 4);
                        if (b is null) return false;
                        int v = BinaryPrimitives.ReadInt32LittleEndian(b);
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.UInt32:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 4);
                        if (b is null) return false;
                        uint v = BinaryPrimitives.ReadUInt32LittleEndian(b);
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.Enum:
                    {
                        int sz = fm.EnumByteSize is 1 or 2 or 4 or 8 ? fm.EnumByteSize : 4;
                        byte[]? b = _process.ReadBytesExact(addr, sz);
                        if (b is null) return false;
                        long v = sz switch
                        {
                            1 => b[0],
                            2 => BinaryPrimitives.ReadInt16LittleEndian(b),
                            8 => BinaryPrimitives.ReadInt64LittleEndian(b),
                            _ => BinaryPrimitives.ReadInt32LittleEndian(b)
                        };
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.Int64:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 8);
                        if (b is null) return false;
                        long v = BinaryPrimitives.ReadInt64LittleEndian(b);
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.UInt64:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 8);
                        if (b is null) return false;
                        ulong v = BinaryPrimitives.ReadUInt64LittleEndian(b);
                        isNonZero = v != 0;
                        text = v.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                case UnityFieldKind.Float:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 4);
                        if (b is null) return false;
                        float f = BinaryPrimitives.ReadSingleLittleEndian(b);
                        if (!float.IsFinite(f)) return false;
                        isNonZero = MathF.Abs(f) > 0.0001f;
                        text = ValueCodec.FormatNumber(ScanValueType.Float, f);
                        return true;
                    }
                case UnityFieldKind.Double:
                    {
                        byte[]? b = _process.ReadBytesExact(addr, 8);
                        if (b is null) return false;
                        double d = BinaryPrimitives.ReadDoubleLittleEndian(b);
                        if (!double.IsFinite(d)) return false;
                        isNonZero = Math.Abs(d) > 0.0001;
                        text = ValueCodec.FormatNumber(ScanValueType.Double, d);
                        return true;
                    }
                case UnityFieldKind.String:
                    {
                        if (_process.ReadPointer(addr, out ulong strObj) && _process.IsValidUserAddress(strObj))
                        {
                            string s = ReadManagedString(strObj, 48);
                            isNonZero = s.Length > 0;
                            text = $"\"{s}\"";
                            return true;
                        }
                        text = "null";
                        return true;
                    }
                default:
                    return false;
            }
        }

        private int EstimateFieldByteSize(UnityFieldMeta f)
        {
            switch (f.Kind)
            {
                case UnityFieldKind.Bool:
                case UnityFieldKind.Byte:
                case UnityFieldKind.Int8: return 1;
                case UnityFieldKind.Char:
                case UnityFieldKind.Int16:
                case UnityFieldKind.UInt16: return 2;
                case UnityFieldKind.Int32:
                case UnityFieldKind.UInt32:
                case UnityFieldKind.Float: return 4;
                case UnityFieldKind.Enum: return f.EnumByteSize is 1 or 2 or 4 or 8 ? f.EnumByteSize : 4;
                case UnityFieldKind.Int64:
                case UnityFieldKind.UInt64:
                case UnityFieldKind.Double:
                case UnityFieldKind.IntPtr:
                case UnityFieldKind.String:
                case UnityFieldKind.Class:
                case UnityFieldKind.Array:
                case UnityFieldKind.List:
                case UnityFieldKind.Dictionary: return 8;
                case UnityFieldKind.Struct:
                    UnityClassInfo? sCls = Metadata.GetClassByAddress(f.TargetClassAddress)
                                           ?? Metadata.GetClassByTypeDefIndex(f.TargetTypeDefIndex);
                    if (sCls is not null)
                    {
                        Metadata.EnsureClassRuntimeMeta(sCls);
                        if (sCls.InstanceSize > 0x10) return sCls.InstanceSize - 0x10;
                        if (sCls.InstanceSize > 0) return sCls.InstanceSize;
                    }
                    return 0x40;
                default: return 8;
            }
        }

        private static int GetFieldAlignment(UnityFieldKind kind, int size) => kind switch
        {
            UnityFieldKind.Bool or UnityFieldKind.Byte or UnityFieldKind.Int8 => 1,
            UnityFieldKind.Char or UnityFieldKind.Int16 or UnityFieldKind.UInt16 => 2,
            UnityFieldKind.Int32 or UnityFieldKind.UInt32 or UnityFieldKind.Float => 4,
            UnityFieldKind.Enum => Math.Clamp(size, 1, 8),
            UnityFieldKind.Struct => size >= 8 ? 8 : (size >= 4 ? 4 : Math.Max(1, size)),
            _ => 8
        };

        private static int AlignUp(int value, int align)
        {
            if (align <= 1) return value;
            int rem = value % align;
            return rem == 0 ? value : value + (align - rem);
        }

        private string ReadManagedString(ulong strObjAddr, int maxChars)
        {
            byte[]? lenBytes = _process.ReadBytesExact(strObjAddr + 0x10UL, 4);
            if (lenBytes is null) return string.Empty;

            int len = BinaryPrimitives.ReadInt32LittleEndian(lenBytes);
            if (len <= 0 || len > 4096) return string.Empty;

            int toRead = Math.Min(len, maxChars);
            byte[]? raw = _process.ReadBytesExact(strObjAddr + 0x14UL, toRead * 2);
            if (raw is null) return string.Empty;

            string s = Encoding.Unicode.GetString(raw);
            return len > maxChars ? s + "..." : s;
        }

        private string FormatCommonUnityStruct(string typeName, ulong address)
        {
            if (typeName.Equals("Vector2", StringComparison.OrdinalIgnoreCase))
            {
                byte[]? b = _process.ReadBytesExact(address, 8);
                if (b is not null)
                {
                    float x = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0, 4));
                    float y = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(4, 4));
                    return $"({x:0.##}, {y:0.##})";
                }
            }
            else if (typeName.Equals("Vector3", StringComparison.OrdinalIgnoreCase))
            {
                byte[]? b = _process.ReadBytesExact(address, 12);
                if (b is not null)
                {
                    float x = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0, 4));
                    float y = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(4, 4));
                    float z = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(8, 4));
                    return $"({x:0.##}, {y:0.##}, {z:0.##})";
                }
            }
            else if (typeName.Equals("Vector4", StringComparison.OrdinalIgnoreCase) ||
                     typeName.Equals("Quaternion", StringComparison.OrdinalIgnoreCase) ||
                     typeName.Equals("Color", StringComparison.OrdinalIgnoreCase))
            {
                byte[]? b = _process.ReadBytesExact(address, 16);
                if (b is not null)
                {
                    float x = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(0, 4));
                    float y = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(4, 4));
                    float z = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(8, 4));
                    float w = BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(12, 4));
                    return $"({x:0.##}, {y:0.##}, {z:0.##}, {w:0.##})";
                }
            }

            return $"0x{address:X}";
        }

        private int InferElementStride(string typeHint, ulong arrayObjAddr, out UnityFieldKind elemKind)
        {
            if (_process.ReadPointer(arrayObjAddr + 0x20UL, out ulong firstPtr) &&
                _process.IsValidUserAddress(firstPtr) &&
                Metadata.ReadObjectClassAddress(firstPtr) >= 0x10000UL)
            {
                elemKind = UnityFieldKind.Class;
                return 8;
            }

            string t = typeHint.ToLowerInvariant();
            if (t.Contains("bool")) { elemKind = UnityFieldKind.Bool; return 1; }
            if (t.Contains("byte")) { elemKind = UnityFieldKind.Byte; return 1; }
            if (t.Contains("int16") || t.Contains("short")) { elemKind = UnityFieldKind.Int16; return 2; }
            if (t.Contains("float") || t.Contains("single")) { elemKind = UnityFieldKind.Float; return 4; }
            if (t.Contains("double")) { elemKind = UnityFieldKind.Double; return 8; }
            if (t.Contains("int64") || t.Contains("long")) { elemKind = UnityFieldKind.Int64; return 8; }
            if (t.Contains("int32") || t == "int") { elemKind = UnityFieldKind.Int32; return 4; }

            elemKind = UnityFieldKind.Class;
            return 8;
        }

        private static string InferElementTypeName(string containerType)
        {
            if (string.IsNullOrWhiteSpace(containerType)) return "Element";
            if (containerType.EndsWith("[]", StringComparison.Ordinal)) return containerType[..^2];
            int lt = containerType.IndexOf('<');
            int gt = containerType.LastIndexOf('>');
            if (lt >= 0 && gt > lt + 1) return containerType[(lt + 1)..gt];
            return "Element";
        }

        private List<ulong> ScanModulePattern(ModuleEntry mod, string patternText, int maxMatches, CancellationToken ct)
        {
            var hits = new List<ulong>();
            if (!AobScanner.TryParsePattern(patternText, out byte[] pattern, out bool[] mask))
                return hits;

            int patLen = pattern.Length;
            int anchorIdx = 0;
            while (anchorIdx < patLen && !mask[anchorIdx]) anchorIdx++;
            if (anchorIdx >= patLen) return hits;

            for (int i = 0; i < patLen; i++)
            {
                if (!mask[i]) continue;
                byte b = pattern[i];
                if (b != 0x00 && b != 0xFF && b != 0x48 && b != 0x4C && b != 0x8B && b != 0x90 && b != 0xCC)
                {
                    anchorIdx = i;
                    break;
                }
            }

            byte anchorByte = pattern[anchorIdx];
            const int chunkSize = 2 * 1024 * 1024;
            int overlap = Math.Max(0, patLen - 1);
            byte[] buf = ArrayPool<byte>.Shared.Rent(chunkSize + overlap);

            try
            {
                ulong offset = 0;
                ulong total = mod.Size;
                while (offset < total && hits.Count < maxMatches && !ct.IsCancellationRequested)
                {
                    ulong rem = total - offset;
                    int toRead = (int)Math.Min((ulong)(chunkSize + overlap), rem);
                    int advance = (int)Math.Min((ulong)chunkSize, rem);
                    ulong curBase = mod.BaseAddress + offset;

                    if (_process.ReadBytes(curBase, buf, toRead, out int read) && read >= patLen)
                    {
                        ReadOnlySpan<byte> span = buf.AsSpan(0, read);
                        int maxStart = Math.Min(advance - 1, read - patLen);
                        int pos = 0;

                        while (pos <= maxStart && hits.Count < maxMatches)
                        {
                            int rel = span.Slice(pos + anchorIdx, maxStart - pos + 1).IndexOf(anchorByte);
                            if (rel < 0) break;

                            int cand = pos + rel;
                            bool ok = true;
                            for (int j = 0; j < patLen; j++)
                            {
                                if (mask[j] && span[cand + j] != pattern[j]) { ok = false; break; }
                            }

                            if (ok) hits.Add(curBase + (ulong)cand);
                            pos = cand + 1;
                        }
                    }

                    if (advance <= 0) break;
                    offset += (ulong)advance;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buf);
            }

            return hits;
        }

        private static bool IsScalarEditableKind(UnityFieldKind kind) => kind is
            UnityFieldKind.Bool or UnityFieldKind.Byte or UnityFieldKind.Int8 or
            UnityFieldKind.Int16 or UnityFieldKind.UInt16 or
            UnityFieldKind.Int32 or UnityFieldKind.UInt32 or
            UnityFieldKind.Int64 or UnityFieldKind.UInt64 or
            UnityFieldKind.Float or UnityFieldKind.Double or UnityFieldKind.Enum;

        private static ScanValueType MapKindToScanType(UnityFieldKind kind) => kind switch
        {
            UnityFieldKind.Bool or UnityFieldKind.Byte or UnityFieldKind.Int8 => ScanValueType.Byte,
            UnityFieldKind.Int16 or UnityFieldKind.UInt16 or UnityFieldKind.Char => ScanValueType.Int16,
            UnityFieldKind.Int32 or UnityFieldKind.UInt32 or UnityFieldKind.Enum => ScanValueType.Int32,
            UnityFieldKind.Int64 or UnityFieldKind.UInt64 or UnityFieldKind.IntPtr => ScanValueType.Int64,
            UnityFieldKind.Float => ScanValueType.Float,
            UnityFieldKind.Double => ScanValueType.Double,
            _ => ScanValueType.Int32
        };

        private static int ScoreClassPriority(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return 0;
            int score = 0;
            for (int i = 0; i < HighPriorityKeywords.Length; i++)
            {
                if (name.Contains(HighPriorityKeywords[i], StringComparison.OrdinalIgnoreCase))
                    score += 3;
            }
            return score;
        }

        private static bool IsCheatRelevantFieldName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            for (int i = 0; i < CheatFieldKeywords.Length; i++)
            {
                if (name.Contains(CheatFieldKeywords[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}