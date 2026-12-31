#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Iced.Intel;
using Decoder = Iced.Intel.Decoder;

namespace ByteTools_Modding_Engine.Engine
{
    public static class X64InstructionEngine
    {
        private sealed class ByteListCodeWriter : CodeWriter
        {
            public readonly List<byte> Bytes = new(64);
            public override void WriteByte(byte value) => Bytes.Add(value);
        }

        private static IntelFormatter CreateFormatter()
        {
            var fmt = new IntelFormatter();
            fmt.Options.HexPrefix = "0x";
            fmt.Options.HexSuffix = null;
            fmt.Options.UppercaseHex = true;
            fmt.Options.SpaceAfterOperandSeparator = true;
            fmt.Options.FirstOperandCharIndex = 8;
            return fmt;
        }

        public static bool TryComputeStealInstructions(
            byte[] code,
            int startOffset,
            ulong baseRip,
            int minBytes,
            int bitness,
            out int stolenLength,
            out Instruction[] instructions)
        {
            stolenLength = 0;
            instructions = Array.Empty<Instruction>();

            if (startOffset < 0 || startOffset >= code.Length || minBytes <= 0)
                return false;

            int avail = code.Length - startOffset;
            if (avail < minBytes) return false;

            var reader = new ByteArrayCodeReader(code, startOffset, avail);
            var decoder = Decoder.Create(bitness, reader, baseRip);
            var list = new List<Instruction>(8);
            int total = 0;

            while (total < minBytes)
            {
                if (!reader.CanReadByte) return false;
                decoder.Decode(out Instruction instr);

                if (instr.IsInvalid || instr.Length <= 0)
                    return false;

                if (instr.FlowControl == FlowControl.Return ||
                    instr.FlowControl == FlowControl.Interrupt ||
                    instr.FlowControl == FlowControl.Exception)
                {
                    return false;
                }

                list.Add(instr);
                total += instr.Length;

                if (total < minBytes &&
                    (instr.FlowControl == FlowControl.UnconditionalBranch ||
                     instr.FlowControl == FlowControl.IndirectBranch))
                {
                    return false;
                }

                if (total > 28)
                    return false;
            }

            stolenLength = total;
            instructions = list.ToArray();
            return true;
        }

        public static bool TryRelocateInstructions(
            Instruction[] instructions,
            ulong targetRip,
            int bitness,
            out byte[] relocatedBytes,
            out string error)
        {
            relocatedBytes = Array.Empty<byte>();
            error = string.Empty;

            if (instructions.Length == 0)
            {
                error = "No instructions to relocate.";
                return false;
            }

            var writer = new ByteListCodeWriter();
            var block = new InstructionBlock(writer, instructions, targetRip);
            bool ok = BlockEncoder.TryEncode(bitness, block, out string? errMsg, out _, BlockEncoderOptions.None);
            if (!ok)
            {
                error = errMsg ?? "BlockEncoder relocation failed.";
                return false;
            }

            relocatedBytes = writer.Bytes.ToArray();
            return relocatedBytes.Length > 0;
        }

        public static bool TryDisassembleSingle(
            byte[] code,
            int offset,
            ulong rip,
            int bitness,
            out string text,
            out int length,
            out string rawHex)
        {
            text = string.Empty;
            length = 0;
            rawHex = string.Empty;

            if (offset < 0 || offset >= code.Length) return false;

            var reader = new ByteArrayCodeReader(code, offset, code.Length - offset);
            var decoder = Decoder.Create(bitness, reader, rip);
            if (!reader.CanReadByte) return false;

            decoder.Decode(out Instruction instr);
            if (instr.IsInvalid || instr.Length <= 0) return false;

            var fmt = CreateFormatter();
            var output = new StringOutput();
            fmt.Format(in instr, output);

            text = output.ToStringAndReset();
            length = instr.Length;
            rawHex = FormatBytesHex(code, offset, instr.Length);
            return true;
        }

        public static List<string> DisassembleContextWindow(
            byte[] buffer,
            ulong bufferStartIp,
            ulong focusIp,
            int bitness,
            int maxBefore = 8,
            int maxAfter = 6)
        {
            var result = new List<string>(maxBefore + maxAfter + 2);
            if (buffer.Length == 0 || focusIp < bufferStartIp || focusIp >= bufferStartIp + (ulong)buffer.Length)
                return result;

            int focusOffset = (int)(focusIp - bufferStartIp);
            var fmt = CreateFormatter();
            var output = new StringOutput();

            var beforeLines = new List<string>();
            int bestStart = focusOffset;
            for (int tryOff = Math.Max(0, focusOffset - 48); tryOff < focusOffset; tryOff++)
            {
                var probeReader = new ByteArrayCodeReader(buffer, tryOff, focusOffset - tryOff);
                var probeDecoder = Decoder.Create(bitness, probeReader, bufferStartIp + (ulong)tryOff);
                var temp = new List<Instruction>(16);
                bool clean = true;

                while (probeDecoder.IP < focusIp && probeReader.CanReadByte)
                {
                    probeDecoder.Decode(out Instruction ins);
                    if (ins.IsInvalid || ins.Length <= 0)
                    {
                        clean = false;
                        break;
                    }
                    temp.Add(ins);
                }

                if (clean && probeDecoder.IP == focusIp)
                {
                    bestStart = tryOff;
                    int skip = Math.Max(0, temp.Count - maxBefore);
                    for (int i = skip; i < temp.Count; i++)
                    {
                        Instruction ins = temp[i];
                        fmt.Format(in ins, output);
                        string asm = output.ToStringAndReset();
                        beforeLines.Add($"  0x{ins.IP:X}  {asm}");
                    }
                    break;
                }
            }

            result.AddRange(beforeLines);

            var afterReader = new ByteArrayCodeReader(buffer, focusOffset, buffer.Length - focusOffset);
            var afterDecoder = Decoder.Create(bitness, afterReader, focusIp);
            int decodedAfter = 0;

            while (afterReader.CanReadByte && decodedAfter <= maxAfter)
            {
                afterDecoder.Decode(out Instruction ins);
                if (ins.IsInvalid || ins.Length <= 0) break;

                fmt.Format(in ins, output);
                string asm = output.ToStringAndReset();
                string marker = ins.IP == focusIp ? ">>" : "  ";
                result.Add($"{marker}0x{ins.IP:X}  {asm}");
                decodedAfter++;
            }

            return result;
        }

        public static string FormatBytesHex(byte[] data, int offset, int length)
        {
            if (length <= 0 || offset < 0 || offset + length > data.Length)
                return string.Empty;

            var sb = new StringBuilder(length * 3);
            for (int i = 0; i < length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(data[offset + i].ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}