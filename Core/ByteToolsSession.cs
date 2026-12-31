#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Engine;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Core
{
    public sealed class ByteToolsSession : IDisposable
    {
        private static readonly Regex ModOffsetExprRegex = new(
            @"^\s*(?:""(?<mod>[^""]+)""|(?<mod>[A-Za-z0-9_\-\.\s]+?\.(?:exe|dll)))\s*(?:(?<sign>[+-])\s*(?:0x)?(?<off>[0-9A-Fa-f]+))?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex BracketAnchorExprRegex = new(
            @"^\s*\[?\s*(?<sym>(?:UE:|CAVE:)?[A-Za-z_][A-Za-z0-9_]*)\s*\]?\s*(?:(?<sign>[+-])\s*(?:0x)?(?<off>[0-9A-Fa-f]+))?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex UnityAnchorExprRegex = new(
            @"^\s*\[?\s*(?<sym>UNITY:[^\]\+\-]+?)\s*\]?\s*(?:(?<sign>[+-])\s*(?:0x)?(?<off>[0-9A-Fa-f]+))?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public MemoryProcess Process { get; } = new();
        public MemoryScanner Scanner { get; }
        public ValueVerifier Verifier { get; }
        public SmartBisectSession Bisect { get; }
        public MemoryEditHistory EditHistory { get; }
        public ProcessDumper Dumper { get; }
        public StructDissector Dissector { get; }
        public AobScanner AobScanner { get; }
        public EngineDetector EngineDetector { get; }
        public PointerClimber PointerClimber { get; }
        public CodeCaveManager CaveManager { get; }
        public AutoAssemblerRunner ScriptRunner { get; }
        public CodeBreakpointTracker CodeTracker { get; }
        public UnrealAnchorResolver UnrealAnchor { get; }
        public UnrealReflectionEngine Reflection { get; }
        public UnrealSdkDumper SdkDumper { get; }
        public UnityReflectionEngine UnityReflection { get; }
        public UnityAnchorResolver UnityAnchor { get; }
        public UnitySdkDumper UnitySdkDumper { get; }
        public FreezeWatchdog Watchdog { get; }
        public HotkeyManager Hotkeys { get; }

        public EngineDetectionResult CurrentEngine { get; private set; } = new();
        public GameCheatProfile? ActiveProfile { get; private set; }
        public bool ProfileDirty { get; set; }

        public event Action<WatchEntry, string>? HotkeyTriggered;

        public ByteToolsSession()
        {
            Scanner = new MemoryScanner(Process);
            Verifier = new ValueVerifier(Process);
            Bisect = new SmartBisectSession(Process);
            EditHistory = new MemoryEditHistory(Process);
            Dumper = new ProcessDumper(Process);
            Dissector = new StructDissector(Process);
            AobScanner = new AobScanner(Process);
            EngineDetector = new EngineDetector(Process, AobScanner);
            PointerClimber = new PointerClimber(Process);
            CaveManager = new CodeCaveManager(Process, AobScanner);
            ScriptRunner = new AutoAssemblerRunner(Process, AobScanner, CaveManager);
            CodeTracker = new CodeBreakpointTracker(Process, AobScanner);
            UnrealAnchor = new UnrealAnchorResolver(Process, AobScanner);
            Reflection = new UnrealReflectionEngine(Process, AobScanner);
            SdkDumper = new UnrealSdkDumper(Process, Reflection);
            UnityReflection = new UnityReflectionEngine(Process, AobScanner);
            UnityAnchor = new UnityAnchorResolver(UnityReflection);
            UnitySdkDumper = new UnitySdkDumper(Process, UnityReflection);
            Watchdog = new FreezeWatchdog(Process, CaveManager);
            Hotkeys = new HotkeyManager();

            Process.AnchorResolver = ResolveUnifiedAnchor;
            Process.SafeCodePatcher = (addr, bytes) => CaveManager.PatchCodeSafe(addr, bytes, out _);
            PointerClimber.AnchorProvider = GetAllLiveAnchors;
            Hotkeys.EntryHotkeyPressed += OnEntryHotkeyPressed;
        }

        public void StartBackgroundServices()
        {
            SyncSettings();
            Watchdog.Start();
            Hotkeys.Start();
        }

        public void SyncSettings()
        {
            Scanner.SkipUnpagedMemory = AppSettings.Current.SkipUnpagedMemory;
            Hotkeys.Enabled = AppSettings.Current.EnableGlobalHotkeys;
        }

        public void SyncHotkeys()
        {
            Hotkeys.Enabled = AppSettings.Current.EnableGlobalHotkeys;
            Hotkeys.UpdateBindings(Watchdog.GetSnapshot());
        }

        public ulong ResolveUnifiedAnchor(string anchorKey)
        {
            if (string.IsNullOrWhiteSpace(anchorKey)) return 0UL;

            if (anchorKey.StartsWith("UE:", StringComparison.OrdinalIgnoreCase))
            {
                if (Reflection.IsReady && Reflection.TryResolveAnchor(anchorKey, out ulong reflAddr))
                    return reflAddr;
                return UnrealAnchor.TryResolveAnchor(anchorKey, out ulong ueAddr) ? ueAddr : 0UL;
            }

            if (anchorKey.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase))
            {
                if (UnityAnchor.IsReady && UnityAnchor.TryResolveAnchor(anchorKey, out ulong unityAddr))
                    return unityAddr;

                if (UnityAnchor.IsReady &&
                    !anchorKey.StartsWith("UNITY:Singleton:", StringComparison.OrdinalIgnoreCase) &&
                    !anchorKey.StartsWith("UNITY:Static:", StringComparison.OrdinalIgnoreCase) &&
                    !anchorKey.StartsWith("UNITY:GO:", StringComparison.OrdinalIgnoreCase))
                {
                    string shortSpec = anchorKey["UNITY:".Length..];
                    if (UnityAnchor.TryResolveAnchor($"UNITY:Singleton:{shortSpec}", out ulong sAddr))
                        return sAddr;
                    if (UnityAnchor.TryResolveAnchor($"UNITY:Static:{shortSpec}", out ulong stAddr))
                        return stAddr;
                }

                return 0UL;
            }

            if (anchorKey.StartsWith("CAVE:", StringComparison.OrdinalIgnoreCase))
                return CaveManager.TryReadRootAnchor(anchorKey, out ulong caveAddr) ? caveAddr : 0UL;

            return 0UL;
        }

        public bool ResolveAddressExpression(
            string input,
            out ulong resolvedAddress,
            out string anchorKey,
            out string moduleName,
            out ulong moduleOffset,
            out bool requiresPointerDeref)
        {
            resolvedAddress = 0;
            anchorKey = string.Empty;
            moduleName = string.Empty;
            moduleOffset = 0;
            requiresPointerDeref = false;

            if (!Process.IsAttached || string.IsNullOrWhiteSpace(input))
                return false;

            string trimmed = input.Trim();

            string hexCandidate = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? trimmed[2..] : trimmed;
            if (hexCandidate.Length >= 5 &&
                ulong.TryParse(hexCandidate, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong rawHex) &&
                Process.IsValidUserAddress(rawHex))
            {
                resolvedAddress = rawHex;
                return true;
            }

            Match unityMatch = UnityAnchorExprRegex.Match(trimmed);
            if (unityMatch.Success)
            {
                string rawKey = unityMatch.Groups["sym"].Value.Trim();
                ulong baseAddr = ResolveUnifiedAnchor(rawKey);
                if (Process.IsValidUserAddress(baseAddr))
                {
                    ulong off = 0;
                    if (unityMatch.Groups["off"].Success)
                        ulong.TryParse(unityMatch.Groups["off"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out off);

                    long shifted = unityMatch.Groups["sign"].Value == "-"
                        ? unchecked((long)baseAddr - (long)off)
                        : unchecked((long)baseAddr + (long)off);

                    if (shifted >= 0x10000L)
                    {
                        resolvedAddress = (ulong)shifted;
                        anchorKey = rawKey;
                        moduleOffset = off;
                        return true;
                    }
                }
            }

            bool bracketWrapped = trimmed.StartsWith('[') && trimmed.EndsWith(']');
            string unwrapped = bracketWrapped ? trimmed[1..^1].Trim() : trimmed;

            Match modMatch = ModOffsetExprRegex.Match(unwrapped);
            if (modMatch.Success)
            {
                string modStr = modMatch.Groups["mod"].Value.Trim();
                ModuleEntry? mod = Process.GetModule(modStr);
                if (mod is null)
                {
                    Process.RefreshModules();
                    mod = Process.GetModule(modStr);
                }

                if (mod is not null)
                {
                    ulong off = 0;
                    if (modMatch.Groups["off"].Success)
                        ulong.TryParse(modMatch.Groups["off"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out off);

                    ulong addr = modMatch.Groups["sign"].Value == "-"
                        ? (mod.BaseAddress > off ? mod.BaseAddress - off : 0UL)
                        : mod.BaseAddress + off;

                    if (bracketWrapped && Process.ReadPointer(addr, out ulong derefPtr) && Process.IsValidUserAddress(derefPtr))
                    {
                        resolvedAddress = derefPtr;
                        moduleName = mod.Name;
                        moduleOffset = off;
                        requiresPointerDeref = true;
                        return true;
                    }

                    if (Process.IsValidUserAddress(addr))
                    {
                        resolvedAddress = addr;
                        moduleName = mod.Name;
                        moduleOffset = off;
                        return true;
                    }
                }
            }

            Match ancMatch = BracketAnchorExprRegex.Match(trimmed);
            if (ancMatch.Success)
            {
                string sym = ancMatch.Groups["sym"].Value.Trim();
                string normalized = sym.ToUpperInvariant() switch
                {
                    "GENGINE" or "UE:GENGINE" => "UE:GEngine",
                    "GWORLD" or "UE:GWORLD" => "UE:GWorld",
                    "GAMEINSTANCE" or "UE:GAMEINSTANCE" => "UE:GameInstance",
                    "LOCALPLAYER" or "UE:LOCALPLAYER" => "UE:LocalPlayer",
                    "PLAYERCONTROLLER" or "UE:PLAYERCONTROLLER" => "UE:PlayerController",
                    "PAWN" or "CHARACTER" or "UE:PAWN" => "UE:Pawn",
                    _ => sym.StartsWith("UE:", StringComparison.OrdinalIgnoreCase) ||
                         sym.StartsWith("CAVE:", StringComparison.OrdinalIgnoreCase)
                        ? sym
                        : string.Empty
                };

                if (!string.IsNullOrEmpty(normalized))
                {
                    ulong baseAddr = ResolveUnifiedAnchor(normalized);
                    if (Process.IsValidUserAddress(baseAddr))
                    {
                        ulong off = 0;
                        if (ancMatch.Groups["off"].Success)
                            ulong.TryParse(ancMatch.Groups["off"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out off);

                        long shifted = ancMatch.Groups["sign"].Value == "-"
                            ? unchecked((long)baseAddr - (long)off)
                            : unchecked((long)baseAddr + (long)off);

                        if (shifted >= 0x10000L)
                        {
                            resolvedAddress = (ulong)shifted;
                            anchorKey = normalized;
                            moduleOffset = off;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public List<LiveAnchor> GetAllLiveAnchors()
        {
            var merged = new Dictionary<string, LiveAnchor>(StringComparer.OrdinalIgnoreCase);

            foreach (LiveAnchor a in UnrealAnchor.GetLiveAnchors())
                merged[a.Key] = a;

            foreach (LiveAnchor a in Reflection.GetLiveAnchors())
                merged[a.Key] = a;

            foreach (LiveAnchor a in UnityAnchor.GetLiveAnchors())
                merged[a.Key] = a;

            foreach (LiveAnchor a in CaveManager.GetLiveRootAnchors())
                merged[a.Key] = a;

            return merged.Values.OrderByDescending(a => a.Priority).ToList();
        }

        public async Task<(bool Ok, string Error, int Healed, int RootCaves, int LeafCaves)> AttachAsync(
            int pid,
            Action<string, int>? reportStatus = null,
            Action? onProcessAttached = null,
            bool allowShippingRedirect = false,
            CancellationToken ct = default)
        {
            if (!Process.Attach(pid, out string error, allowShippingRedirect))
                return (false, error, 0, 0, 0);

            AppSettings.Current.LastAttachedProcess = Process.ProcessName;
            AppSettings.Save();
            SyncSettings();

            Bisect.CancelAndRestore();
            EditHistory.Clear();
            Dissector.Reset();
            ScriptRunner.DisableAll();
            UnrealAnchor.Reset();
            Reflection.Reset();
            UnityAnchor.Reset();
            CurrentEngine = EngineDetector.Detect();
            Scanner.Reset();

            onProcessAttached?.Invoke();

            bool isUnreal = CurrentEngine.EngineType == GameEngineType.UnrealEngine5 ||
                            CurrentEngine.EngineType == GameEngineType.UnrealEngine4;

            bool isUnity = CurrentEngine.EngineType == GameEngineType.UnityMono ||
                           CurrentEngine.EngineType == GameEngineType.UnityIL2CPP;

            if (isUnreal && AppSettings.Current.AutoAnchorUnrealEngine)
            {
                reportStatus?.Invoke("RESOLVING UNREAL ENGINE GWORLD / LOCALPLAYER ANCHOR...", 40);
                await UnrealAnchor.DiscoverAsync(CancellationToken.None);

                ulong hintGNames = 0;
                ulong hintGObjects = 0;
                ulong hintGWorld = 0;
                try
                {
                    var globals = await EngineDetector.LocateUnrealGlobalsAsync(CancellationToken.None);
                    hintGNames = globals.GNamesAddress;
                    hintGObjects = globals.GObjectsAddress;
                }
                catch { }

                UnrealAnchor.TryResolveAnchor("UE:GWorld", out hintGWorld);

                await Reflection.InitializeAsync(hintGNames, hintGObjects, hintGWorld, reportStatus, CancellationToken.None);
            }
            else if (isUnity && AppSettings.Current.AutoAnchorUnityEngine)
            {
                reportStatus?.Invoke($"PROBING {CurrentEngine.EngineLabel.ToUpperInvariant()} METADATA & SINGLETONS...", 40);
                await UnityAnchor.DiscoverAsync(reportStatus, CancellationToken.None);
            }

            ActiveProfile = ProfileManager.LoadOrCreate(Process, CurrentEngine);
            int rootCaves = 0;
            int healed = 0;
            int leafCaves = 0;

            if (AppSettings.Current.AutoLoadProfiles)
            {
                rootCaves = InstallSavedRootAnchors(ActiveProfile);
                if (rootCaves > 0) await Task.Delay(120);

                if (ActiveProfile.Entries.Count > 0)
                {
                    healed = ProfileManager.ResolveProfileOnAttach(
                        ActiveProfile, Process, AobScanner, PointerClimber,
                        Reflection, UnityReflection, out _, out bool offsetsUpdated, ct);
                    leafCaves = InstallSavedLeafCaves(ActiveProfile);
                    Watchdog.SetEntries(ActiveProfile.Entries);
                    if (offsetsUpdated)
                        ProfileManager.Save(ActiveProfile);
                }
                else
                {
                    Watchdog.Clear();
                }
            }
            else
            {
                Watchdog.Clear();
            }

            SyncHotkeys();
            ProfileDirty = false;
            return (true, string.Empty, healed, rootCaves, leafCaves);
        }

        public void Detach()
        {
            bool wasDirty = ProfileDirty;
            Bisect.CancelAndRestore();
            EditHistory.Clear();
            Dissector.Reset();
            UnrealAnchor.Reset();
            Reflection.Reset();
            UnityAnchor.Reset();
            ScriptRunner.DisableAll();
            CaveManager.RemoveAll();
            if (wasDirty || (ActiveProfile is not null && Watchdog.GetSnapshot().Count > 0))
                SaveProfile(force: wasDirty);
            ProfileDirty = false;
            Watchdog.Clear();
            Hotkeys.UpdateBindings(Array.Empty<WatchEntry>());
            Scanner.Reset();
            Process.Detach();
            ActiveProfile = null;
            CurrentEngine = new EngineDetectionResult();
        }

        public (int RootCaves, int Healed, int LeafCaves, bool HashMismatch) LoadProfile(GameCheatProfile profile, bool mergeIntoActive = false, bool allowAutoInstallCaves = true)
        {
            bool hashMismatch = !string.IsNullOrWhiteSpace(profile.ExecutableHash) &&
                                !string.IsNullOrWhiteSpace(Process.ExecutableHash) &&
                                !profile.ExecutableHash.Equals(Process.ExecutableHash, StringComparison.OrdinalIgnoreCase);

            if (mergeIntoActive && ActiveProfile is not null)
            {
                foreach (RootAnchorSignature ra in profile.RootAnchors)
                {
                    if (!ActiveProfile.RootAnchors.Any(x => x.Name.Equals(ra.Name, StringComparison.OrdinalIgnoreCase)))
                        ActiveProfile.RootAnchors.Add(ra);
                }

                foreach (WatchEntry incoming in profile.Entries)
                {
                    incoming.Id = Guid.NewGuid().ToString("N");
                    ActiveProfile.Entries.Add(incoming);
                }
            }
            else
            {
                ScriptRunner.DisableAll();
                CaveManager.RemoveAll();
                profile.ExecutableName = Process.ProcessName;
                if (!string.IsNullOrWhiteSpace(Process.ExecutableHash))
                    profile.ExecutableHash = Process.ExecutableHash;
                profile.EngineType = CurrentEngine.EngineType;
                ActiveProfile = profile;
            }

            int rootCaves = allowAutoInstallCaves ? InstallSavedRootAnchors(ActiveProfile) : 0;
            if (rootCaves > 0) Thread.Sleep(120);

            int healed = ProfileManager.ResolveProfileOnAttach(ActiveProfile, Process, AobScanner, PointerClimber, Reflection, UnityReflection, out _, out _);
            int leafCaves = allowAutoInstallCaves ? InstallSavedLeafCaves(ActiveProfile) : 0;
            Watchdog.SetEntries(ActiveProfile.Entries);
            SyncHotkeys();

            ProfileDirty = true;
            ProfileManager.Save(ActiveProfile);

            return (rootCaves, healed, leafCaves, hashMismatch);
        }

        public void SaveProfile(bool force = false)
        {
            if (ActiveProfile is null) return;
            List<WatchEntry> current = Watchdog.GetSnapshot().ToList();
            if (!force && !ProfileDirty && current.Count == 0) return;

            ActiveProfile.Entries = current;
            if (string.IsNullOrWhiteSpace(ActiveProfile.Author) && !string.IsNullOrWhiteSpace(AppSettings.Current.DefaultAuthorName))
                ActiveProfile.Author = AppSettings.Current.DefaultAuthorName;

            ProfileManager.Save(ActiveProfile);
            ProfileDirty = false;
        }

        public (int Healed, int ReflectionHealed, bool OffsetsUpdated) HealActiveProfile()
        {
            if (!Process.IsAttached || ActiveProfile is null || ActiveProfile.Entries.Count == 0)
                return (0, 0, false);

            if (Reflection.IsReady)
                Reflection.RefreshPlayerAnchorsLive();
            if (UnityReflection.IsReady)
                UnityReflection.DiscoverSingletons(2000, CancellationToken.None);

            int healed = ProfileManager.ResolveProfileOnAttach(
                ActiveProfile, Process, AobScanner, PointerClimber,
                Reflection, UnityReflection, out int reflHealed, out bool offsetsUpdated);

            if (offsetsUpdated)
            {
                ProfileDirty = true;
                SaveProfile();
            }

            return (healed, reflHealed, offsetsUpdated);
        }

        public bool ToggleScriptEntry(WatchEntry entry, out bool nowActive, out string message)
        {
            nowActive = false;
            if (string.IsNullOrWhiteSpace(entry.CeScript))
            {
                message = "Selected entry does not contain an Auto Assembler script.";
                return false;
            }

            if (entry.RequiresApproval)
            {
                message = $"Script '{entry.Label}' requires review/approval before running.";
                return false;
            }

            bool ok = ScriptRunner.ToggleScript(entry.Id, entry.Label, entry.CeScript, out nowActive, out message);
            lock (entry.SyncRoot)
            {
                entry.Frozen = nowActive;
                entry.CurrentValue = nowActive ? "SCRIPT ON" : "SCRIPT OFF";
            }
            return ok;
        }

        public int WriteEntryValue(IEnumerable<WatchEntry> targets, double newValue)
        {
            if (!Process.IsAttached) return 0;

            int writtenCount = 0;
            foreach (WatchEntry t in targets)
            {
                ulong addr;
                ScanValueType vt;
                string label;
                bool isBit;
                byte bitMask;
                int bitIdx;
                lock (t.SyncRoot)
                {
                    addr = t.CurrentAddress;
                    vt = t.ValueType;
                    label = t.Label;
                    isBit = t.IsBitField;
                    bitMask = t.BitMask;
                    bitIdx = t.BitIndex;
                }

                if (addr < 0x10000UL) continue;

                if (isBit)
                {
                    bool targetBit = Math.Abs(newValue) > 0.0001;
                    if (EditHistory.WriteBitWithUndo(addr, bitMask, bitIdx, targetBit, label))
                    {
                        string bitTxt = targetBit ? "1" : "0";
                        lock (t.SyncRoot)
                        {
                            t.CurrentValue = bitTxt;
                            t.FrozenValue = bitTxt;
                        }
                        writtenCount++;
                    }
                    continue;
                }

                if (EditHistory.WriteNumberWithUndo(addr, vt, newValue, label))
                {
                    string formatted = ValueCodec.FormatNumber(vt, newValue);
                    lock (t.SyncRoot)
                    {
                        t.CurrentValue = formatted;
                        t.FrozenValue = formatted;
                        if (t.MaxSanity.HasValue && newValue > t.MaxSanity.Value) t.MaxSanity = newValue * 10;
                        if (t.MinSanity.HasValue && newValue < t.MinSanity.Value) t.MinSanity = newValue - 10000;
                    }
                    writtenCount++;
                }
            }

            if (writtenCount > 0)
            {
                ProfileDirty = true;
                SaveProfile();
            }

            return writtenCount;
        }

        public int InstallSavedRootAnchors(GameCheatProfile? profile)
        {
            if (profile is null || !Process.IsAttached || profile.RootAnchors.Count == 0) return 0;
            int installed = 0;
            for (int i = 0; i < profile.RootAnchors.Count; i++)
            {
                if (CaveManager.InstallRootAnchor(profile.RootAnchors[i], out _))
                    installed++;
            }
            return installed;
        }

        public int InstallSavedLeafCaves(GameCheatProfile? profile)
        {
            if (profile is null || !Process.IsAttached) return 0;
            int installed = 0;
            for (int i = 0; i < profile.Entries.Count; i++)
            {
                WatchEntry e = profile.Entries[i];
                bool hasHook;
                lock (e.SyncRoot) hasHook = !e.RequiresApproval && e.CodeHook is not null && !string.IsNullOrWhiteSpace(e.CodeHook.Pattern);
                if (hasHook && CaveManager.InstallForEntry(e, out _)) installed++;
            }
            return installed;
        }

        public (bool Ok, string Message) InstallCustomRootAnchor(string name, string moduleName, string pattern, string registerName)
        {
            if (!Process.IsAttached) return (false, "ATTACH TO A GAME FIRST");

            string cleanName = string.IsNullOrWhiteSpace(name) ? "base" : name.Trim();
            string cleanMod = string.IsNullOrWhiteSpace(moduleName) || moduleName == "[ALL MEMORY]"
                ? Process.ProcessName + ".exe"
                : moduleName.Trim();

            if (!AobScanner.TryParsePattern(pattern, out _, out _))
                return (false, "ENTER A VALID HEX AOB PATTERN FOR ROOT ANCHOR");

            var anchor = new RootAnchorSignature
            {
                Name = cleanName,
                ModuleName = cleanMod,
                Pattern = pattern.Trim(),
                RegisterName = string.IsNullOrWhiteSpace(registerName) ? "RCX" : registerName.Trim()
            };

            if (!CaveManager.InstallRootAnchor(anchor, out string msg))
                return (false, msg);

            EnsureProfileCreated();
            ActiveProfile!.RootAnchors.RemoveAll(a => a.Name.Equals(anchor.Name, StringComparison.OrdinalIgnoreCase));
            ActiveProfile.RootAnchors.Add(anchor);
            ProfileDirty = true;
            SaveProfile();

            Thread.Sleep(100);
            bool populated = CaveManager.TryReadRootAnchor(anchor.AnchorKey, out ulong livePtr);
            return (true, populated ? $"{msg}  |  CAPTURED 0x{livePtr:X}" : $"{msg}  |  WAITING FOR INSTRUCTION");
        }

        public void ClearCustomRootAnchors()
        {
            CaveManager.RemoveAllRootAnchors();
            if (ActiveProfile is not null)
            {
                ActiveProfile.RootAnchors.Clear();
                ProfileDirty = true;
                SaveProfile();
            }
        }

        public async Task<(bool Ok, string Message, List<PointerChain>? ClimbResults)> AutoPersistEntryAsync(
            WatchEntry entry,
            int maxDepth,
            int maxOffset,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (!Process.IsAttached) return (false, "ATTACH TO A GAME FIRST", null);

            bool wasFrozen;
            ulong targetAddr;
            ScanValueType valueType;
            lock (entry.SyncRoot)
            {
                if (entry.CurrentAddress < 0x10000UL)
                    return (false, "SELECT A LIVE STAT FIRST", null);

                wasFrozen = entry.Frozen;
                entry.Frozen = false;
                targetAddr = entry.CurrentAddress;
                valueType = entry.ValueType;
            }

            try
            {
                if (entry.HasAnchoredReflectionPath && ProfileManager.TryHealEntryViaReflection(entry, Reflection, UnityReflection, out bool chainChanged))
                {
                    if (chainChanged)
                    {
                        ProfileDirty = true;
                        SaveProfile();
                    }
                    return (true, $"SELF-HEALING REFLECTION VERIFIED FOR '{entry.Label}' ({entry.ReflectionPath})", null);
                }

                if (GetAllLiveAnchors().Count > 0)
                {
                    List<PointerChain> found = await PointerClimber.ClimbToStaticAsync(
                        targetAddr,
                        Math.Clamp(maxDepth, 4, 6),
                        maxOffset,
                        128,
                        progress,
                        ct);

                    if (ct.IsCancellationRequested)
                        return (false, "AUTO PERSIST CANCELED", null);

                    var anchored = found.Where(c => !string.IsNullOrWhiteSpace(c.AnchorKey)).ToList();
                    if (anchored.Count > 0)
                    {
                        CaveManager.RemoveForEntry(entry.Id);
                        lock (entry.SyncRoot)
                        {
                            entry.CodeHook = null;
                            entry.PointerChains = anchored;
                        }
                        ProfileDirty = true;
                        SaveProfile();
                        return (true, $"LOCKED '{entry.Label}' TO [{anchored[0].AnchorKey}] ({anchored.Count} CHAIN(S) - SURVIVES RESTARTS)", found);
                    }
                }

                var (hook, msg) = await CodeTracker.CaptureWriterAsync(targetAddr, valueType, 30, progress, ct);
                if (hook is not null)
                {
                    lock (entry.SyncRoot)
                    {
                        entry.CodeHook = hook;
                        entry.PointerChains.Clear();
                    }
                    bool caveOk = CaveManager.InstallForEntry(entry, out string caveMsg);
                    ProfileDirty = true;
                    SaveProfile();
                    return (true, caveOk ? $"{msg}  |  {caveMsg}" : msg, null);
                }

                return (false, msg, null);
            }
            finally
            {
                lock (entry.SyncRoot) entry.Frozen = wasFrozen;
            }
        }

        public async Task<(int Upgraded, int AlreadyPortable, int StillDynamic)> MakeTablePortableAsync(
            int maxDepth,
            int maxOffset,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (!Process.IsAttached || ActiveProfile is null)
                return (0, 0, 0);

            List<WatchEntry> entries = Watchdog.GetSnapshot().ToList();
            int already = entries.Count(e => e.IsPortable);
            var dynamicLive = entries.Where(e => !e.IsPortable && e.CurrentAddress >= 0x10000UL).ToList();
            int total = dynamicLive.Count;
            int upgraded = 0;

            if (total == 0)
            {
                progress?.Report((100, $"ALL {already} STAT(S) ALREADY PORTABLE"));
                return (0, already, entries.Count(e => !e.IsPortable));
            }

            for (int i = 0; i < total; i++)
            {
                if (ct.IsCancellationRequested) break;

                WatchEntry entry = dynamicLive[i];
                int itemIndex = i;
                double sliceStart = (itemIndex * 100.0) / total;
                double sliceSize = 100.0 / total;

                progress?.Report((
                    Math.Clamp((int)Math.Round(sliceStart), 1, 99),
                    $"MAKING PORTABLE ({itemIndex + 1}/{total}): {entry.Label}..."));

                var subProgress = new Progress<(int Percent, string Status)>(sub =>
                {
                    int overall = Math.Clamp((int)Math.Round(sliceStart + (Math.Clamp(sub.Percent, 0, 100) / 100.0) * sliceSize), 1, 99);
                    progress?.Report((overall, $"PORTABLE ({itemIndex + 1}/{total}) {entry.Label}  |  {sub.Status}"));
                });

                List<PointerChain> chains = await PointerClimber.ClimbToStaticAsync(
                    entry.CurrentAddress,
                    Math.Clamp(maxDepth, 4, 6),
                    maxOffset,
                    128,
                    subProgress,
                    ct);

                if (ct.IsCancellationRequested) break;

                if (chains.Count > 0)
                {
                    lock (entry.SyncRoot)
                    {
                        entry.PointerChains = chains;
                    }
                    upgraded++;
                }
            }

            if (upgraded > 0)
            {
                ProfileDirty = true;
                SaveProfile();
            }

            int remainingDynamic = Watchdog.GetSnapshot().Count(e => !e.IsPortable);
            progress?.Report((100, $"PORTABLE CHECK DONE  |  UPGRADED: {upgraded}, PORTABLE: {already + upgraded}, DYNAMIC: {remainingDynamic}"));
            return (upgraded, already, remainingDynamic);
        }

        private void OnEntryHotkeyPressed(string entryId)
        {
            if (!Process.IsAttached) return;

            WatchEntry? entry = Watchdog.GetSnapshot().FirstOrDefault(e => e.Id == entryId);
            if (entry is null) return;

            string actionDesc;
            bool beepHigh = true;

            if (!string.IsNullOrWhiteSpace(entry.CeScript) && entry.CurrentAddress < 0x10000UL)
            {
                if (!ToggleScriptEntry(entry, out bool nowActive, out string msg))
                    return;
                beepHigh = nowActive;
                actionDesc = $"HOTKEY [{entry.Hotkey}] {msg}";
            }
            else if (entry.IsBitField && entry.HotkeyAction != HotkeyActionType.ToggleFreeze)
            {
                bool curBit = false;
                if (entry.CurrentAddress >= 0x10000UL)
                    Process.ReadBit(entry.CurrentAddress, entry.BitMask, out curBit);

                bool nextBit = entry.HotkeyAction == HotkeyActionType.SetValue
                    ? (entry.FrozenValue is "1" or "true" or "True")
                    : !curBit;

                if (WriteEntryValue(new[] { entry }, nextBit ? 1 : 0) == 0) return;
                beepHigh = nextBit;
                actionDesc = $"HOTKEY [{entry.Hotkey}] SET BIT '{entry.Label}' = {(nextBit ? 1 : 0)}";
            }
            else
            {
                switch (entry.HotkeyAction)
                {
                    case HotkeyActionType.SetValue:
                        {
                            string targetTxt = !string.IsNullOrWhiteSpace(entry.FrozenValue) ? entry.FrozenValue : entry.CurrentValue;
                            if (!ValueCodec.TryParseDouble(targetTxt, out double targetVal)) return;
                            if (WriteEntryValue(new[] { entry }, targetVal) == 0) return;
                            actionDesc = $"HOTKEY [{entry.Hotkey}] SET '{entry.Label}' = {targetTxt}";
                            break;
                        }

                    case HotkeyActionType.AddValue:
                        {
                            double step = Math.Abs(entry.HotkeyStep) > 0.0001 ? entry.HotkeyStep : 100.0;
                            double cur = 0;
                            lock (entry.SyncRoot)
                            {
                                if (entry.CurrentAddress >= 0x10000UL)
                                    Process.ReadValue(entry.CurrentAddress, entry.ValueType, out cur, out _);
                            }
                            double next = cur + step;
                            if (WriteEntryValue(new[] { entry }, next) == 0) return;
                            actionDesc = $"HOTKEY [{entry.Hotkey}] ADDED +{step:0.##} TO '{entry.Label}' ({ValueCodec.FormatNumber(entry.ValueType, next)})";
                            break;
                        }

                    default:
                        {
                            bool nowFrozen;
                            lock (entry.SyncRoot)
                            {
                                nowFrozen = !entry.Frozen;
                                entry.Frozen = nowFrozen;
                                if (nowFrozen && string.IsNullOrWhiteSpace(entry.FrozenValue) &&
                                    (entry.IsBitField || ValueCodec.TryParseDouble(entry.CurrentValue, out _)))
                                {
                                    entry.FrozenValue = entry.CurrentValue;
                                }
                            }
                            ProfileDirty = true;
                            SaveProfile();
                            beepHigh = nowFrozen;
                            actionDesc = nowFrozen
                                ? $"HOTKEY [{entry.Hotkey}] FROZE '{entry.Label}'"
                                : $"HOTKEY [{entry.Hotkey}] UNFROZE '{entry.Label}'";
                            break;
                        }
                }
            }

            if (AppSettings.Current.HotkeyAudioFeedback)
            {
                int freq = beepHigh ? 920 : 540;
                _ = Task.Run(() =>
                {
                    try { Console.Beep(freq, 55); } catch { }
                });
            }

            HotkeyTriggered?.Invoke(entry, actionDesc);
        }

        public void EnsureProfileCreated()
        {
            ActiveProfile ??= ProfileManager.LoadOrCreate(Process, CurrentEngine);
        }

        public void Dispose()
        {
            Hotkeys.EntryHotkeyPressed -= OnEntryHotkeyPressed;
            Hotkeys.Dispose();
            Bisect.Dispose();
            Watchdog.Stop();
            ScriptRunner.Dispose();
            CaveManager.RemoveAll();
            Scanner.Dispose();
            SaveProfile();
            Watchdog.Dispose();
            Process.Dispose();
        }
    }
}