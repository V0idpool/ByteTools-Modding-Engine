#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Core
{
    public static class CheatTableConverter
    {
        private const long MaxTableFileBytes = 50L * 1024 * 1024;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private static readonly Regex ModOffsetRegex = new(
            @"^\s*(?:""(?<mod>[^""]+)""|(?<mod>[A-Za-z0-9_\-\.\s]+?\.(?:exe|dll)))\s*(?<sign>[+-])\s*(?:0x)?(?<off>[0-9A-Fa-f]+)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ModOnlyRegex = new(
            @"^\s*(?:""(?<mod>[^""]+)""|(?<mod>[A-Za-z0-9_\-\.\s]+?\.(?:exe|dll)))\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex AnchorAddressRegex = new(
            @"^\s*\[?\s*(?<sym>(?:UE:|CAVE:)?[A-Za-z_][A-Za-z0-9_]*)\s*\]?\s*(?:(?<sign>[+-])\s*(?:0x)?(?<off>[0-9A-Fa-f]+))?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex AobScanModuleRegex = new(
            @"aobscanmodule\s*\(\s*[^,]+,\s*(?:""(?<mod>[^""]+)""|(?<mod>[^,\s]+))\s*,\s*(?<pat>[0-9A-Fa-f\?\*\s]+)\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex AobScanRegex = new(
            @"aobscan\s*\(\s*[^,]+,\s*(?<pat>[0-9A-Fa-f\?\*\s]+)\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static GameCheatProfile CreateShareableClone(
            GameCheatProfile source,
            string? authorOverride = null,
            string? descriptionOverride = null,
            bool portableOnly = false)
        {
            var clone = new GameCheatProfile
            {
                Format = "ByteToolsTable",
                FormatVersion = 2,
                GameName = source.GameName,
                ExecutableName = source.ExecutableName,
                ExecutableHash = source.ExecutableHash,
                Author = !string.IsNullOrWhiteSpace(authorOverride) ? authorOverride.Trim() : source.Author,
                TableVersion = string.IsNullOrWhiteSpace(source.TableVersion) ? "1.0" : source.TableVersion,
                Description = !string.IsNullOrWhiteSpace(descriptionOverride) ? descriptionOverride.Trim() : source.Description,
                EngineType = source.EngineType,
                LastPlayedUtc = DateTime.UtcNow,
                RootAnchors = source.RootAnchors.Select(a => new RootAnchorSignature
                {
                    Name = a.Name,
                    ModuleName = a.ModuleName,
                    CodeRva = a.CodeRva,
                    Pattern = a.Pattern,
                    MatchOffset = a.MatchOffset,
                    RegisterName = a.RegisterName,
                    VTableModule = a.VTableModule,
                    VTableRva = a.VTableRva,
                    VTableOffset = a.VTableOffset
                }).ToList(),
                Entries = new List<WatchEntry>()
            };

            for (int i = 0; i < source.Entries.Count; i++)
            {
                WatchEntry e = source.Entries[i];
                if (portableOnly && !e.IsPortable) continue;

                clone.Entries.Add(new WatchEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Group = string.IsNullOrWhiteSpace(e.Group) ? "General" : e.Group,
                    Label = e.Label,
                    Notes = e.Notes,
                    ValueType = e.ValueType,
                    BitMask = e.BitMask,
                    BitIndex = e.BitIndex,
                    CurrentAddress = 0,
                    Frozen = false,
                    FrozenValue = e.FrozenValue,
                    CurrentValue = string.Empty,
                    MinSanity = e.MinSanity,
                    MaxSanity = e.MaxSanity,
                    Hotkey = e.Hotkey,
                    HotkeyAction = e.HotkeyAction,
                    HotkeyStep = e.HotkeyStep,
                    ReflectionPath = e.ReflectionPath,
                    CeScript = e.CeScript,
                    Verified = e.Verified,
                    PointerChains = e.PointerChains.Select(c => new PointerChain
                    {
                        AnchorKey = c.AnchorKey,
                        ModuleName = c.ModuleName,
                        BaseOffset = c.BaseOffset,
                        Offsets = c.Offsets.ToArray(),
                        Confidence = c.Confidence
                    }).ToList(),
                    AobSignature = e.AobSignature is null ? null : new AobSignature
                    {
                        ModuleName = e.AobSignature.ModuleName,
                        Pattern = e.AobSignature.Pattern,
                        MatchOffset = e.AobSignature.MatchOffset,
                        RipRelativeOffset = e.AobSignature.RipRelativeOffset,
                        InstructionLength = e.AobSignature.InstructionLength
                    },
                    CodeHook = e.CodeHook is null ? null : new CodeHookSignature
                    {
                        ModuleName = e.CodeHook.ModuleName,
                        CodeRva = e.CodeHook.CodeRva,
                        Pattern = e.CodeHook.Pattern,
                        MatchOffset = e.CodeHook.MatchOffset,
                        RegisterName = e.CodeHook.RegisterName,
                        RegisterOffset = e.CodeHook.RegisterOffset,
                        VTableModule = e.CodeHook.VTableModule,
                        VTableRva = e.CodeHook.VTableRva,
                        VTableOffset = e.CodeHook.VTableOffset
                    }
                });
            }

            return clone;
        }

        public static bool ExportBvt(
            GameCheatProfile profile,
            string filePath,
            string? author = null,
            string? description = null,
            bool portableOnly = false)
        {
            GameCheatProfile shareable = CreateShareableClone(profile, author, description, portableOnly);
            string json = JsonSerializer.Serialize(shareable, JsonOptions);
            File.WriteAllText(filePath, json, Encoding.UTF8);
            return true;
        }

        public static TableImportReport ImportAnyTable(string filePath, string? attachedProcessName = null)
        {
            var report = new TableImportReport();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                report.Summary = "FILE NOT FOUND";
                return report;
            }

            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".ct" || ext == ".xml")
                return ImportCheatEngineCt(filePath, attachedProcessName);

            return ImportBvtOrJson(filePath);
        }

        public static TableImportReport ImportBvtOrJson(string filePath)
        {
            var report = new TableImportReport();
            try
            {
                if (new FileInfo(filePath).Length > MaxTableFileBytes)
                {
                    report.Summary = $"TABLE FILE EXCEEDS {MaxTableFileBytes / (1024 * 1024)} MB LIMIT";
                    return report;
                }

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                GameCheatProfile? profile = JsonSerializer.Deserialize<GameCheatProfile>(json, JsonOptions);
                if (profile is null)
                {
                    report.Summary = "INVALID ByteTools TABLE FILE";
                    return report;
                }

                profile.RootAnchors ??= new List<RootAnchorSignature>();
                profile.Entries ??= new List<WatchEntry>();

                foreach (WatchEntry e in profile.Entries)
                {
                    if (string.IsNullOrWhiteSpace(e.Id)) e.Id = Guid.NewGuid().ToString("N");
                    if (string.IsNullOrWhiteSpace(e.Group)) e.Group = "General";
                    e.PointerChains ??= new List<PointerChain>();
                    e.CurrentAddress = 0;
                    e.Frozen = false;

                    bool hasScript = !string.IsNullOrWhiteSpace(e.CeScript);
                    bool hasHook = e.CodeHook is not null && !string.IsNullOrWhiteSpace(e.CodeHook.Pattern);
                    if (hasScript || hasHook)
                    {
                        e.RequiresApproval = true;
                        if (hasScript && !string.IsNullOrWhiteSpace(e.Hotkey))
                        {
                            report.Warnings.Add($"Cleared imported hotkey '{e.Hotkey}' on script '{e.Label}' until approved.");
                            e.Hotkey = string.Empty;
                        }
                    }

                    report.ImportedEntries++;
                    if (e.IsPortable) report.PortableEntries++;
                    if (hasScript) report.ScriptEntries++;
                }

                if (string.IsNullOrWhiteSpace(profile.GameName))
                    profile.GameName = Path.GetFileNameWithoutExtension(filePath);

                report.Profile = profile;
                report.Summary = $"LOADED '{profile.GameName}' ({report.ImportedEntries} STATS, {report.PortableEntries} PORTABLE)";
            }
            catch (Exception ex)
            {
                report.Summary = $"IMPORT FAILED: {ex.Message}";
                report.Warnings.Add(ex.Message);
            }

            return report;
        }

        public static TableImportReport ImportCheatEngineCt(string filePath, string? attachedProcessName = null)
        {
            var report = new TableImportReport();
            try
            {
                if (new FileInfo(filePath).Length > MaxTableFileBytes)
                {
                    report.Summary = $".CT FILE EXCEEDS {MaxTableFileBytes / (1024 * 1024)} MB LIMIT";
                    return report;
                }

                var xmlSettings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = 50_000_000,
                    MaxCharactersFromEntities = 0,
                    IgnoreProcessingInstructions = true
                };
                XDocument doc;
                using (var reader = XmlReader.Create(filePath, xmlSettings))
                    doc = XDocument.Load(reader);
                XElement? root = doc.Root;
                if (root is null || !root.Name.LocalName.Equals("CheatTable", StringComparison.OrdinalIgnoreCase))
                {
                    report.Summary = "NOT A VALID CHEAT ENGINE .CT XML FILE";
                    return report;
                }

                string fileTitle = Path.GetFileNameWithoutExtension(filePath);
                string detectedExe = attachedProcessName ?? string.Empty;

                var entries = new List<WatchEntry>();
                XElement? topEntries = root.Elements().FirstOrDefault(x => x.Name.LocalName == "CheatEntries");
                if (topEntries is not null)
                {
                    ParseCeEntriesRecursive(topEntries, "Imported CT", entries, report, ref detectedExe);
                }

                if (string.IsNullOrWhiteSpace(detectedExe))
                    detectedExe = fileTitle;

                var profile = new GameCheatProfile
                {
                    Format = "ByteToolsTable",
                    FormatVersion = 2,
                    GameName = fileTitle,
                    ExecutableName = StripExeSuffix(detectedExe),
                    Description = $"Imported from Cheat Engine table ({Path.GetFileName(filePath)})",
                    LastPlayedUtc = DateTime.UtcNow,
                    Entries = entries
                };

                report.Profile = profile;
                report.Summary = $"IMPORTED .CT '{fileTitle}': {report.ImportedEntries} STATS ({report.PortableEntries} PORTABLE, {report.ScriptEntries} AOB/SCRIPTS)";
            }
            catch (Exception ex)
            {
                report.Summary = $"CT PARSE ERROR: {ex.Message}";
                report.Warnings.Add(ex.Message);
            }

            return report;
        }

        public static bool ExportCheatEngineCt(GameCheatProfile profile, string filePath)
        {
            int nextId = 1;
            var rootEntries = new XElement("CheatEntries");

            var grouped = profile.Entries
                .GroupBy(e => string.IsNullOrWhiteSpace(e.Group) ? "General" : e.Group.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool useGroups = grouped.Count > 1 || (grouped.Count == 1 && !grouped[0].Key.Equals("General", StringComparison.OrdinalIgnoreCase));

            foreach (var grp in grouped)
            {
                if (useGroups)
                {
                    var groupEl = new XElement("CheatEntry",
                        new XElement("ID", nextId++),
                        new XElement("Description", $"\"{grp.Key}\""),
                        new XElement("GroupHeader", 1));

                    var childEntries = new XElement("CheatEntries");
                    foreach (WatchEntry e in grp)
                        childEntries.Add(BuildCeEntryElement(e, ref nextId));

                    groupEl.Add(childEntries);
                    rootEntries.Add(groupEl);
                }
                else
                {
                    foreach (WatchEntry e in grp)
                        rootEntries.Add(BuildCeEntryElement(e, ref nextId));
                }
            }

            var doc = new XDocument(
                new XDeclaration("1.0", "utf-8", null),
                new XElement("CheatTable",
                    new XAttribute("CheatEngineTableVersion", "45"),
                    rootEntries,
                    new XElement("UserdefinedSymbols"),
                    new XElement("Comments",
                        $"Exported by ByteTools v2 | Game: {profile.GameName} ({profile.ExecutableName}) | Author: {profile.Author}")));

            doc.Save(filePath);
            return true;
        }

        private static void ParseCeEntriesRecursive(
            XElement container,
            string currentGroup,
            List<WatchEntry> output,
            TableImportReport report,
            ref string detectedExe)
        {
            foreach (XElement ce in container.Elements().Where(x => x.Name.LocalName == "CheatEntry"))
            {
                string desc = Unquote(GetChildValue(ce, "Description"));
                if (string.IsNullOrWhiteSpace(desc)) desc = $"CT_Entry_{output.Count + 1}";

                bool isGroupHeader = GetChildValue(ce, "GroupHeader") == "1";
                XElement? nested = ce.Elements().FirstOrDefault(x => x.Name.LocalName == "CheatEntries");
                string varTypeStr = GetChildValue(ce, "VariableType");
                string addrStr = GetChildValue(ce, "Address");
                string scriptStr = GetChildValue(ce, "AssemblerScript");

                bool hasDirectData = !string.IsNullOrWhiteSpace(addrStr) || !string.IsNullOrWhiteSpace(scriptStr);

                if (isGroupHeader && !hasDirectData)
                {
                    if (nested is not null)
                        ParseCeEntriesRecursive(nested, desc, output, report, ref detectedExe);
                    continue;
                }

                if (varTypeStr.Equals("Auto Assembler Script", StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(scriptStr) && string.IsNullOrWhiteSpace(addrStr)))
                {
                    string importedHotkey = ParseCeHotkey(ce);
                    if (!string.IsNullOrWhiteSpace(importedHotkey))
                        report.Warnings.Add($"Cleared imported hotkey '{importedHotkey}' on script '{desc}' until approved.");

                    var scriptEntry = new WatchEntry
                    {
                        Group = currentGroup,
                        Label = desc,
                        ValueType = ScanValueType.Float,
                        CeScript = scriptStr.Trim(),
                        Hotkey = string.Empty,
                        RequiresApproval = true,
                        Notes = "Imported CE Auto Assembler script"
                    };

                    if (TryExtractAobFromCeScript(scriptStr, out AobSignature? aob, ref detectedExe))
                    {
                        scriptEntry.AobSignature = aob;
                        report.PortableEntries++;
                    }
                    else
                    {
                        report.Warnings.Add($"Script '{desc}' imported as reference (no simple aobscanmodule found).");
                    }

                    output.Add(scriptEntry);
                    report.ImportedEntries++;
                    report.ScriptEntries++;

                    if (nested is not null)
                        ParseCeEntriesRecursive(nested, desc, output, report, ref detectedExe);
                    continue;
                }

                bool isBinaryBit = varTypeStr.Equals("Binary", StringComparison.OrdinalIgnoreCase);
                ScanValueType mappedType;
                byte bitMask = 0;
                int bitIndex = 0;

                if (isBinaryBit)
                {
                    mappedType = ScanValueType.Byte;
                    int bitStart = int.TryParse(GetChildValue(ce, "BitStart"), out int bs) ? Math.Clamp(bs, 0, 7) : 0;
                    int bitLen = int.TryParse(GetChildValue(ce, "BitLength"), out int bl) ? Math.Clamp(bl, 1, 8 - bitStart) : 1;
                    bitIndex = bitStart;
                    bitMask = (byte)(((1 << bitLen) - 1) << bitStart);
                }
                else if (!TryMapCeVarType(varTypeStr, out mappedType))
                {
                    report.SkippedEntries++;
                    if (!string.IsNullOrWhiteSpace(varTypeStr))
                        report.Warnings.Add($"Skipped '{desc}' (unsupported CE type '{varTypeStr}').");

                    if (nested is not null)
                        ParseCeEntriesRecursive(nested, desc, output, report, ref detectedExe);
                    continue;
                }

                var entry = new WatchEntry
                {
                    Group = currentGroup,
                    Label = desc,
                    ValueType = mappedType,
                    BitMask = bitMask,
                    BitIndex = bitIndex,
                    Hotkey = ParseCeHotkey(ce),
                    MinSanity = isBinaryBit ? 0 : -1000000,
                    MaxSanity = isBinaryBit ? 1 : 100000000
                };

                long[] offsets = ParseCeOffsetsReversed(ce);

                if (TryParseCeModuleAddress(addrStr, out string modName, out ulong baseOffset))
                {
                    if (string.IsNullOrWhiteSpace(detectedExe) && modName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        detectedExe = modName;

                    entry.PointerChains.Add(new PointerChain
                    {
                        ModuleName = modName,
                        BaseOffset = baseOffset,
                        Offsets = offsets,
                        Confidence = 8
                    });
                    report.PortableEntries++;
                }
                else if (TryParseCeUnrealAnchorAddress(addrStr, out string anchorKey, out ulong anchorOff))
                {
                    entry.PointerChains.Add(new PointerChain
                    {
                        AnchorKey = anchorKey,
                        BaseOffset = anchorOff,
                        Offsets = offsets,
                        Confidence = 90
                    });
                    report.PortableEntries++;
                }
                else if (TryParseRawHex(addrStr, out ulong rawAddr))
                {
                    entry.CurrentAddress = rawAddr;
                    entry.Notes = "Dynamic raw address from .CT (re-scan or Auto Persist recommended)";
                }
                else
                {
                    entry.Notes = $"Unparsed CE address: {addrStr}";
                }

                output.Add(entry);
                report.ImportedEntries++;

                if (nested is not null)
                    ParseCeEntriesRecursive(nested, desc, output, report, ref detectedExe);
            }
        }

        private static XElement BuildCeEntryElement(WatchEntry e, ref int nextId)
        {
            var el = new XElement("CheatEntry",
                new XElement("ID", nextId++),
                new XElement("Description", $"\"{e.Label}\""));

            if (!string.IsNullOrWhiteSpace(e.CeScript) && e.PointerChains.Count == 0 && e.CurrentAddress == 0)
            {
                el.Add(new XElement("VariableType", "Auto Assembler Script"));
                el.Add(new XElement("AssemblerScript", e.CeScript));
                return el;
            }

            if (e.IsBitField)
            {
                el.Add(new XElement("VariableType", "Binary"));
                el.Add(new XElement("BitStart", e.BitIndex));
                el.Add(new XElement("BitLength", 1));
                el.Add(new XElement("ShowAsBinary", 0));
            }
            else
            {
                el.Add(new XElement("VariableType", MapToCeVarType(e.ValueType)));
            }

            PointerChain? bestChain = e.PointerChains.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.ModuleName) || !string.IsNullOrWhiteSpace(c.AnchorKey));
            if (bestChain is not null)
            {
                if (!string.IsNullOrWhiteSpace(bestChain.AnchorKey))
                {
                    string sym = MapAnchorToCeSymbol(bestChain.AnchorKey);
                    string addrTxt = bestChain.BaseOffset > 0 ? $"{sym}+{bestChain.BaseOffset:X}" : sym;
                    el.Add(new XElement("Address", addrTxt));
                }
                else
                {
                    el.Add(new XElement("Address", $"\"{bestChain.ModuleName}\"+{bestChain.BaseOffset:X}"));
                }

                if (bestChain.Offsets.Length > 0)
                {
                    var offEl = new XElement("Offsets");
                    for (int i = bestChain.Offsets.Length - 1; i >= 0; i--)
                    {
                        long off = bestChain.Offsets[i];
                        string hex = off >= 0 ? off.ToString("X", CultureInfo.InvariantCulture) : $"-{Math.Abs(off):X}";
                        offEl.Add(new XElement("Offset", hex));
                    }
                    el.Add(offEl);
                }
            }
            else if (e.CurrentAddress >= 0x10000UL)
            {
                el.Add(new XElement("Address", $"{e.CurrentAddress:X}"));
            }
            else
            {
                el.Add(new XElement("Address", "0"));
            }

            return el;
        }

        private static bool TryParseCeUnrealAnchorAddress(string raw, out string anchorKey, out ulong offset)
        {
            anchorKey = string.Empty;
            offset = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            Match m = AnchorAddressRegex.Match(raw);
            if (!m.Success) return false;

            string sym = m.Groups["sym"].Value.Trim();
            string mapped = sym.ToUpperInvariant() switch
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

            if (string.IsNullOrEmpty(mapped)) return false;

            if (m.Groups["off"].Success &&
                ulong.TryParse(m.Groups["off"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong parsedOff))
            {
                offset = m.Groups["sign"].Value == "-" ? 0UL : parsedOff;
            }

            anchorKey = mapped;
            return true;
        }

        private static string MapAnchorToCeSymbol(string anchorKey) => anchorKey.ToUpperInvariant() switch
        {
            "UE:GENGINE" => "[GEngine]",
            "UE:GWORLD" => "[GWorld]",
            _ => $"[{anchorKey}]"
        };

        private static bool TryExtractAobFromCeScript(string script, out AobSignature? sig, ref string detectedExe)
        {
            sig = null;
            if (string.IsNullOrWhiteSpace(script)) return false;

            Match m = AobScanModuleRegex.Match(script);
            if (m.Success)
            {
                string mod = m.Groups["mod"].Value.Trim();
                string pat = NormalizeAobPattern(m.Groups["pat"].Value);
                if (!string.IsNullOrWhiteSpace(pat))
                {
                    if (string.IsNullOrWhiteSpace(detectedExe) && mod.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        detectedExe = mod;

                    sig = new AobSignature { ModuleName = mod, Pattern = pat };
                    return true;
                }
            }

            Match m2 = AobScanRegex.Match(script);
            if (m2.Success)
            {
                string pat = NormalizeAobPattern(m2.Groups["pat"].Value);
                if (!string.IsNullOrWhiteSpace(pat))
                {
                    sig = new AobSignature { ModuleName = string.Empty, Pattern = pat };
                    return true;
                }
            }

            return false;
        }

        private static string NormalizeAobPattern(string raw)
        {
            string[] toks = raw.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < toks.Length; i++)
            {
                if (toks[i] == "*" || toks[i] == "**" || toks[i] == "?") toks[i] = "??";
                else toks[i] = toks[i].ToUpperInvariant();
            }
            return string.Join(' ', toks);
        }

        private static long[] ParseCeOffsetsReversed(XElement ce)
        {
            XElement? offsetsEl = ce.Elements().FirstOrDefault(x => x.Name.LocalName == "Offsets");
            if (offsetsEl is null) return Array.Empty<long>();

            var list = new List<long>();
            foreach (XElement o in offsetsEl.Elements().Where(x => x.Name.LocalName == "Offset"))
            {
                string raw = o.Value.Trim();
                bool neg = raw.StartsWith('-');
                if (neg) raw = raw[1..].Trim();
                if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) raw = raw[2..];

                if (long.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long val))
                    list.Add(neg ? -val : val);
            }

            list.Reverse();
            return list.ToArray();
        }

        private static bool TryParseCeModuleAddress(string raw, out string moduleName, out ulong offset)
        {
            moduleName = string.Empty;
            offset = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            Match m = ModOffsetRegex.Match(raw);
            if (m.Success)
            {
                moduleName = m.Groups["mod"].Value.Trim();
                if (ulong.TryParse(m.Groups["off"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong off))
                {
                    offset = m.Groups["sign"].Value == "-" ? 0UL : off;
                    return true;
                }
            }

            Match m2 = ModOnlyRegex.Match(raw);
            if (m2.Success)
            {
                moduleName = m2.Groups["mod"].Value.Trim();
                offset = 0;
                return true;
            }

            return false;
        }

        private static bool TryParseRawHex(string raw, out ulong addr)
        {
            addr = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string clean = raw.Trim();
            if (clean.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) clean = clean[2..];
            return ulong.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out addr) && addr >= 0x10000UL;
        }

        private static bool TryMapCeVarType(string raw, out ScanValueType type)
        {
            switch (raw.Trim().ToLowerInvariant())
            {
                case "byte": type = ScanValueType.Byte; return true;
                case "2 bytes": type = ScanValueType.Int16; return true;
                case "4 bytes": type = ScanValueType.Int32; return true;
                case "8 bytes": type = ScanValueType.Int64; return true;
                case "float": type = ScanValueType.Float; return true;
                case "double": type = ScanValueType.Double; return true;
                default: type = ScanValueType.Int32; return false;
            }
        }

        private static string MapToCeVarType(ScanValueType type) => type switch
        {
            ScanValueType.Byte => "Byte",
            ScanValueType.Int16 => "2 Bytes",
            ScanValueType.Int64 => "8 Bytes",
            ScanValueType.Float => "Float",
            ScanValueType.Double => "Double",
            _ => "4 Bytes"
        };

        private static string ParseCeHotkey(XElement ce)
        {
            XElement? hk = ce.Elements().FirstOrDefault(x => x.Name.LocalName == "Hotkeys")
                ?.Elements().FirstOrDefault(x => x.Name.LocalName == "Hotkey");
            XElement? keysEl = hk?.Elements().FirstOrDefault(x => x.Name.LocalName == "Keys");
            if (keysEl is null) return string.Empty;

            var parts = new List<string>();
            foreach (XElement k in keysEl.Elements().Where(x => x.Name.LocalName == "Key"))
            {
                if (!int.TryParse(k.Value.Trim(), out int vk)) continue;
                string name = VkToName(vk);
                if (!string.IsNullOrEmpty(name) && !parts.Contains(name))
                    parts.Add(name);
            }
            return string.Join("+", parts);
        }

        private static string VkToName(int vk) => vk switch
        {
            0x11 => "Ctrl",
            0x10 => "Shift",
            0x12 => "Alt",
            >= 0x70 and <= 0x7B => $"F{vk - 0x6F}",
            >= 0x60 and <= 0x69 => $"Num{vk - 0x60}",
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            _ => string.Empty
        };

        private static string GetChildValue(XElement parent, string localName) =>
            parent.Elements().FirstOrDefault(x => x.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))?.Value?.Trim()
            ?? string.Empty;

        private static string Unquote(string s)
        {
            string t = s.Trim();
            if (t.Length >= 2 && t.StartsWith('"') && t.EndsWith('"'))
                return t[1..^1];
            return t;
        }

        private static string StripExeSuffix(string name) =>
            name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}