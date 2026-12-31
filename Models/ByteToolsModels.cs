#nullable enable

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ByteTools_Modding_Engine.Models
{
    public enum ScanValueType
    {
        Int32,
        Float,
        Double,
        Int16,
        Int64,
        Byte,
        ScaledInt32x100,
        ScaledInt32x1000
    }

    public enum ScanCompareMode
    {
        Exact,
        Increased,
        Decreased,
        Changed,
        Unchanged,
        Between,
        UnknownInitial
    }

    public enum GameEngineType
    {
        Unknown,
        UnrealEngine4,
        UnrealEngine5,
        UnityMono,
        UnityIL2CPP,
        Godot,
        NativeCpp
    }

    public enum VerifyStatus
    {
        Unverified,
        Testing,
        VerifiedReal,
        DisplayMirror,
        Unreadable,
        LinkedSource,
        LinkedMirror,
        HighJitterHud
    }

    public enum HotkeyActionType
    {
        ToggleFreeze,
        SetValue,
        AddValue
    }

    public enum CustomTransformMode
    {
        None,
        ScaledX10,
        ScaledX100,
        ScaledX1000,
        BigEndianInt32,
        BigEndianFloat,
        LinearAxPlusB,
        XorConstant
    }

    public enum CodeWatchMode
    {
        WritesOnly,
        ReadsAndWrites
    }

    public sealed class ProcessEntry
    {
        public int Pid { get; set; }
        public string ProcessName { get; set; } = string.Empty;
        public string WindowTitle { get; set; } = string.Empty;
        public string MainModulePath { get; set; } = string.Empty;
        public bool Is64Bit { get; set; } = true;

        public override string ToString()
        {
            string arch = Is64Bit ? "x64" : "x86";
            return string.IsNullOrWhiteSpace(WindowTitle)
                ? $"{ProcessName} [{Pid}] ({arch})"
                : $"{WindowTitle} | {ProcessName} [{Pid}] ({arch})";
        }
    }

    public readonly struct MemoryRegion
    {
        public ulong BaseAddress { get; init; }
        public ulong RegionSize { get; init; }
        public uint Protect { get; init; }
        public uint Type { get; init; }
        public uint State { get; init; }
    }

    public readonly struct LiveAnchor
    {
        public string Key { get; init; }
        public ulong Address { get; init; }
        public int Priority { get; init; }
    }

    public sealed class ModuleEntry
    {
        public string Name { get; set; } = string.Empty;
        public ulong BaseAddress { get; set; }
        public uint Size { get; set; }
        public string FilePath { get; set; } = string.Empty;
        public ulong EndAddress => BaseAddress + Size;
        public override string ToString()
        {
            string sizeText = Size >= 1024 * 1024
                ? $"{Size / (1024.0 * 1024.0):0.0} MB"
                : $"{Size / 1024.0:0} KB";
            return $"{Name}  (0x{BaseAddress:X}  |  {sizeText})";
        }
    }

    public sealed class ScanHit
    {
        public ulong Address { get; set; }
        public ScanValueType ValueType { get; set; }
        public byte[] RawBytes { get; set; } = Array.Empty<byte>();
        public string DisplayValue { get; set; } = string.Empty;
        public string PreviousValue { get; set; } = string.Empty;
        public VerifyStatus VerifyStatus { get; set; } = VerifyStatus.Unverified;
        public bool IsStatic { get; set; }
        public string ModuleLabel { get; set; } = string.Empty;
        public string VerifyNote { get; set; } = string.Empty;
        public ulong LinkedSourceAddress { get; set; }
        public int LinkedMirrorCount { get; set; }
        public int RealScore { get; set; }

        [JsonIgnore]
        public string AddressHex => $"0x{Address:X}";

        [JsonIgnore]
        public string LocationDisplay => string.IsNullOrWhiteSpace(VerifyNote)
            ? (IsStatic ? ModuleLabel : "Dynamic Heap")
            : (IsStatic ? $"{ModuleLabel}  |  {VerifyNote}" : VerifyNote);
    }

    public sealed class PointerChain
    {
        public string AnchorKey { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public ulong BaseOffset { get; set; }
        public long[] Offsets { get; set; } = Array.Empty<long>();
        public int Confidence { get; set; } = 1;

        [JsonIgnore]
        public ulong ResolvedAddress { get; set; }

        [JsonIgnore]
        public string LastValidValue { get; set; } = string.Empty;

        public string FormatChain()
        {
            string root = !string.IsNullOrWhiteSpace(AnchorKey)
                ? (BaseOffset == 0 ? $"[{AnchorKey}]" : $"[{AnchorKey}]+0x{BaseOffset:X}")
                : $"{ModuleName}+0x{BaseOffset:X}";

            if (Offsets.Length == 0) return root;
            string chain = root;
            for (int i = 0; i < Offsets.Length; i++)
            {
                long off = Offsets[i];
                string sign = off >= 0 ? "+" : "-";
                chain = $"[{chain}]{sign}0x{Math.Abs(off):X}";
            }
            return chain;
        }
    }

    public sealed class AobSignature
    {
        public string ModuleName { get; set; } = string.Empty;
        public string Pattern { get; set; } = string.Empty;
        public int MatchOffset { get; set; }
        public int RipRelativeOffset { get; set; }
        public int InstructionLength { get; set; }
    }

    public sealed class CodeHookSignature
    {
        public string ModuleName { get; set; } = string.Empty;
        public ulong CodeRva { get; set; }
        public string Pattern { get; set; } = string.Empty;
        public int MatchOffset { get; set; } = 8;
        public string RegisterName { get; set; } = string.Empty;
        public long RegisterOffset { get; set; }
        public string VTableModule { get; set; } = string.Empty;
        public ulong VTableRva { get; set; }
        public long VTableOffset { get; set; }
    }

    public sealed class RootAnchorSignature
    {
        public string Name { get; set; } = "base";
        public string ModuleName { get; set; } = string.Empty;
        public ulong CodeRva { get; set; }
        public string Pattern { get; set; } = string.Empty;
        public int MatchOffset { get; set; }
        public string RegisterName { get; set; } = "RCX";
        public string VTableModule { get; set; } = string.Empty;
        public ulong VTableRva { get; set; }
        public long VTableOffset { get; set; }

        [JsonIgnore]
        public string AnchorKey => $"CAVE:{Name}";
    }

    public sealed class WatchEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Group { get; set; } = "General";
        public string Label { get; set; } = "Stat";
        public string Notes { get; set; } = string.Empty;
        public ScanValueType ValueType { get; set; } = ScanValueType.Float;
        public byte BitMask { get; set; }
        public int BitIndex { get; set; }
        [JsonIgnore]
        public bool IsBitField => BitMask != 0 && BitMask != 0xFF;
        public ulong CurrentAddress { get; set; }
        public bool Frozen { get; set; }
        public string FrozenValue { get; set; } = string.Empty;
        public string CurrentValue { get; set; } = string.Empty;
        public double? MinSanity { get; set; }
        public double? MaxSanity { get; set; }
        public string Hotkey { get; set; } = string.Empty;
        public HotkeyActionType HotkeyAction { get; set; } = HotkeyActionType.ToggleFreeze;
        public double HotkeyStep { get; set; } = 100.0;
        public string ReflectionPath { get; set; } = string.Empty;
        public string CeScript { get; set; } = string.Empty;
        public List<PointerChain> PointerChains { get; set; } = new();
        public AobSignature? AobSignature { get; set; }
        public CodeHookSignature? CodeHook { get; set; }
        public bool Verified { get; set; }
        public bool RequiresApproval { get; set; }
        public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;

        [JsonIgnore]
        public object SyncRoot { get; } = new();

        [JsonIgnore]
        public bool FreezePausedByWatchdog { get; set; }

        [JsonIgnore]
        public string AddressHex => CurrentAddress == 0 ? "UNRESOLVED" : $"0x{CurrentAddress:X}";

        [JsonIgnore]
        public bool HasAnchoredReflectionPath => IsAnchoredReflectionPath(ReflectionPath);

        [JsonIgnore]
        public bool IsPortable =>
            HasAnchoredReflectionPath ||
            PointerChains.Count > 0 ||
            (CodeHook is not null && !string.IsNullOrWhiteSpace(CodeHook.Pattern)) ||
            (AobSignature is not null && !string.IsNullOrWhiteSpace(AobSignature.Pattern));

        [JsonIgnore]
        public string PersistenceSummary
        {
            get
            {
                if (HasAnchoredReflectionPath && TryParseAnchoredReflectionPath(ReflectionPath, out string reflAnchor, out _))
                {
                    if (reflAnchor.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase))
                        return "UNITY REFLECT";
                    return "UE REFLECT";
                }
                if (PointerChains.Count > 0)
                {
                    string? anchor = PointerChains[0].AnchorKey;
                    if (!string.IsNullOrWhiteSpace(anchor))
                    {
                        if (anchor.StartsWith("UE:", StringComparison.OrdinalIgnoreCase))
                            return $"UE ANCHOR ({PointerChains.Count})";
                        if (anchor.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase))
                            return $"UNITY ANCHOR ({PointerChains.Count})";
                        if (anchor.StartsWith("CAVE:", StringComparison.OrdinalIgnoreCase))
                            return $"CAVE PTR ({PointerChains.Count})";
                        return $"ANCHOR ({PointerChains.Count})";
                    }
                    return $"PTR ({PointerChains.Count})";
                }
                if (CodeHook is not null && !string.IsNullOrWhiteSpace(CodeHook.Pattern)) return "CODE HOOK";
                if (AobSignature is not null && !string.IsNullOrWhiteSpace(AobSignature.Pattern)) return "AOB";
                if (!string.IsNullOrWhiteSpace(CeScript)) return "CE SCRIPT";
                return "DYNAMIC";
            }
        }

        public static bool IsAnchoredReflectionPath(string? path)
        {
            return TryParseAnchoredReflectionPath(path, out _, out _);
        }

        public static bool TryParseAnchoredReflectionPath(
            string? path,
            out string anchorKey,
            out List<string> segments)
        {
            anchorKey = string.Empty;
            segments = new List<string>();

            if (string.IsNullOrWhiteSpace(path)) return false;
            string s = path.Trim();
            if (!s.StartsWith('[')) return false;

            int close = s.IndexOf(']');
            if (close <= 2 || close >= s.Length - 2) return false;

            string rawAnchor = s[1..close].Trim();
            bool validAnchor =
                rawAnchor.StartsWith("UE:", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.Equals("GEngine", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.Equals("GWorld", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.Equals("GameInstance", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.Equals("LocalPlayer", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.Equals("PlayerController", StringComparison.OrdinalIgnoreCase) ||
                rawAnchor.Equals("Pawn", StringComparison.OrdinalIgnoreCase);

            if (!validAnchor) return false;

            int restStart = close + 1;
            if (s[restStart] == '.') restStart++;
            else if (s[restStart] != '[') return false;

            var parsed = new List<string>(8);
            var cur = new System.Text.StringBuilder(32);
            int bracketDepth = 0;

            for (int i = restStart; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '.' && bracketDepth == 0)
                {
                    if (cur.Length > 0)
                    {
                        parsed.Add(cur.ToString().Trim());
                        cur.Clear();
                    }
                }
                else if (c == '[' && bracketDepth == 0)
                {
                    if (cur.Length > 0)
                    {
                        parsed.Add(cur.ToString().Trim());
                        cur.Clear();
                    }
                    bracketDepth++;
                    cur.Append(c);
                }
                else if (c == ']' && bracketDepth > 0)
                {
                    bracketDepth--;
                    cur.Append(c);
                    if (bracketDepth == 0 && cur.Length > 0)
                    {
                        parsed.Add(cur.ToString().Trim());
                        cur.Clear();
                    }
                }
                else
                {
                    cur.Append(c);
                }
            }

            if (cur.Length > 0)
                parsed.Add(cur.ToString().Trim());

            if (parsed.Count == 0 || bracketDepth != 0)
                return false;

            anchorKey = rawAnchor;
            segments = parsed;
            return true;
        }
    }

    public sealed class GameCheatProfile
    {
        public string Format { get; set; } = "ByteToolsTable";
        public int FormatVersion { get; set; } = 2;
        public string GameName { get; set; } = string.Empty;
        public string ExecutableName { get; set; } = string.Empty;
        public string ExecutableHash { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string TableVersion { get; set; } = "1.0";
        public string Description { get; set; } = string.Empty;
        public GameEngineType EngineType { get; set; } = GameEngineType.Unknown;
        public DateTime LastPlayedUtc { get; set; } = DateTime.UtcNow;
        public List<RootAnchorSignature> RootAnchors { get; set; } = new();
        public List<WatchEntry> Entries { get; set; } = new();

        [JsonIgnore]
        public int PortableEntryCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Entries.Count; i++)
                    if (Entries[i].IsPortable) c++;
                return c;
            }
        }
    }

    public sealed class EngineDetectionResult
    {
        public GameEngineType EngineType { get; set; } = GameEngineType.Unknown;
        public string EngineLabel { get; set; } = "Native / Custom";
        public string PrimaryModule { get; set; } = string.Empty;
        public ulong PrimaryModuleBase { get; set; }
        public bool SupportsReflection { get; set; }
        public List<string> Hints { get; set; } = new();
    }

    public sealed class ReflectedFieldHit
    {
        public string ObjectName { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public string FieldName { get; set; } = string.Empty;
        public string FullPath => string.IsNullOrWhiteSpace(ClassName) ? FieldName : $"{ClassName}.{FieldName}";
        public ulong Address { get; set; }
        public ScanValueType ValueType { get; set; } = ScanValueType.Float;
        public string CurrentValue { get; set; } = string.Empty;
    }

    public sealed class DissectRow
    {
        public int Offset { get; set; }
        public ulong Address { get; set; }
        public string HexBytes { get; set; } = string.Empty;
        public string Int32Text { get; set; } = string.Empty;
        public string FloatText { get; set; } = string.Empty;
        public string DoubleText { get; set; } = string.Empty;
        public string PointerOrString { get; set; } = string.Empty;
        public ulong PointerTarget { get; set; }
        public bool ChangedRecently { get; set; }
        public long LastChangedTick { get; set; }
        public string HintTag { get; set; } = string.Empty;
        public ulong CompareAddress { get; set; }
        public string CompareHexBytes { get; set; } = string.Empty;
        public string CompareInt32Text { get; set; } = string.Empty;
        public string CompareFloatText { get; set; } = string.Empty;
        public string CompareDiffState { get; set; } = string.Empty;
    }

    public sealed class MemoryEditSnapshot
    {
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public string Label { get; init; } = string.Empty;
        public ulong Address { get; init; }
        public ScanValueType ValueType { get; init; }
        public byte[] OriginalBytes { get; init; } = Array.Empty<byte>();
        public byte BitMask { get; init; }
        public bool OldBitValue { get; init; }
        public string BeforeText { get; init; } = string.Empty;
        public string AfterText { get; init; } = string.Empty;
    }

    public sealed class TableImportReport
    {
        public GameCheatProfile? Profile { get; set; }
        public int ImportedEntries { get; set; }
        public int PortableEntries { get; set; }
        public int ScriptEntries { get; set; }
        public int SkippedEntries { get; set; }
        public string Summary { get; set; } = string.Empty;
        public List<string> Warnings { get; set; } = new();
    }

    public sealed class CustomTransformConfig
    {
        public CustomTransformMode Mode { get; set; } = CustomTransformMode.None;
        public double FactorA { get; set; } = 2.0;
        public double OffsetB { get; set; } = 1.0;
        public uint XorKey { get; set; }

        public bool IsActive => Mode != CustomTransformMode.None;

        public string Summary => Mode switch
        {
            CustomTransformMode.ScaledX10 => "Scaled x10 (I32)",
            CustomTransformMode.ScaledX100 => "Scaled x100 (I32)",
            CustomTransformMode.ScaledX1000 => "Scaled x1000 (I32)",
            CustomTransformMode.BigEndianInt32 => "Big-Endian I32",
            CustomTransformMode.BigEndianFloat => "Big-Endian F32",
            CustomTransformMode.LinearAxPlusB => $"Linear ({FactorA:0.##}*v + {OffsetB:0.##})",
            CustomTransformMode.XorConstant => $"XOR 0x{XorKey:X}",
            _ => "None"
        };
    }

    public sealed class CodeInspectorHit
    {
        public ulong Address { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public ulong ModuleRva { get; set; }
        public string InstructionText { get; set; } = string.Empty;
        public string RawBytesHex { get; set; } = string.Empty;
        public int InstructionLength { get; set; }
        public int HitCount { get; set; }
        public bool IsWrite { get; set; }
        public string BaseRegister { get; set; } = string.Empty;
        public long RegisterOffset { get; set; }
        public ulong LastBaseAddress { get; set; }
        public Dictionary<string, ulong> LastRegisters { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> ContextDisassembly { get; set; } = new();

        [JsonIgnore]
        public string LocationLabel => !string.IsNullOrWhiteSpace(ModuleName)
            ? $"{ModuleName}+0x{ModuleRva:X}"
            : $"0x{Address:X}";
    }

    public sealed class AppliedCodePatch
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Label { get; set; } = string.Empty;
        public ulong Address { get; set; }
        public ulong CaveBase { get; set; }
        public byte[] OriginalBytes { get; set; } = Array.Empty<byte>();
        public byte[] PatchedBytes { get; set; } = Array.Empty<byte>();
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public sealed class PointermapSummary
    {
        public string FilePath { get; set; } = string.Empty;
        public string ProcessName { get; set; } = string.Empty;
        public ulong TargetAddress { get; set; }
        public int ChainCount { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }
}