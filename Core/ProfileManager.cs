#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using ByteTools_Modding_Engine.Engine;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Core
{
    public static class ProfileManager
    {
        private static readonly object IoLock = new();
        private const long MaxProfileBytes = 50L * 1024 * 1024;
        private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string GetProfilePath(string executableName)
        {
            string safe = SanitizeName(executableName);
            return Path.Combine(AppSettings.ProfilesDirectory, $"{safe}.json");
        }

        public static GameCheatProfile LoadOrCreate(MemoryProcess process, EngineDetectionResult engine)
        {
            string exeName = process.ProcessName;
            string[] candidates = BuildProfileNameCandidates(exeName);

            lock (IoLock)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    string path = GetProfilePath(candidates[i]);
                    if (!File.Exists(path)) continue;

                    try
                    {
                        if (new FileInfo(path).Length > MaxProfileBytes)
                            throw new InvalidDataException($"Profile exceeds {MaxProfileBytes / (1024 * 1024)} MB limit.");

                        string json = File.ReadAllText(path);
                        GameCheatProfile? loaded = JsonSerializer.Deserialize<GameCheatProfile>(json, JsonOptions);
                        if (loaded is not null)
                        {
                            loaded.ExecutableName = exeName;
                            if (!string.IsNullOrWhiteSpace(process.ExecutableHash))
                                loaded.ExecutableHash = process.ExecutableHash;
                            loaded.EngineType = engine.EngineType;
                            loaded.LastPlayedUtc = DateTime.UtcNow;
                            loaded.RootAnchors ??= new List<RootAnchorSignature>();
                            loaded.Entries ??= new List<WatchEntry>();
                            NormalizeEntries(loaded.Entries);
                            return loaded;
                        }

                        BackupCorruptProfile(path);
                    }
                    catch (Exception ex)
                    {
                        ExceptionHandler.LogError(ex);
                        BackupCorruptProfile(path);
                    }
                }
            }

            string gameTitle = !string.IsNullOrWhiteSpace(process.WindowTitle)
                ? process.WindowTitle
                : exeName;

            return new GameCheatProfile
            {
                Format = "ByteToolsTable",
                FormatVersion = 2,
                GameName = gameTitle,
                ExecutableName = exeName,
                ExecutableHash = process.ExecutableHash,
                EngineType = engine.EngineType,
                LastPlayedUtc = DateTime.UtcNow,
                RootAnchors = new List<RootAnchorSignature>(),
                Entries = new List<WatchEntry>()
            };
        }

        private static string[] BuildProfileNameCandidates(string exeName)
        {
            var list = new List<string> { exeName };
            const string win64 = "-Win64-Shipping";
            const string winGdk = "-WinGDK-Shipping";

            if (exeName.EndsWith(win64, StringComparison.OrdinalIgnoreCase))
                list.Add(exeName[..^win64.Length]);
            else if (exeName.EndsWith(winGdk, StringComparison.OrdinalIgnoreCase))
                list.Add(exeName[..^winGdk.Length]);
            else
            {
                list.Add(exeName + win64);
                list.Add(exeName + winGdk);
            }

            return list.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static void Save(GameCheatProfile profile)
        {
            if (string.IsNullOrWhiteSpace(profile.ExecutableName)) return;

            lock (IoLock)
            {
                try
                {
                    Directory.CreateDirectory(AppSettings.ProfilesDirectory);
                    profile.Format = "ByteToolsTable";
                    profile.FormatVersion = 2;
                    profile.LastPlayedUtc = DateTime.UtcNow;
                    profile.RootAnchors ??= new List<RootAnchorSignature>();
                    profile.Entries ??= new List<WatchEntry>();
                    NormalizeEntries(profile.Entries);

                    GameCheatProfile snapshot = SnapshotProfile(profile);
                    string path = GetProfilePath(snapshot.ExecutableName);
                    string tmp = path + ".tmp";
                    string json = JsonSerializer.Serialize(snapshot, JsonOptions);
                    File.WriteAllText(tmp, json);
                    File.Move(tmp, path, overwrite: true);
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }
        }

        public static int ResolveProfileOnAttach(
            GameCheatProfile profile,
            MemoryProcess process,
            AobScanner aobScanner,
            PointerClimber pointerClimber,
            UnrealReflectionEngine? ueReflection = null,
            UnityReflectionEngine? unityReflection = null)
        {
            return ResolveProfileOnAttach(
                profile, process, aobScanner, pointerClimber,
                ueReflection, unityReflection, out _, out _);
        }

        public static int ResolveProfileOnAttach(
            GameCheatProfile profile,
            MemoryProcess process,
            AobScanner aobScanner,
            PointerClimber pointerClimber,
            UnrealReflectionEngine? ueReflection,
            UnityReflectionEngine? unityReflection,
            out int reflectionHealedCount,
            out bool anyOffsetsUpdated,
            CancellationToken ct = default)
        {
            reflectionHealedCount = 0;
            anyOffsetsUpdated = false;
            if (!process.IsAttached || profile.Entries.Count == 0) return 0;

            int resolvedCount = 0;

            for (int i = 0; i < profile.Entries.Count && !ct.IsCancellationRequested; i++)
            {
                WatchEntry entry = profile.Entries[i];
                bool hasReflection;
                bool isBitField;
                byte bitMask;
                List<PointerChain> chainsCopy;
                AobSignature? aobSig;

                lock (entry.SyncRoot)
                {
                    hasReflection = entry.HasAnchoredReflectionPath;
                    isBitField = entry.IsBitField;
                    bitMask = entry.BitMask;
                    chainsCopy = entry.PointerChains.Count > 0
                        ? new List<PointerChain>(entry.PointerChains)
                        : new List<PointerChain>();
                    aobSig = entry.AobSignature;
                    bool hasHook = entry.CodeHook is not null && !string.IsNullOrWhiteSpace(entry.CodeHook.Pattern);
                    bool hasAob = aobSig is not null && !string.IsNullOrWhiteSpace(aobSig.Pattern);
                    bool isPortable = hasReflection || chainsCopy.Count > 0 || hasAob || hasHook;

                    entry.CurrentAddress = 0;
                    entry.FreezePausedByWatchdog = false;
                    if (!isPortable)
                        entry.Frozen = false;
                }

                if (hasReflection &&
                    TryHealEntryViaReflection(entry, ueReflection, unityReflection, out bool chainChanged))
                {
                    resolvedCount++;
                    reflectionHealedCount++;
                    if (chainChanged) anyOffsetsUpdated = true;
                    continue;
                }

                if (isBitField && chainsCopy.Count > 0)
                {
                    bool healedBit = false;
                    for (int c = 0; c < chainsCopy.Count; c++)
                    {
                        PointerChain chain = chainsCopy[c];
                        if (process.ResolvePointerChain(chain, out ulong bitAddr) &&
                            process.ReadBit(bitAddr, bitMask, out bool liveBit))
                        {
                            lock (entry.SyncRoot)
                            {
                                entry.CurrentAddress = bitAddr;
                                entry.CurrentValue = liveBit ? "1" : "0";
                                chain.LastValidValue = entry.CurrentValue;
                            }
                            resolvedCount++;
                            healedBit = true;
                            break;
                        }
                    }
                    if (healedBit) continue;
                }

                if (chainsCopy.Count > 0 && pointerClimber.ResolveBestChain(entry))
                {
                    resolvedCount++;
                    continue;
                }

                if (aobSig is not null && !string.IsNullOrWhiteSpace(aobSig.Pattern))
                {
                    if (aobScanner.ResolveSignature(aobSig, out ulong aobAddr, ct))
                    {
                        lock (entry.SyncRoot) entry.CurrentAddress = aobAddr;
                        resolvedCount++;
                    }
                }
            }

            return resolvedCount;
        }

        public static bool TryHealEntryViaReflection(
            WatchEntry entry,
            UnrealReflectionEngine? ueReflection,
            UnityReflectionEngine? unityReflection,
            out bool chainUpdated)
        {
            chainUpdated = false;
            if (!WatchEntry.TryParseAnchoredReflectionPath(entry.ReflectionPath, out string anchorKey, out _))
                return false;

            if (anchorKey.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase))
            {
                if (unityReflection is null || !unityReflection.IsReady)
                    return false;

                if (!unityReflection.TryResolveReflectionPath(
                    entry.ReflectionPath,
                    out ulong addr,
                    out UnityTreeNode? node,
                    out PointerChain? rebuiltChain))
                    return false;

                lock (entry.SyncRoot)
                {
                    entry.CurrentAddress = addr;
                    entry.FreezePausedByWatchdog = false;
                    if (node is not null)
                    {
                        entry.CurrentValue = node.Kind == UnityFieldKind.Bool
                            ? (node.ValueText.StartsWith("1", StringComparison.Ordinal) ? "1" : "0")
                            : node.ValueText;
                        if (rebuiltChain is not null)
                            rebuiltChain.LastValidValue = entry.CurrentValue;
                    }
                    if (rebuiltChain is not null)
                        chainUpdated = UpsertSelfHealedChain(entry, rebuiltChain);
                }
                return true;
            }

            if (ueReflection is null || !ueReflection.IsReady)
                return false;

            if (!ueReflection.TryResolveReflectionPath(
                entry.ReflectionPath,
                out ulong ueAddr,
                out UnrealTreeNode? ueNode,
                out PointerChain? ueChain))
                return false;

            lock (entry.SyncRoot)
            {
                entry.CurrentAddress = ueAddr;
                entry.FreezePausedByWatchdog = false;

                if (ueNode is not null)
                {
                    if (ueNode.IsPackedBit)
                    {
                        if (entry.BitMask != ueNode.BitMask || entry.BitIndex != ueNode.BitIndex)
                            chainUpdated = true;
                        entry.BitMask = ueNode.BitMask;
                        entry.BitIndex = ueNode.BitIndex;
                        entry.ValueType = ScanValueType.Byte;
                    }
                    else if (ueNode.Kind == UnrealPropertyKind.Bool)
                    {
                        entry.BitMask = 0;
                        entry.BitIndex = 0;
                    }

                    entry.CurrentValue = ueNode.Kind == UnrealPropertyKind.Bool
                        ? (ueNode.ValueText.StartsWith("1", StringComparison.Ordinal) ? "1" : "0")
                        : ueNode.ValueText;
                    if (ueChain is not null)
                        ueChain.LastValidValue = entry.CurrentValue;
                }

                if (ueChain is not null)
                    chainUpdated |= UpsertSelfHealedChain(entry, ueChain);
            }
            return true;
        }

        private static bool UpsertSelfHealedChain(WatchEntry entry, PointerChain fresh)
        {
            if (entry.PointerChains.Count > 0)
            {
                PointerChain cur = entry.PointerChains[0];
                bool identical =
                    string.Equals(cur.AnchorKey, fresh.AnchorKey, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(cur.ModuleName, fresh.ModuleName, StringComparison.OrdinalIgnoreCase) &&
                    cur.BaseOffset == fresh.BaseOffset &&
                    cur.Offsets.Length == fresh.Offsets.Length &&
                    cur.Offsets.SequenceEqual(fresh.Offsets);

                if (identical)
                {
                    cur.ResolvedAddress = fresh.ResolvedAddress;
                    cur.LastValidValue = fresh.LastValidValue;
                    return false;
                }

                if (!string.IsNullOrWhiteSpace(fresh.AnchorKey))
                {
                    entry.PointerChains.RemoveAll(c =>
                        string.Equals(c.AnchorKey, fresh.AnchorKey, StringComparison.OrdinalIgnoreCase));
                }
            }

            entry.PointerChains.Insert(0, fresh);
            return true;
        }

        public static List<GameCheatProfile> LoadAllProfiles()
        {
            var profiles = new List<GameCheatProfile>();
            lock (IoLock)
            {
                try
                {
                    Directory.CreateDirectory(AppSettings.ProfilesDirectory);
                    foreach (string file in Directory.EnumerateFiles(AppSettings.ProfilesDirectory, "*.json"))
                    {
                        try
                        {
                            if (new FileInfo(file).Length > MaxProfileBytes) continue;
                            string json = File.ReadAllText(file);
                            GameCheatProfile? p = JsonSerializer.Deserialize<GameCheatProfile>(json, JsonOptions);
                            if (p is not null)
                            {
                                p.RootAnchors ??= new List<RootAnchorSignature>();
                                p.Entries ??= new List<WatchEntry>();
                                NormalizeEntries(p.Entries);
                                profiles.Add(p);
                            }
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            return profiles.OrderByDescending(p => p.LastPlayedUtc).ToList();
        }

        public static bool DeleteProfile(string executableName)
        {
            lock (IoLock)
            {
                try
                {
                    string path = GetProfilePath(executableName);
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
                return false;
            }
        }

        public static bool ExportProfile(GameCheatProfile profile, string destinationPath, string? author = null, bool portableOnly = false)
        {
            lock (IoLock)
            {
                try
                {
                    string ext = Path.GetExtension(destinationPath).ToLowerInvariant();
                    if (ext == ".ct")
                        return CheatTableConverter.ExportCheatEngineCt(profile, destinationPath);

                    return CheatTableConverter.ExportBvt(profile, destinationPath, author, null, portableOnly);
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    return false;
                }
            }
        }

        public static TableImportReport ImportTable(string sourcePath, string? attachedProcessName = null, bool saveToVault = true)
        {
            TableImportReport report = CheatTableConverter.ImportAnyTable(sourcePath, attachedProcessName);
            if (report.Profile is not null && saveToVault && !string.IsNullOrWhiteSpace(report.Profile.ExecutableName))
            {
                Save(report.Profile);
            }
            return report;
        }

        public static GameCheatProfile? ImportProfile(string sourcePath)
        {
            TableImportReport report = ImportTable(sourcePath, null, saveToVault: true);
            return report.Profile;
        }

        private static void NormalizeEntries(List<WatchEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                WatchEntry e = entries[i];
                if (string.IsNullOrWhiteSpace(e.Id)) e.Id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(e.Group)) e.Group = "General";
                e.PointerChains ??= new List<PointerChain>();
            }
        }

        private static void BackupCorruptProfile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string bak = $"{path}.corrupt.{DateTime.UtcNow:yyyyMMddHHmmss}.bak";
                File.Move(path, bak, overwrite: true);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
            }
        }

        private static GameCheatProfile SnapshotProfile(GameCheatProfile profile)
        {
            var copy = new GameCheatProfile
            {
                Format = profile.Format,
                FormatVersion = profile.FormatVersion,
                GameName = profile.GameName,
                ExecutableName = profile.ExecutableName,
                ExecutableHash = profile.ExecutableHash,
                Author = profile.Author,
                TableVersion = profile.TableVersion,
                Description = profile.Description,
                EngineType = profile.EngineType,
                LastPlayedUtc = profile.LastPlayedUtc,
                RootAnchors = new List<RootAnchorSignature>(profile.RootAnchors),
                Entries = new List<WatchEntry>(profile.Entries.Count)
            };

            for (int i = 0; i < profile.Entries.Count; i++)
            {
                WatchEntry e = profile.Entries[i];
                lock (e.SyncRoot)
                {
                    copy.Entries.Add(new WatchEntry
                    {
                        Id = e.Id,
                        Group = e.Group,
                        Label = e.Label,
                        Notes = e.Notes,
                        ValueType = e.ValueType,
                        BitMask = e.BitMask,
                        BitIndex = e.BitIndex,
                        CurrentAddress = e.CurrentAddress,
                        Frozen = e.Frozen,
                        FrozenValue = e.FrozenValue,
                        CurrentValue = e.CurrentValue,
                        MinSanity = e.MinSanity,
                        MaxSanity = e.MaxSanity,
                        Hotkey = e.Hotkey,
                        HotkeyAction = e.HotkeyAction,
                        HotkeyStep = e.HotkeyStep,
                        ReflectionPath = e.ReflectionPath,
                        CeScript = e.CeScript,
                        PointerChains = new List<PointerChain>(e.PointerChains),
                        AobSignature = e.AobSignature,
                        CodeHook = e.CodeHook,
                        Verified = e.Verified,
                        RequiresApproval = e.RequiresApproval,
                        LastUpdatedUtc = e.LastUpdatedUtc
                    });
                }
            }

            return copy;
        }

        private static string SanitizeName(string raw)
        {
            string trimmed = raw.Trim();
            if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed[..^4];

            char[] invalid = Path.GetInvalidFileNameChars();
            string clean = string.Concat(trimmed.Where(c => !invalid.Contains(c))).Trim().TrimEnd('.');
            if (string.IsNullOrWhiteSpace(clean)) return "unknown_game";
            if (ReservedDeviceNames.Contains(clean)) clean = "_" + clean;
            return clean.ToLowerInvariant();
        }
    }
}