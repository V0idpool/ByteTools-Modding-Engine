#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class StructDissector
    {
        private readonly MemoryProcess _process;
        private readonly Stack<ulong> _navHistory = new();
        private byte[] _previousBuffer = Array.Empty<byte>();
        private long[] _lastChangedTicks = Array.Empty<long>();

        public ulong BaseAddress { get; private set; }
        public ulong CompareBaseAddress { get; private set; }
        public bool HasCompareTarget => CompareBaseAddress >= 0x10000UL;
        public int SameCount { get; private set; }
        public int DiffCount { get; private set; }
        public int ByteSize { get; private set; } = 0x400;
        public bool CanGoBack => _navHistory.Count > 0;
        public List<DissectRow> Rows { get; } = new();

        public StructDissector(MemoryProcess process)
        {
            _process = process;
        }

        public void Reset()
        {
            BaseAddress = 0;
            CompareBaseAddress = 0;
            SameCount = 0;
            DiffCount = 0;
            _navHistory.Clear();
            _previousBuffer = Array.Empty<byte>();
            _lastChangedTicks = Array.Empty<long>();
            Rows.Clear();
        }

        public bool Inspect(ulong baseAddress, int byteSize = 0x400, bool pushHistory = false)
        {
            if (!_process.IsAttached || baseAddress < 0x10000UL) return false;

            ulong aligned = baseAddress & ~3UL;
            if (pushHistory && BaseAddress >= 0x10000UL && BaseAddress != aligned)
                _navHistory.Push(BaseAddress);

            BaseAddress = aligned;
            ByteSize = Math.Clamp(byteSize, 0x80, 0x2000) & ~3;
            _previousBuffer = Array.Empty<byte>();
            _lastChangedTicks = new long[ByteSize / 4];
            return Refresh();
        }

        public bool SetCompareAddress(ulong compareBaseAddress)
        {
            if (!_process.IsAttached || compareBaseAddress < 0x10000UL) return false;
            CompareBaseAddress = compareBaseAddress & ~3UL;
            return Refresh();
        }

        public void ClearCompareAddress()
        {
            CompareBaseAddress = 0;
            SameCount = 0;
            DiffCount = 0;
            if (BaseAddress >= 0x10000UL)
                Refresh();
        }

        public bool GoBack()
        {
            if (_navHistory.Count == 0) return false;
            ulong prev = _navHistory.Pop();
            return Inspect(prev, ByteSize, pushHistory: false);
        }

        public bool Refresh()
        {
            if (!_process.IsAttached || BaseAddress < 0x10000UL || ByteSize < 4)
            {
                Rows.Clear();
                return false;
            }

            byte[] current = new byte[ByteSize];
            if (!_process.ReadBytes(BaseAddress, current, ByteSize, out int bytesRead) || bytesRead < 4)
                return false;

            byte[]? cmpBuf = null;
            int cmpRead = 0;
            if (HasCompareTarget)
            {
                cmpBuf = new byte[ByteSize];
                if (!_process.ReadBytes(CompareBaseAddress, cmpBuf, ByteSize, out cmpRead) || cmpRead < 4)
                {
                    cmpBuf = null;
                    cmpRead = 0;
                }
            }

            int rowCount = bytesRead / 4;
            if (_lastChangedTicks.Length < rowCount)
                _lastChangedTicks = new long[rowCount];

            long now = Environment.TickCount64;
            bool hasPrev = _previousBuffer.Length >= bytesRead;
            bool is64 = _process.Is64Bit;
            int ptrSize = _process.PointerSize;

            if (Rows.Count != rowCount)
            {
                Rows.Clear();
                for (int i = 0; i < rowCount; i++)
                    Rows.Add(new DissectRow());
            }

            int same = 0;
            int diff = 0;

            for (int r = 0; r < rowCount; r++)
            {
                int off = r * 4;
                ulong addr = BaseAddress + (ulong)off;
                ReadOnlySpan<byte> s4 = current.AsSpan(off, 4);

                if (hasPrev && !s4.SequenceEqual(_previousBuffer.AsSpan(off, 4)))
                    _lastChangedTicks[r] = now;

                bool changedRecently = _lastChangedTicks[r] > 0 && (now - _lastChangedTicks[r]) <= 1800;

                int i32 = BinaryPrimitives.ReadInt32LittleEndian(s4);
                float f32 = BinaryPrimitives.ReadSingleLittleEndian(s4);

                string floatTxt = FormatSafeFloat(f32);
                string doubleTxt = "---";
                if (off + 8 <= bytesRead && (off & 7) == 0)
                {
                    double d64 = BinaryPrimitives.ReadDoubleLittleEndian(current.AsSpan(off, 8));
                    doubleTxt = FormatSafeDouble(d64);
                }

                ulong ptrTarget = 0;
                string ptrOrStr = string.Empty;
                string hint = string.Empty;

                if (off + ptrSize <= bytesRead && (!is64 || (off & 7) == 0))
                {
                    ulong rawPtr = is64
                        ? BinaryPrimitives.ReadUInt64LittleEndian(current.AsSpan(off, 8))
                        : BinaryPrimitives.ReadUInt32LittleEndian(current.AsSpan(off, 4));

                    if (_process.IsValidUserAddress(rawPtr) && (rawPtr & 3UL) == 0)
                    {
                        ModuleEntry? mod = _process.FindModuleContaining(rawPtr);
                        if (mod is not null)
                        {
                            ptrTarget = rawPtr;
                            ptrOrStr = $"-> {mod.Name}+0x{rawPtr - mod.BaseAddress:X}";
                            hint = off == 0 ? "VTABLE" : "MOD PTR";
                        }
                        else if (rawPtr >= 0x10000000UL && _process.ReadPointer(rawPtr, out ulong derefFirst))
                        {
                            ptrTarget = rawPtr;
                            ModuleEntry? vtMod = _process.FindModuleContaining(derefFirst);
                            if (vtMod is not null)
                            {
                                ptrOrStr = $"-> Obj @ 0x{rawPtr:X} ({vtMod.Name})";
                                hint = "OBJECT PTR";
                            }
                            else
                            {
                                string derefStr = TryPeekShortString(rawPtr);
                                ptrOrStr = !string.IsNullOrEmpty(derefStr)
                                    ? $"-> 0x{rawPtr:X} \"{derefStr}\""
                                    : $"-> Heap 0x{rawPtr:X}";
                                hint = "POINTER";
                            }
                        }
                    }
                }

                if (string.IsNullOrEmpty(ptrOrStr))
                {
                    string inlineStr = ExtractInlineAscii(current, off, bytesRead);
                    if (!string.IsNullOrEmpty(inlineStr))
                    {
                        ptrOrStr = $"\"{inlineStr}\"";
                        hint = "ASCII";
                    }
                }

                if (string.IsNullOrEmpty(hint) && float.IsFinite(f32) && Math.Abs(f32) >= 0.01f && Math.Abs(f32) <= 10_000_000f)
                {
                    bool pairedNext = off + 8 <= bytesRead &&
                                      Math.Abs(BinaryPrimitives.ReadSingleLittleEndian(current.AsSpan(off + 4, 4)) - f32) <= 0.05f;
                    bool pairedPrev = off >= 4 &&
                                      Math.Abs(BinaryPrimitives.ReadSingleLittleEndian(current.AsSpan(off - 4, 4)) - f32) <= 0.05f;
                    if (pairedNext || pairedPrev)
                        hint = "UE5 ATTR PAIR";
                }

                DissectRow row = Rows[r];
                row.Offset = off;
                row.Address = addr;
                row.HexBytes = $"{s4[0]:X2} {s4[1]:X2} {s4[2]:X2} {s4[3]:X2}";
                row.Int32Text = i32.ToString(CultureInfo.InvariantCulture);
                row.FloatText = floatTxt;
                row.DoubleText = doubleTxt;
                row.PointerTarget = ptrTarget;
                row.PointerOrString = ptrOrStr;
                row.ChangedRecently = changedRecently;
                row.LastChangedTick = _lastChangedTicks[r];
                row.HintTag = hint;

                if (cmpBuf is not null && off + 4 <= cmpRead)
                {
                    ReadOnlySpan<byte> c4 = cmpBuf.AsSpan(off, 4);
                    int ci32 = BinaryPrimitives.ReadInt32LittleEndian(c4);
                    float cf32 = BinaryPrimitives.ReadSingleLittleEndian(c4);
                    bool equal = s4.SequenceEqual(c4);

                    row.CompareAddress = CompareBaseAddress + (ulong)off;
                    row.CompareHexBytes = $"{c4[0]:X2} {c4[1]:X2} {c4[2]:X2} {c4[3]:X2}";
                    row.CompareInt32Text = ci32.ToString(CultureInfo.InvariantCulture);
                    row.CompareFloatText = FormatSafeFloat(cf32);
                    row.CompareDiffState = equal ? "SAME" : "DIFF";

                    if (equal) same++;
                    else diff++;
                }
                else
                {
                    row.CompareAddress = 0;
                    row.CompareHexBytes = string.Empty;
                    row.CompareInt32Text = string.Empty;
                    row.CompareFloatText = string.Empty;
                    row.CompareDiffState = string.Empty;
                }
            }

            SameCount = same;
            DiffCount = diff;
            _previousBuffer = current;
            return true;
        }

        private string TryPeekShortString(ulong addr)
        {
            byte[]? buf = _process.ReadBytesExact(addr, 32);
            if (buf is null) return string.Empty;

            int asciiLen = 0;
            while (asciiLen < buf.Length && buf[asciiLen] >= 0x20 && buf[asciiLen] <= 0x7E)
                asciiLen++;
            if (asciiLen >= 4)
                return Encoding.ASCII.GetString(buf, 0, asciiLen);

            var sb = new StringBuilder(16);
            for (int i = 0; i + 1 < buf.Length; i += 2)
            {
                if (buf[i + 1] == 0 && buf[i] >= 0x20 && buf[i] <= 0x7E)
                    sb.Append((char)buf[i]);
                else
                    break;
            }
            return sb.Length >= 4 ? sb.ToString() : string.Empty;
        }

        private static string ExtractInlineAscii(byte[] buffer, int offset, int length)
        {
            int max = Math.Min(length, offset + 24);
            int count = 0;
            for (int i = offset; i < max; i++)
            {
                byte b = buffer[i];
                if (b >= 0x20 && b <= 0x7E) count++;
                else break;
            }

            if (count < 4) return string.Empty;
            return Encoding.ASCII.GetString(buffer, offset, count);
        }

        private static string FormatSafeFloat(float f)
        {
            if (!float.IsFinite(f)) return "NaN";
            float abs = Math.Abs(f);
            if (abs == 0f) return "0";
            if (abs < 0.0001f || abs > 1e9f) return "---";
            return Math.Abs(f - Math.Round(f)) < 0.0005f
                ? Math.Round(f).ToString("0", CultureInfo.InvariantCulture)
                : f.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string FormatSafeDouble(double d)
        {
            if (!double.IsFinite(d)) return "NaN";
            double abs = Math.Abs(d);
            if (abs == 0.0) return "0";
            if (abs < 0.0001 || abs > 1e10) return "---";
            return Math.Abs(d - Math.Round(d)) < 0.0005
                ? Math.Round(d).ToString("0", CultureInfo.InvariantCulture)
                : d.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private sealed class ExportField
        {
            public int Offset { get; init; }
            public int Size { get; init; }
            public string CppType { get; init; } = "int32_t";
            public string CsType { get; init; } = "int";
            public string Name { get; init; } = string.Empty;
            public string Comment { get; init; } = string.Empty;
        }

        public string GenerateCppStruct(string structName, IReadOnlyList<WatchEntry>? namedEntries = null)
        {
            string safeName = SanitizeIdentifier(structName, $"Struct_{BaseAddress:X}");
            List<ExportField> fields = BuildExportFields(namedEntries);
            int totalSize = Math.Max(ByteSize, fields.Count > 0 ? fields[^1].Offset + fields[^1].Size : ByteSize);

            var sb = new StringBuilder(2048);
            sb.AppendLine($"// Generated by ByteTools | Base: 0x{BaseAddress:X} | Size: 0x{totalSize:X}");
            sb.AppendLine("#pragma once");
            sb.AppendLine("#include <cstdint>");
            sb.AppendLine();
            sb.AppendLine($"struct {safeName}");
            sb.AppendLine("{");

            int cursor = 0;
            for (int i = 0; i < fields.Count; i++)
            {
                ExportField f = fields[i];
                if (f.Offset < cursor) continue;

                if (f.Offset > cursor)
                {
                    int pad = f.Offset - cursor;
                    sb.AppendLine($"    uint8_t pad_{cursor:X4}[0x{pad:X}]; // 0x{cursor:X4}");
                    cursor = f.Offset;
                }

                string comment = string.IsNullOrEmpty(f.Comment) ? $"// 0x{f.Offset:X4}" : $"// 0x{f.Offset:X4} ({f.Comment})";
                if (f.CppType.StartsWith("char[", StringComparison.Ordinal))
                    sb.AppendLine($"    char {f.Name}[{f.Size}]; {comment}");
                else
                    sb.AppendLine($"    {f.CppType} {f.Name}; {comment}");

                cursor = f.Offset + f.Size;
            }

            if (totalSize > cursor)
            {
                int tailPad = totalSize - cursor;
                sb.AppendLine($"    uint8_t pad_{cursor:X4}[0x{tailPad:X}]; // 0x{cursor:X4}");
            }

            sb.AppendLine($"}}; // Size: 0x{totalSize:X}");
            sb.AppendLine($"static_assert(sizeof({safeName}) == 0x{totalSize:X}, \"{safeName} size mismatch\");");
            return sb.ToString();
        }

        public string GenerateCSharpStruct(string structName, IReadOnlyList<WatchEntry>? namedEntries = null)
        {
            string safeName = SanitizeIdentifier(structName, $"Struct_{BaseAddress:X}");
            List<ExportField> fields = BuildExportFields(namedEntries);
            int totalSize = Math.Max(ByteSize, fields.Count > 0 ? fields[^1].Offset + fields[^1].Size : ByteSize);

            var sb = new StringBuilder(2048);
            sb.AppendLine($"// Generated by ByteTools | Base: 0x{BaseAddress:X} | Size: 0x{totalSize:X}");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Runtime.InteropServices;");
            sb.AppendLine();
            sb.AppendLine($"[StructLayout(LayoutKind.Explicit, Size = 0x{totalSize:X})]");
            sb.AppendLine($"public unsafe struct {safeName}");
            sb.AppendLine("{");

            int cursor = 0;
            for (int i = 0; i < fields.Count; i++)
            {
                ExportField f = fields[i];
                if (f.Offset < cursor) continue;

                string comment = string.IsNullOrEmpty(f.Comment) ? $"// 0x{f.Offset:X4}" : $"// 0x{f.Offset:X4} ({f.Comment})";
                if (f.CsType == "fixed byte")
                    sb.AppendLine($"    [FieldOffset(0x{f.Offset:X})] public fixed byte {f.Name}[{f.Size}]; {comment}");
                else
                    sb.AppendLine($"    [FieldOffset(0x{f.Offset:X})] public {f.CsType} {f.Name}; {comment}");

                cursor = f.Offset + f.Size;
            }

            sb.AppendLine("}");
            return sb.ToString();
        }

        private List<ExportField> BuildExportFields(IReadOnlyList<WatchEntry>? namedEntries)
        {
            var fields = new List<ExportField>();
            if (Rows.Count == 0 || BaseAddress < 0x10000UL) return fields;

            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var occupied = new HashSet<int>();
            int ptrSize = _process.PointerSize;

            if (namedEntries is not null)
            {
                ulong endAddr = BaseAddress + (ulong)ByteSize;
                for (int i = 0; i < namedEntries.Count; i++)
                {
                    WatchEntry e = namedEntries[i];
                    if (e.CurrentAddress < BaseAddress || e.CurrentAddress >= endAddr) continue;

                    int off = (int)(e.CurrentAddress - BaseAddress);
                    int sz = ValueCodec.GetByteSize(e.ValueType);
                    if (sz <= 0 || off + sz > ByteSize) continue;

                    (string cppType, string csType) = e.ValueType switch
                    {
                        ScanValueType.Byte => ("uint8_t", "byte"),
                        ScanValueType.Int16 => ("int16_t", "short"),
                        ScanValueType.Int32 or ScanValueType.ScaledInt32x100 or ScanValueType.ScaledInt32x1000 => ("int32_t", "int"),
                        ScanValueType.Int64 => ("int64_t", "long"),
                        ScanValueType.Float => ("float", "float"),
                        ScanValueType.Double => ("double", "double"),
                        _ => ("int32_t", "int")
                    };

                    string fname = MakeUniqueIdentifier(SanitizeIdentifier(e.Label, $"field_{off:X4}"), usedNames);
                    fields.Add(new ExportField
                    {
                        Offset = off,
                        Size = sz,
                        CppType = cppType,
                        CsType = csType,
                        Name = fname,
                        Comment = $"Table: {e.CurrentValue}"
                    });

                    for (int b = off; b < off + sz; b++) occupied.Add(b);
                }
            }

            for (int r = 0; r < Rows.Count; r++)
            {
                DissectRow row = Rows[r];
                int off = row.Offset;
                if (occupied.Contains(off)) continue;

                if (row.HintTag == "VTABLE" || row.HintTag == "OBJECT PTR" || row.HintTag == "MOD PTR" || row.HintTag == "POINTER")
                {
                    if (off + ptrSize <= ByteSize && !RangeOccupied(occupied, off, ptrSize))
                    {
                        string baseName = row.HintTag == "VTABLE" ? "vtable" : $"ptr_{off:X4}";
                        fields.Add(new ExportField
                        {
                            Offset = off,
                            Size = ptrSize,
                            CppType = "void*",
                            CsType = "nint",
                            Name = MakeUniqueIdentifier(baseName, usedNames),
                            Comment = row.PointerOrString
                        });
                        for (int b = off; b < off + ptrSize; b++) occupied.Add(b);
                    }
                    continue;
                }

                if (row.HintTag == "ASCII")
                {
                    int strLen = Math.Max(4, Math.Min(32, (row.PointerOrString.Length - 2 + 3) & ~3));
                    if (off + strLen <= ByteSize && !RangeOccupied(occupied, off, strLen))
                    {
                        fields.Add(new ExportField
                        {
                            Offset = off,
                            Size = strLen,
                            CppType = $"char[{strLen}]",
                            CsType = "fixed byte",
                            Name = MakeUniqueIdentifier($"str_{off:X4}", usedNames),
                            Comment = row.PointerOrString
                        });
                        for (int b = off; b < off + strLen; b++) occupied.Add(b);
                    }
                    continue;
                }

                if (row.HintTag == "UE5 ATTR PAIR" || (row.FloatText != "---" && row.FloatText != "0" && row.FloatText != "NaN"))
                {
                    if (!RangeOccupied(occupied, off, 4))
                    {
                        string prefix = row.HintTag == "UE5 ATTR PAIR" ? "attr" : "flt";
                        fields.Add(new ExportField
                        {
                            Offset = off,
                            Size = 4,
                            CppType = "float",
                            CsType = "float",
                            Name = MakeUniqueIdentifier($"{prefix}_{off:X4}", usedNames),
                            Comment = $"live: {row.FloatText}"
                        });
                        for (int b = off; b < off + 4; b++) occupied.Add(b);
                    }
                    continue;
                }

                if (row.Int32Text != "0" && int.TryParse(row.Int32Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv) &&
                    iv >= -10_000_000 && iv <= 10_000_000 && !RangeOccupied(occupied, off, 4))
                {
                    fields.Add(new ExportField
                    {
                        Offset = off,
                        Size = 4,
                        CppType = "int32_t",
                        CsType = "int",
                        Name = MakeUniqueIdentifier($"i32_{off:X4}", usedNames),
                        Comment = $"live: {row.Int32Text}"
                    });
                    for (int b = off; b < off + 4; b++) occupied.Add(b);
                }
            }

            fields.Sort((a, b) => a.Offset.CompareTo(b.Offset));
            return fields;
        }

        private static bool RangeOccupied(HashSet<int> occupied, int offset, int size)
        {
            for (int b = offset; b < offset + size; b++)
            {
                if (occupied.Contains(b)) return true;
            }
            return false;
        }

        private static string SanitizeIdentifier(string? raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '_') sb.Append(c);
                else if (c == ' ' || c == '-' || c == '.') sb.Append('_');
            }
            if (sb.Length == 0) return fallback;
            if (char.IsDigit(sb[0])) sb.Insert(0, '_');
            return sb.ToString();
        }

        private static string MakeUniqueIdentifier(string baseName, HashSet<string> used)
        {
            if (used.Add(baseName)) return baseName;
            int idx = 2;
            while (!used.Add($"{baseName}_{idx}")) idx++;
            return $"{baseName}_{idx}";
        }
    }
}