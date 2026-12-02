#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ByteTools_Modding_Engine.Engine;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Core
{
    public static class ProfileManager
    {
        private static readonly object IoLock = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string GetProfilePath(string executableName)
        {
            Directory.CreateDirectory(AppSettings.ProfilesDirectory);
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
                    }
                    catch (Exception ex)
                    {
                        ExceptionHandler.LogError(ex);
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

                    string path = GetProfilePath(profile.ExecutableName);
                    string tmp = path + ".tmp";
                    string json = JsonSerializer.Serialize(profile, JsonOptions);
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
            PointerClimber pointerClimber)
        {
            if (!process.IsAttached || profile.Entries.Count == 0) return 0;

            int resolvedCount = 0;

            for (int i = 0; i < profile.Entries.Count; i++)
            {
                WatchEntry entry = profile.Entries[i];
                lock (entry.SyncRoot)
                {
                    if (entry.PointerChains.Count > 0 || entry.AobSignature is not null || entry.CodeHook is not null)
                        entry.CurrentAddress = 0;
                    entry.FreezePausedByWatchdog = false;
                }

                if (entry.IsBitField && entry.PointerChains.Count > 0)
                {
                    bool healedBit = false;
                    for (int c = 0; c < entry.PointerChains.Count; c++)
                    {
                        if (process.ResolvePointerChain(entry.PointerChains[c], out ulong bitAddr) &&
                            process.ReadBit(bitAddr, entry.BitMask, out bool liveBit))
                        {
                            lock (entry.SyncRoot)
                            {
                                entry.CurrentAddress = bitAddr;
                                entry.CurrentValue = liveBit ? "1" : "0";
                            }
                            entry.PointerChains[c].LastValidValue = liveBit ? "1" : "0";
                            resolvedCount++;
                            healedBit = true;
                            break;
                        }
                    }
                    if (healedBit) continue;
                }

                if (entry.PointerChains.Count > 0 && pointerClimber.ResolveBestChain(entry))
                {
                    resolvedCount++;
                    continue;
                }

                if (entry.AobSignature is not null && !string.IsNullOrWhiteSpace(entry.AobSignature.Pattern))
                {
                    if (aobScanner.ResolveSignature(entry.AobSignature, out ulong aobAddr))
                    {
                        lock (entry.SyncRoot) entry.CurrentAddress = aobAddr;
                        resolvedCount++;
                    }
                }
            }

            return resolvedCount;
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
                        catch { }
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

        private static string SanitizeName(string raw)
        {
            string trimmed = raw.Trim();
            if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed[..^4];

            char[] invalid = Path.GetInvalidFileNameChars();
            string clean = string.Concat(trimmed.Where(c => !invalid.Contains(c))).Trim();
            return string.IsNullOrWhiteSpace(clean) ? "unknown_game" : clean.ToLowerInvariant();
        }
    }
}