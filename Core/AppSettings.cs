#nullable enable

using System;
using System.IO;
using System.Text.Json;
using ByteTools_Modding_Engine.Helpers;

namespace ByteTools_Modding_Engine.Core
{
    public sealed class ByteToolsSettings
    {
        public int FreezeIntervalMs { get; set; } = 50;
        public bool SafeFreezeBounds { get; set; } = true;
        public bool AutoVerifyCandidates { get; set; } = true;
        public bool AutoClimbPointers { get; set; } = false;
        public bool AutoAnchorUnrealEngine { get; set; } = true;
        public bool AutoAnchorUnityEngine { get; set; } = true;
        public bool ScanMappedMemory { get; set; } = false;
        public bool SkipUnpagedMemory { get; set; } = false;
        public bool EnableVehDebugger { get; set; } = false;
        public int MaxScanThreads { get; set; } = Math.Clamp(Environment.ProcessorCount / 3, 2, 4);
        public int MaxPointerDepth { get; set; } = 6;
        public int MaxPointerOffset { get; set; } = 0x1000;
        public int ScanChunkSizeMB { get; set; } = 4;
        public bool EasyModeDefault { get; set; } = true;
        public bool ProModeEnabled { get; set; } = true;
        public bool EnableGlobalHotkeys { get; set; } = true;
        public bool HotkeyAudioFeedback { get; set; } = true;
        public string DefaultAuthorName { get; set; } = string.Empty;
        public bool CheckForUpdates { get; set; } = true;
        public bool AutoLoadProfiles { get; set; } = true;
        public string LastAttachedProcess { get; set; } = string.Empty;

        public string OverlayToggleHotkey { get; set; } = "Insert";
        public int OverlayOpacityPercent { get; set; } = 90;
        public bool OverlayOpacityExpanded { get; set; } = true;

        public string ScanHotkeyUnknownInitial { get; set; } = "Ctrl+Num0";
        public string ScanHotkeyIncreased { get; set; } = "Ctrl+Num+";
        public string ScanHotkeyDecreased { get; set; } = "Ctrl+Num-";
        public string ScanHotkeyChanged { get; set; } = "Ctrl+Num*";
        public string ScanHotkeyUnchanged { get; set; } = "Ctrl+Num/";
        public string ScanHotkeyReset { get; set; } = "Ctrl+Delete";
    }

    public static class AppSettings
    {
        private static readonly object FileLock = new();

        public static string DataDirectory { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ByteTools");

        public static string SettingsFilePath { get; } = Path.Combine(DataDirectory, "settings.json");
        public static string ProfilesDirectory { get; } = Path.Combine(DataDirectory, "Profiles");
        public static string TablesDirectory { get; } = Path.Combine(DataDirectory, "Tables");
        public static string DumpsDirectory { get; } = Path.Combine(DataDirectory, "Dumps");
        public static string PointermapsDirectory { get; } = Path.Combine(DataDirectory, "Pointermaps");

        public static ByteToolsSettings Current { get; private set; } = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static void Load()
        {
            lock (FileLock)
            {
                try
                {
                    EnsureDirectories();

                    if (File.Exists(SettingsFilePath))
                    {
                        string json = File.ReadAllText(SettingsFilePath);
                        Current = JsonSerializer.Deserialize<ByteToolsSettings>(json, JsonOptions) ?? new ByteToolsSettings();
                        ClampSettings();
                    }
                    else
                    {
                        Current = new ByteToolsSettings();
                        SaveUnlocked();
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    Current = new ByteToolsSettings();
                }
            }
        }

        public static void Save()
        {
            lock (FileLock)
            {
                SaveUnlocked();
            }
        }

        private static void SaveUnlocked()
        {
            try
            {
                ClampSettings();
                EnsureDirectories();

                string json = JsonSerializer.Serialize(Current, JsonOptions);
                string tmp = SettingsFilePath + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, SettingsFilePath, overwrite: true);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
            }
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(DataDirectory);
            Directory.CreateDirectory(ProfilesDirectory);
            Directory.CreateDirectory(TablesDirectory);
            Directory.CreateDirectory(DumpsDirectory);
            Directory.CreateDirectory(PointermapsDirectory);
        }

        private static void ClampSettings()
        {
            Current.FreezeIntervalMs = Math.Clamp(Current.FreezeIntervalMs, 15, 1000);
            Current.MaxPointerDepth = Math.Clamp(Current.MaxPointerDepth, 1, 8);
            Current.MaxPointerOffset = Math.Clamp(Current.MaxPointerOffset, 0x100, 0x8000);
            Current.ScanChunkSizeMB = Math.Clamp(Current.ScanChunkSizeMB, 2, 16);
            Current.MaxScanThreads = Math.Clamp(Current.MaxScanThreads, 1, Math.Max(2, Environment.ProcessorCount / 2));
            Current.OverlayOpacityPercent = Math.Clamp(Current.OverlayOpacityPercent, 30, 100);
            Current.DefaultAuthorName ??= string.Empty;
            Current.LastAttachedProcess ??= string.Empty;
            Current.OverlayToggleHotkey ??= "Insert";
            Current.ScanHotkeyUnknownInitial ??= string.Empty;
            Current.ScanHotkeyIncreased ??= string.Empty;
            Current.ScanHotkeyDecreased ??= string.Empty;
            Current.ScanHotkeyChanged ??= string.Empty;
            Current.ScanHotkeyUnchanged ??= string.Empty;
            Current.ScanHotkeyReset ??= string.Empty;
        }
    }
}