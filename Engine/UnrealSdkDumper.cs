#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class UnrealSdkDumper
    {
        private sealed class DumpedStructRecord
        {
            public ulong Address { get; init; }
            public string Name { get; init; } = string.Empty;
            public string MetaClassName { get; init; } = string.Empty;
            public ulong SuperAddress { get; init; }
            public string SuperName { get; init; } = string.Empty;
            public int PropertiesSize { get; init; }
            public int SuperPropertiesSize { get; init; }
            public List<UnrealPropertyMeta> OwnProperties { get; init; } = new();
        }

        private readonly MemoryProcess _process;
        private readonly UnrealReflectionEngine _reflection;

        public UnrealSdkDumper(MemoryProcess process, UnrealReflectionEngine reflection)
        {
            _process = process;
            _reflection = reflection;
        }

        public string GenerateSingleClassHeader(ulong structAddress)
        {
            if (!_reflection.IsReady || !_process.IsValidUserAddress(structAddress))
                return "// UE Reflection is not initialized or address is invalid.";

            string name = _reflection.ReadObjectName(structAddress);
            if (string.IsNullOrEmpty(name)) name = $"UStruct_0x{structAddress:X}";
            string metaClass = _reflection.ReadObjectClassName(structAddress);

            List<UnrealPropertyMeta> ownProps = _reflection.ReadDirectStructProperties(
                structAddress, out ulong superAddr, out string superName, out int propSize);

            int superSize = 0;
            if (superAddr >= 0x10000UL)
            {
                _reflection.ReadDirectStructProperties(superAddr, out _, out _, out superSize);
            }

            var rec = new DumpedStructRecord
            {
                Address = structAddress,
                Name = name,
                MetaClassName = metaClass,
                SuperAddress = superAddr,
                SuperName = superName,
                PropertiesSize = propSize,
                SuperPropertiesSize = superSize,
                OwnProperties = ownProps
            };

            var sb = new StringBuilder(2048);
            sb.AppendLine($"// Generated externally by ByteTools | Zero-Injection UE Reflection");
            sb.AppendLine($"// Process: {_process.ProcessName} | Struct: {rec.Name} @ 0x{rec.Address:X}");
            sb.AppendLine("#pragma once");
            sb.AppendLine("#include <cstdint>");
            sb.AppendLine();
            AppendCppStructDefinition(sb, rec);
            return sb.ToString();
        }

        public Task<DumpResult> DumpFullSdkHeadersAsync(
            string outputDirectory,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return Task.Run(() => DumpFullSdkHeadersInternal(outputDirectory, progress, ct), ct);
        }

        public Task<DumpResult> DumpUsmapAsync(
            string outputFilePath,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return Task.Run(() => DumpUsmapInternal(outputFilePath, progress, ct), ct);
        }

        private DumpResult DumpFullSdkHeadersInternal(
            string outputDirectory,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (!_reflection.IsReady || !_process.IsAttached)
                return new DumpResult { Success = false, Message = "UE REFLECTION NOT READY | CLICK INIT / PROBE UE FIRST" };

            try
            {
                Directory.CreateDirectory(outputDirectory);
                List<DumpedStructRecord> records = CollectAllStructs(progress, ct);
                if (ct.IsCancellationRequested)
                    return new DumpResult { Success = false, Message = "UE SDK DUMP CANCELED" };

                if (records.Count == 0)
                    return new DumpResult { Success = false, Message = "NO UCLASS / USTRUCT OBJECTS FOUND IN GOBJECTS" };

                progress?.Report((75, $"WRITING {records.Count:N0} UE CLASSES & STRUCTS TO .H FILES..."));

                var classes = records.Where(r => r.MetaClassName.Contains("Class", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
                var structs = records.Where(r => !r.MetaClassName.Contains("Class", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

                string globalsPath = Path.Combine(outputDirectory, "SDK_Globals.h");
                string structsPath = Path.Combine(outputDirectory, "SDK_Structs.h");
                string classesPath = Path.Combine(outputDirectory, "SDK_Classes.h");

                WriteGlobalsHeader(globalsPath);
                WriteStructListHeader(structsPath, "SDK_Structs.h", structs);
                WriteStructListHeader(classesPath, "SDK_Classes.h", classes);

                long totalBytes = new FileInfo(globalsPath).Length + new FileInfo(structsPath).Length + new FileInfo(classesPath).Length;
                progress?.Report((100, $"DUMPED UE SDK ({classes.Count:N0} CLASSES, {structs.Count:N0} STRUCTS)"));

                return new DumpResult
                {
                    Success = true,
                    OutputPath = outputDirectory,
                    BytesWritten = totalBytes,
                    ItemsCount = records.Count,
                    Message = $"DUMPED UE SDK ({classes.Count:N0} CLASSES, {structs.Count:N0} STRUCTS) -> {outputDirectory}"
                };
            }
            catch (Exception ex)
            {
                return new DumpResult { Success = false, Message = $"UE SDK DUMP FAILED: {ex.Message}" };
            }
        }

        private DumpResult DumpUsmapInternal(
            string outputFilePath,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (!_reflection.IsReady || !_process.IsAttached)
                return new DumpResult { Success = false, Message = "UE REFLECTION NOT READY | CLICK INIT / PROBE UE FIRST" };

            try
            {
                List<DumpedStructRecord> records = CollectAllStructs(progress, ct);
                if (ct.IsCancellationRequested)
                    return new DumpResult { Success = false, Message = ".USMAP DUMP CANCELED" };

                if (records.Count == 0)
                    return new DumpResult { Success = false, Message = "NO UCLASS / USTRUCT OBJECTS FOUND IN GOBJECTS" };

                progress?.Report((78, $"SERIALIZING {records.Count:N0} STRUCTS TO .USMAP..."));

                var nameList = new List<string>(records.Count * 6);
                var nameLookup = new Dictionary<string, uint>(StringComparer.Ordinal);

                uint InternName(string? name)
                {
                    string clean = string.IsNullOrWhiteSpace(name) ? "None" : name.Trim();
                    if (clean.Length > 255) clean = clean[..255];
                    if (nameLookup.TryGetValue(clean, out uint existing)) return existing;
                    uint idx = (uint)nameList.Count;
                    nameList.Add(clean);
                    nameLookup[clean] = idx;
                    return idx;
                }

                foreach (DumpedStructRecord rec in records)
                {
                    InternName(rec.Name);
                    if (!string.IsNullOrWhiteSpace(rec.SuperName))
                        InternName(rec.SuperName);

                    foreach (UnrealPropertyMeta p in rec.OwnProperties)
                    {
                        InternName(p.Name);
                        InternPropertyTypeNames(p, InternName);
                    }
                }

                using var payloadMs = new MemoryStream(records.Count * 96);
                using (var bw = new BinaryWriter(payloadMs, Encoding.UTF8, leaveOpen: true))
                {
                    bw.Write((uint)nameList.Count);
                    for (int i = 0; i < nameList.Count; i++)
                    {
                        byte[] utf8 = Encoding.UTF8.GetBytes(nameList[i]);
                        int len = Math.Min(255, utf8.Length);
                        bw.Write((byte)len);
                        bw.Write(utf8, 0, len);
                    }


                    bw.Write((uint)0);
                    bw.Write((uint)records.Count);
                    for (int i = 0; i < records.Count; i++)
                    {
                        DumpedStructRecord rec = records[i];
                        bw.Write(InternName(rec.Name));
                        bw.Write(string.IsNullOrWhiteSpace(rec.SuperName) ? 0xFFFFFFFFu : InternName(rec.SuperName));

                        var props = rec.OwnProperties;
                        int schemaCount = 0;
                        int serializableCount = 0;
                        for (int p = 0; p < props.Count && serializableCount < ushort.MaxValue; p++)
                        {
                            int dim = Math.Clamp(props[p].ArrayDim, 1, 255);
                            if (schemaCount + dim > ushort.MaxValue) break;
                            schemaCount += dim;
                            serializableCount++;
                        }

                        bw.Write((ushort)schemaCount);
                        bw.Write((ushort)serializableCount);

                        ushort schemaIdx = 0;
                        for (int p = 0; p < serializableCount; p++)
                        {
                            UnrealPropertyMeta prop = props[p];
                            byte dim = (byte)Math.Clamp(prop.ArrayDim, 1, 255);
                            bw.Write(schemaIdx);
                            bw.Write(dim);
                            bw.Write(InternName(prop.Name));
                            WriteUsmapPropertyData(bw, prop, InternName);
                            schemaIdx = (ushort)(schemaIdx + dim);
                        }
                    }
                }

                byte[] payload = payloadMs.ToArray();
                string? dir = Path.GetDirectoryName(outputFilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                using (var fs = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var hw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false))
                {
                    hw.Write((ushort)0x30C4); // Usmap Magic
                    hw.Write((byte)0); // EUsmapVersion.Initial
                    hw.Write((byte)0); // EUsmapCompressionMethod.None
                    hw.Write((uint)payload.Length); // CompressedSize
                    hw.Write((uint)payload.Length); // DecompressedSize
                    hw.Write(payload);
                }

                progress?.Report((100, $"EXPORTED .USMAP ({records.Count:N0} STRUCTS, {nameList.Count:N0} NAMES)"));
                return new DumpResult
                {
                    Success = true,
                    OutputPath = outputFilePath,
                    BytesWritten = payload.Length + 12,
                    ItemsCount = records.Count,
                    Message = $"DUMPED .USMAP ({records.Count:N0} STRUCTS) -> {Path.GetFileName(outputFilePath)}"
                };
            }
            catch (Exception ex)
            {
                return new DumpResult { Success = false, Message = $".USMAP DUMP FAILED: {ex.Message}" };
            }
        }

        private List<DumpedStructRecord> CollectAllStructs(
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var results = new List<DumpedStructRecord>(4096);
            UnrealLayoutOffsets layout = _reflection.Layout;
            if (layout.FUObjectObjectsPtr < 0x10000UL || layout.FUObjectNumElements <= 0)
                return results;

            int total = Math.Min(layout.FUObjectNumElements, 2_000_000);
            int chunkSize = Math.Max(1024, layout.FUObjectChunkSize);
            int itemSize = layout.FUObjectItemSize;
            int chunkCount = (total + chunkSize - 1) / chunkSize;
            byte[] chunkBuf = new byte[chunkSize * itemSize];

            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sizeByAddr = new Dictionary<ulong, int>(4096);
            var rawStructs = new List<(ulong Addr, string Name, string MetaCls)>(4096);

            for (int c = 0; c < chunkCount && !ct.IsCancellationRequested; c++)
            {
                if (!_process.ReadPointer(layout.FUObjectObjectsPtr + (ulong)(c * 8), out ulong chunkPtr) ||
                    !_process.IsValidUserAddress(chunkPtr))
                    continue;

                int itemsInChunk = Math.Min(chunkSize, total - (c * chunkSize));
                int bytesNeeded = itemsInChunk * itemSize;
                if (!_process.ReadBytes(chunkPtr, chunkBuf, bytesNeeded, out int read) || read < itemSize)
                    continue;

                int readableItems = read / itemSize;
                for (int i = 0; i < readableItems; i++)
                {
                    ulong objAddr = BinaryPrimitives.ReadUInt64LittleEndian(chunkBuf.AsSpan(i * itemSize, 8));
                    if (!_process.IsValidUserAddress(objAddr)) continue;

                    string metaCls = _reflection.ReadObjectClassName(objAddr);
                    if (string.IsNullOrEmpty(metaCls)) continue;

                    bool isStructType =
                        metaCls.Equals("Class", StringComparison.OrdinalIgnoreCase) ||
                        metaCls.Equals("ScriptStruct", StringComparison.OrdinalIgnoreCase) ||
                        metaCls.Equals("BlueprintGeneratedClass", StringComparison.OrdinalIgnoreCase) ||
                        metaCls.Equals("WidgetBlueprintGeneratedClass", StringComparison.OrdinalIgnoreCase) ||
                        metaCls.Equals("AnimBlueprintGeneratedClass", StringComparison.OrdinalIgnoreCase) ||
                        metaCls.Equals("UserDefinedStruct", StringComparison.OrdinalIgnoreCase);

                    if (!isStructType) continue;

                    string name = _reflection.ReadObjectName(objAddr);
                    if (string.IsNullOrWhiteSpace(name) || !seenNames.Add(name)) continue;

                    rawStructs.Add((objAddr, name, metaCls));
                }

                int pct = (int)Math.Clamp(((c + 1) * 35L) / Math.Max(1, chunkCount), 1, 35);
                progress?.Report((pct, $"SCANNING GOBJECTS... ({rawStructs.Count:N0} CLASSES/STRUCTS)"));
            }

            for (int i = 0; i < rawStructs.Count && !ct.IsCancellationRequested; i++)
            {
                var (addr, name, metaCls) = rawStructs[i];
                List<UnrealPropertyMeta> ownProps = _reflection.ReadDirectStructProperties(
                    addr, out ulong superAddr, out string superName, out int propSize);

                sizeByAddr[addr] = propSize;
                results.Add(new DumpedStructRecord
                {
                    Address = addr,
                    Name = name,
                    MetaClassName = metaCls,
                    SuperAddress = superAddr,
                    SuperName = superName,
                    PropertiesSize = propSize,
                    OwnProperties = ownProps
                });

                if ((i & 127) == 0)
                {
                    int pct = 35 + (int)Math.Clamp(((i + 1) * 38L) / Math.Max(1, rawStructs.Count), 0, 38);
                    progress?.Report((pct, $"REFLECTING PROPERTIES ({i + 1:N0}/{rawStructs.Count:N0})..."));
                }
            }

            for (int i = 0; i < results.Count; i++)
            {
                DumpedStructRecord r = results[i];
                if (r.SuperAddress >= 0x10000UL && sizeByAddr.TryGetValue(r.SuperAddress, out int sSize))
                {
                    results[i] = new DumpedStructRecord
                    {
                        Address = r.Address,
                        Name = r.Name,
                        MetaClassName = r.MetaClassName,
                        SuperAddress = r.SuperAddress,
                        SuperName = r.SuperName,
                        PropertiesSize = r.PropertiesSize,
                        SuperPropertiesSize = sSize,
                        OwnProperties = r.OwnProperties
                    };
                }
            }

            return results;
        }

        private void WriteGlobalsHeader(string path)
        {
            UnrealLayoutOffsets l = _reflection.Layout;
            ModuleEntry? mainExe = _process.Modules.FirstOrDefault(m =>
                m.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            ulong imgBase = mainExe?.BaseAddress ?? 0;

            var sb = new StringBuilder(1024);
            sb.AppendLine("// Generated by ByteTools | UE4/UE5 SDK Dumper");
            sb.AppendLine($"// Target: {_process.ProcessName} | Engine: {(l.IsUE5 ? "UE5" : "UE4")}");
            sb.AppendLine("#pragma once");
            sb.AppendLine("#include <cstdint>");
            sb.AppendLine();
            sb.AppendLine("namespace SDK::Offsets");
            sb.AppendLine("{");
            if (l.GNamesAddress >= imgBase && imgBase > 0)
                sb.AppendLine($"    constexpr uintptr_t GNames   = 0x{l.GNamesAddress - imgBase:X};");
            if (l.GObjectsAddress >= imgBase && imgBase > 0)
                sb.AppendLine($"    constexpr uintptr_t GObjects = 0x{l.GObjectsAddress - imgBase:X};");
            if (l.GWorldAddress >= imgBase && imgBase > 0)
                sb.AppendLine($"    constexpr uintptr_t GWorld   = 0x{l.GWorldAddress - imgBase:X};");
            if (l.GEngineAddress >= imgBase && imgBase > 0)
                sb.AppendLine($"    constexpr uintptr_t GEngine  = 0x{l.GEngineAddress - imgBase:X};");
            sb.AppendLine("}");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void WriteStructListHeader(string path, string fileName, List<DumpedStructRecord> records)
        {
            using var sw = new StreamWriter(path, false, Encoding.UTF8);
            sw.WriteLine($"// {fileName} | Generated by ByteTools ({records.Count:N0} definitions)");
            sw.WriteLine("#pragma once");
            sw.WriteLine("#include <cstdint>");
            sw.WriteLine();
            sw.WriteLine("namespace SDK");
            sw.WriteLine("{");

            var sb = new StringBuilder(1024);
            for (int i = 0; i < records.Count; i++)
            {
                sb.Clear();
                AppendCppStructDefinition(sb, records[i]);
                sw.WriteLine(sb.ToString());
            }

            sw.WriteLine("}");
        }

        private static void AppendCppStructDefinition(StringBuilder sb, DumpedStructRecord rec)
        {
            string safeName = SanitizeCppName(rec.Name, $"Struct_{rec.Address:X}");
            string superClause = !string.IsNullOrWhiteSpace(rec.SuperName)
                ? $" : public {SanitizeCppName(rec.SuperName, "UObject")}"
                : string.Empty;

            sb.AppendLine($"// 0x{rec.Address:X} | Size: 0x{rec.PropertiesSize:X} (Super: 0x{rec.SuperPropertiesSize:X})");
            sb.AppendLine($"struct {safeName}{superClause}");
            sb.AppendLine("{");

            int cursor = Math.Max(0, rec.SuperPropertiesSize);
            var usedFieldNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rec.OwnProperties.Count; i++)
            {
                UnrealPropertyMeta p = rec.OwnProperties[i];
                int off = p.EffectiveByteOffset;
                if (off < cursor && !p.IsPackedBit) continue;

                if (off > cursor)
                {
                    int pad = off - cursor;
                    sb.AppendLine($"    uint8_t pad_{cursor:X4}[0x{pad:X}]; // 0x{cursor:X4}");
                    cursor = off;
                }

                string fieldName = MakeUniqueCppName(SanitizeCppName(p.Name, $"prop_{off:X4}"), usedFieldNames);

                if (p.IsPackedBit)
                {
                    sb.AppendLine($"    // uint8_t {fieldName} : 1; // 0x{off:X4} (bit {p.BitIndex}, mask 0x{p.BoolByteMask:X2})");
                    continue;
                }

                string cppType = MapPropertyToCppType(p);
                int totalPropSize = Math.Max(1, p.ElementSize) * Math.Max(1, p.ArrayDim);
                string arrSuffix = p.ArrayDim > 1 ? $"[{p.ArrayDim}]" : string.Empty;

                sb.AppendLine($"    {cppType} {fieldName}{arrSuffix}; // 0x{off:X4} (0x{totalPropSize:X})");
                cursor = Math.Max(cursor, off + totalPropSize);
            }

            if (rec.PropertiesSize > cursor)
            {
                int tailPad = rec.PropertiesSize - cursor;
                sb.AppendLine($"    uint8_t pad_{cursor:X4}[0x{tailPad:X}]; // 0x{cursor:X4}");
            }

            sb.AppendLine($"}}; // Size: 0x{rec.PropertiesSize:X}");
        }

        private static string MapPropertyToCppType(UnrealPropertyMeta p) => p.Kind switch
        {
            UnrealPropertyKind.Bool => "bool",
            UnrealPropertyKind.Byte => "uint8_t",
            UnrealPropertyKind.Int8 => "int8_t",
            UnrealPropertyKind.Int16 => "int16_t",
            UnrealPropertyKind.UInt16 => "uint16_t",
            UnrealPropertyKind.Int32 => "int32_t",
            UnrealPropertyKind.UInt32 => "uint32_t",
            UnrealPropertyKind.Int64 => "int64_t",
            UnrealPropertyKind.UInt64 => "uint64_t",
            UnrealPropertyKind.Float => "float",
            UnrealPropertyKind.Double => "double",
            UnrealPropertyKind.Object or UnrealPropertyKind.Class =>
                string.IsNullOrWhiteSpace(p.TargetTypeName) ? "void*" : $"{SanitizeCppName(p.TargetTypeName, "UObject")}*",
            UnrealPropertyKind.WeakObject => "uint64_t /* TWeakObjectPtr */",
            UnrealPropertyKind.SoftObject => "uint8_t /* TSoftObjectPtr */",
            UnrealPropertyKind.Struct =>
                string.IsNullOrWhiteSpace(p.TargetTypeName) ? "uint8_t" : SanitizeCppName(p.TargetTypeName, "FStruct"),
            UnrealPropertyKind.Array =>
                p.InnerProperty is not null ? $"TArray<{MapPropertyToCppType(p.InnerProperty)}>" : "TArray<uint8_t>",
            UnrealPropertyKind.Name => "FName",
            UnrealPropertyKind.String => "FString",
            UnrealPropertyKind.Enum => p.ElementSize == 1 ? "uint8_t" : "int32_t",
            _ => "uint8_t"
        };

        private static void InternPropertyTypeNames(UnrealPropertyMeta p, Func<string?, uint> intern)
        {
            if (p.Kind == UnrealPropertyKind.Struct && !string.IsNullOrWhiteSpace(p.TargetTypeName))
                intern(p.TargetTypeName);
            else if (p.Kind == UnrealPropertyKind.Array && p.InnerProperty is not null)
                InternPropertyTypeNames(p.InnerProperty, intern);
        }

        private static void WriteUsmapPropertyData(BinaryWriter bw, UnrealPropertyMeta p, Func<string?, uint> intern)
        {
            switch (p.Kind)
            {
                case UnrealPropertyKind.Byte: bw.Write((byte)0); break;
                case UnrealPropertyKind.Bool: bw.Write((byte)1); break;
                case UnrealPropertyKind.Int32: bw.Write((byte)2); break;
                case UnrealPropertyKind.Float: bw.Write((byte)3); break;
                case UnrealPropertyKind.Object:
                case UnrealPropertyKind.Class: bw.Write((byte)4); break;
                case UnrealPropertyKind.Name: bw.Write((byte)5); break;
                case UnrealPropertyKind.Double: bw.Write((byte)7); break;
                case UnrealPropertyKind.Array:
                    bw.Write((byte)8);
                    if (p.InnerProperty is not null)
                        WriteUsmapPropertyData(bw, p.InnerProperty, intern);
                    else
                        bw.Write((byte)0);
                    break;
                case UnrealPropertyKind.Struct:
                    bw.Write((byte)9);
                    bw.Write(intern(string.IsNullOrWhiteSpace(p.TargetTypeName) ? "Struct" : p.TargetTypeName));
                    break;
                case UnrealPropertyKind.String: bw.Write((byte)10); break;
                case UnrealPropertyKind.WeakObject: bw.Write((byte)14); break;
                case UnrealPropertyKind.SoftObject: bw.Write((byte)17); break;
                case UnrealPropertyKind.UInt64: bw.Write((byte)18); break;
                case UnrealPropertyKind.UInt32: bw.Write((byte)19); break;
                case UnrealPropertyKind.UInt16: bw.Write((byte)20); break;
                case UnrealPropertyKind.Int64: bw.Write((byte)21); break;
                case UnrealPropertyKind.Int16: bw.Write((byte)22); break;
                case UnrealPropertyKind.Int8: bw.Write((byte)23); break;
                case UnrealPropertyKind.Enum:
                    bw.Write(p.ElementSize == 1 ? (byte)0 : (byte)2);
                    break;
                default:
                    bw.Write((byte)0);
                    break;
            }
        }

        private static string SanitizeCppName(string? raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '_') sb.Append(c);
                else sb.Append('_');
            }
            if (sb.Length == 0) return fallback;
            if (char.IsDigit(sb[0])) sb.Insert(0, '_');
            return sb.ToString();
        }

        private static string MakeUniqueCppName(string baseName, HashSet<string> used)
        {
            if (used.Add(baseName)) return baseName;
            int idx = 2;
            while (!used.Add($"{baseName}_{idx}")) idx++;
            return $"{baseName}_{idx}";
        }
    }
}