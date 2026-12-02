#nullable enable

using System;

namespace ByteTools_Modding_Engine.Engine
{
    public static class X64LengthDecoder
    {
        public static bool TryComputeSafeStealLength(
            ReadOnlySpan<byte> code,
            int startOffset,
            int minBytes,
            out int stolenLength,
            ulong baseRip = 0x140000000UL,
            int bitness = 64)
        {
            byte[] copy = code.ToArray();
            return X64InstructionEngine.TryComputeStealInstructions(
                copy, startOffset, baseRip, minBytes, bitness, out stolenLength, out _);
        }
    }
}