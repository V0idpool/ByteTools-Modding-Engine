#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ByteTools_Modding_Engine.Models;
using Iced.Intel;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class DisasmLine
    {
        public ulong Address { get; init; }
        public string ModuleLabel { get; init; } = string.Empty;
        public byte[] Bytes { get; init; } = Array.Empty<byte>();
        public string BytesHex { get; init; } = string.Empty;
        public string InstructionText { get; init; } = string.Empty;
        public string Comment { get; init; } = string.Empty;
        public ulong BranchOrRipTarget { get; init; }
        public bool IsBranchOrCall { get; init; }
        public bool IsPatched { get; init; }
    }

    public sealed class InlineCodePatch
    {
        public ulong Address { get; init; }
        public byte[] OriginalBytes { get; init; } = Array.Empty<byte>();
        public byte[] PatchedBytes { get; init; } = Array.Empty<byte>();
        public string Description { get; init; } = string.Empty;
    }

    public sealed class LiveMemoryPatcher
    {
        private readonly MemoryProcess _process;
        private readonly CodeCaveManager? _caveManager;
        private readonly Dictionary<ulong, InlineCodePatch> _patches = new();
        private readonly List<ulong> _patchOrder = new();
        private readonly object _sync = new();

        public int ActivePatchCount
        {
            get { lock (_sync) return _patches.Count; }
        }

        public LiveMemoryPatcher(MemoryProcess process, CodeCaveManager? caveManager = null)
        {
            _process = process;
            _caveManager = caveManager;
        }

        public List<DisasmLine> DisassembleAt(ulong startAddress, int lineCount = 40)
        {
            var lines = new List<DisasmLine>(lineCount);
            if (!_process.IsAttached || startAddress < 0x10000UL || lineCount <= 0)
                return lines;

            int maxBytes = Math.Clamp(lineCount * 15, 64, 4096);
            byte[] buf = new byte[maxBytes];
            if (!_process.ReadBytes(startAddress, buf, buf.Length, out int read) || read == 0)
                return lines;

            int bitness = _process.Is64Bit ? 64 : 32;
            var reader = new ByteArrayCodeReader(buf, 0, read);
            var decoder = Iced.Intel.Decoder.Create(bitness, reader, startAddress);
            var formatter = new IntelFormatter();
            formatter.Options.UppercaseHex = true;
            formatter.Options.HexPrefix = "0x";
            formatter.Options.HexSuffix = null;
            formatter.Options.SpaceAfterOperandSeparator = true;
            var output = new StringOutput();

            List<(ulong Start, ulong End)> patchedRanges;
            lock (_sync)
            {
                patchedRanges = _patches.Values
                    .Select(p => (p.Address, p.Address + (ulong)p.PatchedBytes.Length))
                    .ToList();
            }

            while (lines.Count < lineCount && decoder.IP < startAddress + (ulong)read)
            {
                ulong ip = decoder.IP;
                decoder.Decode(out Instruction instr);

                int len = Math.Max(1, instr.Length);
                int off = (int)(ip - startAddress);
                if (off < 0 || off + len > read) break;

                byte[] raw = new byte[len];
                Buffer.BlockCopy(buf, off, raw, 0, len);

                formatter.Format(instr, output);
                string asm = output.ToStringAndReset();

                ulong target = 0;
                bool isBranch = false;
                string comment = string.Empty;

                if (instr.FlowControl is FlowControl.Call or FlowControl.UnconditionalBranch or FlowControl.ConditionalBranch)
                {
                    if (instr.NearBranchTarget >= 0x10000UL)
                    {
                        target = instr.NearBranchTarget;
                        isBranch = true;
                        comment = FormatSymbolOrHex(target);
                    }
                }
                else if (instr.IsIPRelativeMemoryOperand)
                {
                    target = instr.IPRelativeMemoryAddress;
                    comment = FormatRipPreview(target);
                }

                ModuleEntry? mod = _process.FindModuleContaining(ip);
                string modLabel = mod is not null ? $"{mod.Name}+0x{ip - mod.BaseAddress:X}" : string.Empty;

                ulong instrEnd = ip + (ulong)len;
                bool isPatched = patchedRanges.Any(r => r.Start < instrEnd && r.End > ip);

                lines.Add(new DisasmLine
                {
                    Address = ip,
                    ModuleLabel = modLabel,
                    Bytes = raw,
                    BytesHex = FormatBytesCompact(raw),
                    InstructionText = asm,
                    Comment = comment,
                    BranchOrRipTarget = target,
                    IsBranchOrCall = isBranch,
                    IsPatched = isPatched
                });
            }

            return lines;
        }

        public ulong StepAddressBack(ulong currentAddress, int instructionCount = 1)
        {
            if (!_process.IsAttached || currentAddress <= 0x10040UL)
                return currentAddress;

            int backWindow = Math.Clamp(instructionCount * 15 + 64, 64, 512);
            ulong probeStart = currentAddress > (ulong)backWindow ? currentAddress - (ulong)backWindow : 0x10000UL;
            int byteLen = (int)(currentAddress - probeStart);
            byte[] buf = new byte[byteLen];

            if (!_process.ReadBytes(probeStart, buf, byteLen, out int read) || read < 2)
                return currentAddress > 1 ? currentAddress - 1 : currentAddress;

            int bitness = _process.Is64Bit ? 64 : 32;

            for (int skew = 0; skew < 15 && skew < read; skew++)
            {
                var reader = new ByteArrayCodeReader(buf, skew, read - skew);
                var decoder = Iced.Intel.Decoder.Create(bitness, reader, probeStart + (ulong)skew);
                var addrs = new List<ulong>(64);

                while (decoder.IP < currentAddress)
                {
                    addrs.Add(decoder.IP);
                    decoder.Decode(out Instruction instr);
                    if (instr.IsInvalid || instr.Length <= 0) break;
                }

                if (decoder.IP == currentAddress && addrs.Count > 0)
                {
                    int targetIdx = Math.Max(0, addrs.Count - Math.Max(1, instructionCount));
                    return addrs[targetIdx];
                }
            }

            return currentAddress > 1 ? currentAddress - 1 : currentAddress;
        }

        public bool NopInstruction(ulong address, int length, out string message)
        {
            if (length <= 0 || length > 32)
            {
                message = "INVALID INSTRUCTION LENGTH";
                return false;
            }

            byte[] nops = new byte[length];
            Array.Fill(nops, (byte)0x90);
            return ApplyPatch(address, nops, $"NOP ({length}B)", out message);
        }

        public bool AssembleAndPatch(
            ulong address,
            int originalInstructionLength,
            string input,
            bool autoPadNops,
            out string message)
        {
            message = string.Empty;
            if (!_process.IsAttached || address < 0x10000UL)
            {
                message = "PROCESS NOT ATTACHED";
                return false;
            }

            if (!TryCompileInlineInput(address, input, out byte[] compiled, out string err))
            {
                message = err;
                return false;
            }

            int targetLen = originalInstructionLength;
            if (compiled.Length > targetLen)
            {
                List<DisasmLine> spanned = DisassembleAt(address, 8);
                int covered = 0;
                foreach (DisasmLine line in spanned)
                {
                    covered += line.Bytes.Length;
                    if (covered >= compiled.Length) break;
                }
                targetLen = Math.Max(compiled.Length, covered);
            }

            if (!autoPadNops && targetLen > compiled.Length)
            {
                message = "Patch crosses an instruction boundary; enable auto-NOP padding.";
                return false;
            }

            byte[] finalBytes = compiled;
            if (autoPadNops && targetLen > compiled.Length)
            {
                finalBytes = new byte[targetLen];
                Buffer.BlockCopy(compiled, 0, finalBytes, 0, compiled.Length);
                for (int i = compiled.Length; i < targetLen; i++)
                    finalBytes[i] = 0x90;
            }

            return ApplyPatch(address, finalBytes, input.Trim(), out message);
        }

        public bool ApplyPatch(ulong address, byte[] newBytes, string description, out string message)
        {
            message = string.Empty;
            if (!_process.IsAttached || address < 0x10000UL || newBytes.Length == 0 ||
                unchecked(address + (ulong)newBytes.Length) < address)
            {
                message = "Invalid patch parameters.";
                return false;
            }

            lock (_sync)
            {
                ulong end = address + (ulong)newBytes.Length;
                foreach (InlineCodePatch p in _patches.Values)
                {
                    if (p.Address < end && p.Address + (ulong)p.PatchedBytes.Length > address)
                    {
                        message = $"Overlaps existing patch at 0x{p.Address:X} ({p.PatchedBytes.Length}B) - revert it first.";
                        return false;
                    }
                }
            }

            string rangeKey = $"inline:0x{address:X}";
            if (_caveManager is not null && !_caveManager.TryReservePatchRange(rangeKey, address, newBytes.Length, out message))
                return false;

            byte[]? original = _process.ReadBytesExact(address, newBytes.Length);
            if (original is null)
            {
                _caveManager?.ReleasePatchRange(rangeKey);
                message = $"Could not read original bytes at 0x{address:X}.";
                return false;
            }

            bool ok = _caveManager is not null
                ? _caveManager.PatchCodeSafe(address, newBytes, out message)
                : _process.WriteProtectedBytes(address, newBytes);

            if (!ok)
            {
                _caveManager?.ReleasePatchRange(rangeKey);
                if (string.IsNullOrEmpty(message)) message = $"Write failed at 0x{address:X}.";
                return false;
            }

            lock (_sync)
            {
                _patches[address] = new InlineCodePatch
                {
                    Address = address,
                    OriginalBytes = original,
                    PatchedBytes = (byte[])newBytes.Clone(),
                    Description = description
                };
                _patchOrder.Add(address);
            }

            message = $"Patched 0x{address:X} ({newBytes.Length}B) -> {FormatBytesCompact(newBytes)}";
            return true;
        }

        public bool RevertPatchAt(ulong address, out string message)
        {
            message = string.Empty;
            InlineCodePatch? patch;
            lock (_sync) _patches.TryGetValue(address, out patch);

            if (patch is null)
            {
                message = $"No saved patch at 0x{address:X}.";
                return false;
            }

            bool ok = _caveManager is not null
                ? _caveManager.PatchCodeSafe(patch.Address, patch.OriginalBytes, out message)
                : _process.WriteProtectedBytes(patch.Address, patch.OriginalBytes);

            if (!ok)
            {
                if (string.IsNullOrEmpty(message)) message = $"Failed restoring original bytes at 0x{address:X}.";
                return false;
            }

            lock (_sync)
            {
                _patches.Remove(address);
                _patchOrder.Remove(address);
            }
            _caveManager?.ReleasePatchRange($"inline:0x{address:X}");

            message = $"Restored 0x{address:X} ({patch.OriginalBytes.Length}B).";
            return true;
        }

        public int RevertAllPatches()
        {
            List<InlineCodePatch> ordered;
            lock (_sync)
            {
                ordered = new List<InlineCodePatch>(_patchOrder.Count);
                for (int i = _patchOrder.Count - 1; i >= 0; i--)
                {
                    if (_patches.TryGetValue(_patchOrder[i], out InlineCodePatch? p))
                        ordered.Add(p);
                }
            }

            int restored = 0;
            foreach (InlineCodePatch p in ordered)
            {
                bool ok = _process.IsAttached && (_caveManager is not null
                    ? _caveManager.PatchCodeSafe(p.Address, p.OriginalBytes, out _)
                    : _process.WriteProtectedBytes(p.Address, p.OriginalBytes));

                if (ok)
                {
                    lock (_sync)
                    {
                        _patches.Remove(p.Address);
                        _patchOrder.Remove(p.Address);
                    }
                    _caveManager?.ReleasePatchRange($"inline:0x{p.Address:X}");
                    restored++;
                }
            }
            return restored;
        }

        private bool TryCompileInlineInput(ulong ip, string raw, out byte[] bytes, out string error)
        {
            bytes = Array.Empty<byte>();
            error = string.Empty;
            string s = (raw ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(s))
            {
                error = "ENTER HEX BYTES (E.G. 90 90) OR AN INSTRUCTION (E.G. NOP, RET, JMP 0x...)";
                return false;
            }

            if (TryParseHexByteList(s, out bytes))
                return true;

            string lower = s.ToLowerInvariant().Trim();
            if (lower == "nop") { bytes = new byte[] { 0x90 }; return true; }
            if (lower == "ret") { bytes = new byte[] { 0xC3 }; return true; }
            if (lower == "int3") { bytes = new byte[] { 0xCC }; return true; }
            if (lower == "xor eax, eax" || lower == "xor rax, rax") { bytes = new byte[] { 0x31, 0xC0 }; return true; }
            if (lower == "xor ecx, ecx") { bytes = new byte[] { 0x31, 0xC9 }; return true; }
            if (lower == "xor edx, edx") { bytes = new byte[] { 0x31, 0xD2 }; return true; }
            if (lower == "xorps xmm0, xmm0") { bytes = new byte[] { 0x0F, 0x57, 0xC0 }; return true; }
            if (lower == "xorps xmm1, xmm1") { bytes = new byte[] { 0x0F, 0x57, 0xC9 }; return true; }

            if (lower.StartsWith("mov ", StringComparison.Ordinal))
            {
                string[] parts = lower[4..].Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && TryParseInt32Literal(parts[1], out int imm))
                {
                    byte? op = parts[0] switch
                    {
                        "eax" => 0xB8,
                        "ecx" => 0xB9,
                        "edx" => 0xBA,
                        "ebx" => 0xBB,
                        "esi" => 0xBE,
                        "edi" => 0xBF,
                        _ => null
                    };
                    if (op.HasValue)
                    {
                        bytes = new byte[5];
                        bytes[0] = op.Value;
                        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(1, 4), imm);
                        return true;
                    }
                }
            }

            string[] tokens = lower.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 2 && TryParseHexUlong(tokens[1], out ulong target))
            {
                string mnem = tokens[0];
                if (mnem is "jmp" or "call")
                {
                    long rel = unchecked((long)target - (long)(ip + 5));
                    if (rel >= int.MinValue && rel <= int.MaxValue)
                    {
                        bytes = new byte[5];
                        bytes[0] = mnem == "jmp" ? (byte)0xE9 : (byte)0xE8;
                        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(1, 4), (int)rel);
                        return true;
                    }
                }
                else
                {
                    byte? jcc2 = mnem switch
                    {
                        "je" or "jz" => 0x84,
                        "jne" or "jnz" => 0x85,
                        "jb" or "jc" => 0x82,
                        "jae" or "jnc" => 0x83,
                        "jbe" => 0x86,
                        "ja" => 0x87,
                        "jl" => 0x8C,
                        "jge" => 0x8D,
                        "jle" => 0x8E,
                        "jg" => 0x8F,
                        _ => null
                    };

                    if (jcc2.HasValue)
                    {
                        long rel = unchecked((long)target - (long)(ip + 6));
                        if (rel >= int.MinValue && rel <= int.MaxValue)
                        {
                            bytes = new byte[6];
                            bytes[0] = 0x0F;
                            bytes[1] = jcc2.Value;
                            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2, 4), (int)rel);
                            return true;
                        }
                    }
                }
            }

            error = "UNSUPPORTED SYNTAX - ENTER HEX BYTES (E.G. 90 90, B8 01 00 00 00 C3) OR NOP / RET / JMP / JCC / MOV R32, IMM";
            return false;
        }

        private string FormatSymbolOrHex(ulong address)
        {
            ModuleEntry? mod = _process.FindModuleContaining(address);
            return mod is not null ? $"{mod.Name}+0x{address - mod.BaseAddress:X}" : $"0x{address:X}";
        }

        private string FormatRipPreview(ulong address)
        {
            string sym = FormatSymbolOrHex(address);
            if (_process.ReadPointer(address, out ulong ptr) && _process.IsValidUserAddress(ptr))
                return $"[{sym}] -> 0x{ptr:X}";

            byte[]? fBytes = _process.ReadBytesExact(address, 4);
            if (fBytes is not null)
            {
                float f = BinaryPrimitives.ReadSingleLittleEndian(fBytes);
                int i = BinaryPrimitives.ReadInt32LittleEndian(fBytes);
                if (float.IsFinite(f) && Math.Abs(f) > 0.0001f && Math.Abs(f) < 1e7f)
                    return $"[{sym}] = {f:0.###}f (0x{i:X})";
                return $"[{sym}] = {i} (0x{i:X})";
            }

            return $"[{sym}]";
        }

        private static bool TryParseHexByteList(string text, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            string[] parts = text.Split(new[] { ' ', '\t', ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            var list = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? parts[i][2..] : parts[i];
                if (p.Length != 2 || !byte.TryParse(p, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out list[i]))
                    return false;
            }
            bytes = list;
            return true;
        }

        private static bool TryParseHexUlong(string text, out ulong val)
        {
            string clean = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
            return ulong.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val);
        }

        private static bool TryParseInt32Literal(string text, out int val)
        {
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val);
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
        }

        private static string FormatBytesCompact(byte[] raw)
        {
            var sb = new StringBuilder(raw.Length * 3);
            for (int i = 0; i < raw.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(raw[i].ToString("X2"));
            }
            return sb.ToString();
        }
    }
}