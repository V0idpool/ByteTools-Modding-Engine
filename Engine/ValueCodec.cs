#nullable enable

using System;
using System.Buffers.Binary;
using System.Globalization;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public static class ValueCodec
    {
        public static int GetByteSize(ScanValueType type) => type switch
        {
            ScanValueType.Byte => 1,
            ScanValueType.Int16 => 2,
            ScanValueType.Int32 => 4,
            ScanValueType.Float => 4,
            ScanValueType.ScaledInt32x100 => 4,
            ScanValueType.ScaledInt32x1000 => 4,
            ScanValueType.Double => 8,
            ScanValueType.Int64 => 8,
            _ => 4
        };

        public static int GetAlignment(ScanValueType type) => type switch
        {
            ScanValueType.Byte => 1,
            ScanValueType.Int16 => 2,
            ScanValueType.Double => 4,
            ScanValueType.Int64 => 4,
            _ => 4
        };

        public static bool TryParseDouble(string input, out double value)
        {
            return double.TryParse(
                input.Trim(),
                NumberStyles.Float | NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture,
                out value) && double.IsFinite(value);
        }

        public static bool TryEncode(ScanValueType type, string input, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            if (!TryParseDouble(input, out double num)) return false;
            return TryEncodeNumber(type, num, out bytes);
        }

        public static bool TryEncodeNumber(ScanValueType type, double num, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            if (!double.IsFinite(num)) return false;

            switch (type)
            {
                case ScanValueType.Byte:
                    if (num < byte.MinValue || num > byte.MaxValue) return false;
                    bytes = new[] { (byte)Math.Round(num) };
                    return true;

                case ScanValueType.Int16:
                    if (num < short.MinValue || num > short.MaxValue) return false;
                    bytes = new byte[2];
                    BinaryPrimitives.WriteInt16LittleEndian(bytes, (short)Math.Round(num));
                    return true;

                case ScanValueType.Int32:
                    if (num < int.MinValue || num > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(num));
                    return true;

                case ScanValueType.Int64:
                    if (num < long.MinValue || num > long.MaxValue) return false;
                    bytes = new byte[8];
                    BinaryPrimitives.WriteInt64LittleEndian(bytes, (long)Math.Round(num));
                    return true;

                case ScanValueType.Float:
                    bytes = new byte[4];
                    BinaryPrimitives.WriteSingleLittleEndian(bytes, (float)num);
                    return true;

                case ScanValueType.Double:
                    bytes = new byte[8];
                    BinaryPrimitives.WriteDoubleLittleEndian(bytes, num);
                    return true;

                case ScanValueType.ScaledInt32x100:
                    double scaled100 = num * 100.0;
                    if (scaled100 < int.MinValue || scaled100 > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(scaled100));
                    return true;

                case ScanValueType.ScaledInt32x1000:
                    double scaled1000 = num * 1000.0;
                    if (scaled1000 < int.MinValue || scaled1000 > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(scaled1000));
                    return true;

                default:
                    return false;
            }
        }

        public static bool TryDecodeToDouble(ScanValueType type, ReadOnlySpan<byte> data, out double value)
        {
            value = 0;
            int needed = GetByteSize(type);
            if (data.Length < needed) return false;

            switch (type)
            {
                case ScanValueType.Byte:
                    value = data[0];
                    return true;

                case ScanValueType.Int16:
                    value = BinaryPrimitives.ReadInt16LittleEndian(data);
                    return true;

                case ScanValueType.Int32:
                    value = BinaryPrimitives.ReadInt32LittleEndian(data);
                    return true;

                case ScanValueType.Int64:
                    value = BinaryPrimitives.ReadInt64LittleEndian(data);
                    return true;

                case ScanValueType.Float:
                    float f = BinaryPrimitives.ReadSingleLittleEndian(data);
                    if (!float.IsFinite(f)) return false;
                    value = f;
                    return true;

                case ScanValueType.Double:
                    double d = BinaryPrimitives.ReadDoubleLittleEndian(data);
                    if (!double.IsFinite(d)) return false;
                    value = d;
                    return true;

                case ScanValueType.ScaledInt32x100:
                    value = BinaryPrimitives.ReadInt32LittleEndian(data) / 100.0;
                    return true;

                case ScanValueType.ScaledInt32x1000:
                    value = BinaryPrimitives.ReadInt32LittleEndian(data) / 1000.0;
                    return true;

                default:
                    return false;
            }
        }

        public static ulong PackBits(ReadOnlySpan<byte> slice)
        {
            ulong bits = 0;
            int len = Math.Min(slice.Length, 8);
            for (int i = 0; i < len; i++)
                bits |= (ulong)slice[i] << (i * 8);
            return bits;
        }

        public static void UnpackBits(ulong bits, Span<byte> dst)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(dst, bits);
        }

        public static string FormatValue(ScanValueType type, ReadOnlySpan<byte> data)
        {
            if (!TryDecodeToDouble(type, data, out double val)) return "N/A";
            return FormatNumber(type, val);
        }

        public static string FormatNumber(ScanValueType type, double val) => type switch
        {
            ScanValueType.Float or ScanValueType.Double => Math.Abs(val - Math.Round(val)) < 0.0005
                ? Math.Round(val).ToString("0", CultureInfo.InvariantCulture)
                : val.ToString("0.##", CultureInfo.InvariantCulture),
            ScanValueType.ScaledInt32x100 or ScanValueType.ScaledInt32x1000 => val.ToString("0.##", CultureInfo.InvariantCulture),
            _ => Math.Round(val).ToString("0", CultureInfo.InvariantCulture)
        };

        public static string GetShortTypeName(ScanValueType type) => type switch
        {
            ScanValueType.Int32 => "I32",
            ScanValueType.Float => "F32",
            ScanValueType.Double => "F64",
            ScanValueType.Int16 => "I16",
            ScanValueType.Int64 => "I64",
            ScanValueType.Byte => "U8",
            ScanValueType.ScaledInt32x100 => "I32x100",
            ScanValueType.ScaledInt32x1000 => "I32x1K",
            _ => "RAW"
        };

        public static bool MatchesExact(ScanValueType type, double actual, double target, bool looseFloat)
        {
            if (!double.IsFinite(actual)) return false;

            if (type == ScanValueType.Float || type == ScanValueType.Double)
            {
                if (!looseFloat) return Math.Abs(actual - target) <= 0.015;
                return actual >= target - 0.55 && actual < target + 1.0;
            }

            if (type == ScanValueType.ScaledInt32x100 || type == ScanValueType.ScaledInt32x1000)
                return Math.Abs(actual - target) <= 0.05;

            return Math.Abs(actual - Math.Round(target)) < 0.0001;
        }

        public static double ComputeNudgeTarget(ScanValueType type, double current)
        {
            if (type == ScanValueType.Byte)
                return current > 1 ? current - 1 : current + 1;
            return current > 1.0 ? current - 1.0 : current + 1.0;
        }

        public static bool TryDecodeCustom(CustomTransformConfig cfg, ReadOnlySpan<byte> data, out double value)
        {
            value = 0;
            if (data.Length < 4 || cfg is null || !cfg.IsActive) return false;

            switch (cfg.Mode)
            {
                case CustomTransformMode.ScaledX10:
                    value = BinaryPrimitives.ReadInt32LittleEndian(data) / 10.0;
                    return true;

                case CustomTransformMode.ScaledX100:
                    value = BinaryPrimitives.ReadInt32LittleEndian(data) / 100.0;
                    return true;

                case CustomTransformMode.ScaledX1000:
                    value = BinaryPrimitives.ReadInt32LittleEndian(data) / 1000.0;
                    return true;

                case CustomTransformMode.BigEndianInt32:
                    value = BinaryPrimitives.ReadInt32BigEndian(data);
                    return true;

                case CustomTransformMode.BigEndianFloat:
                    float bf = BinaryPrimitives.ReadSingleBigEndian(data);
                    if (!float.IsFinite(bf)) return false;
                    value = bf;
                    return true;

                case CustomTransformMode.LinearAxPlusB:
                    if (Math.Abs(cfg.FactorA) < 1e-9) return false;
                    int rawLin = BinaryPrimitives.ReadInt32LittleEndian(data);
                    value = (rawLin - cfg.OffsetB) / cfg.FactorA;
                    return double.IsFinite(value);

                case CustomTransformMode.XorConstant:
                    uint rawX = BinaryPrimitives.ReadUInt32LittleEndian(data);
                    value = unchecked((int)(rawX ^ cfg.XorKey));
                    return true;

                default:
                    return false;
            }
        }

        public static bool TryEncodeCustom(CustomTransformConfig cfg, double logicalValue, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            if (cfg is null || !cfg.IsActive || !double.IsFinite(logicalValue)) return false;

            switch (cfg.Mode)
            {
                case CustomTransformMode.ScaledX10:
                    double s10 = logicalValue * 10.0;
                    if (s10 < int.MinValue || s10 > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(s10));
                    return true;

                case CustomTransformMode.ScaledX100:
                    double s100 = logicalValue * 100.0;
                    if (s100 < int.MinValue || s100 > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(s100));
                    return true;

                case CustomTransformMode.ScaledX1000:
                    double s1000 = logicalValue * 1000.0;
                    if (s1000 < int.MinValue || s1000 > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(s1000));
                    return true;

                case CustomTransformMode.BigEndianInt32:
                    if (logicalValue < int.MinValue || logicalValue > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32BigEndian(bytes, (int)Math.Round(logicalValue));
                    return true;

                case CustomTransformMode.BigEndianFloat:
                    bytes = new byte[4];
                    BinaryPrimitives.WriteSingleBigEndian(bytes, (float)logicalValue);
                    return true;

                case CustomTransformMode.LinearAxPlusB:
                    double encodedLin = (logicalValue * cfg.FactorA) + cfg.OffsetB;
                    if (encodedLin < int.MinValue || encodedLin > int.MaxValue) return false;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Math.Round(encodedLin));
                    return true;

                case CustomTransformMode.XorConstant:
                    if (logicalValue < int.MinValue || logicalValue > int.MaxValue) return false;
                    uint encXor = unchecked((uint)(int)Math.Round(logicalValue)) ^ cfg.XorKey;
                    bytes = new byte[4];
                    BinaryPrimitives.WriteUInt32LittleEndian(bytes, encXor);
                    return true;

                default:
                    return false;
            }
        }

        public static bool MatchesCustomExact(CustomTransformConfig cfg, double actual, double target, bool looseFloat)
        {
            if (!double.IsFinite(actual)) return false;

            if (cfg.Mode == CustomTransformMode.BigEndianFloat)
            {
                if (!looseFloat) return Math.Abs(actual - target) <= 0.015;
                return actual >= target - 0.55 && actual < target + 1.0;
            }

            if (cfg.Mode is CustomTransformMode.ScaledX10 or CustomTransformMode.ScaledX100 or CustomTransformMode.ScaledX1000)
                return Math.Abs(actual - target) <= 0.06;

            return Math.Abs(actual - target) <= 0.001;
        }

        public static string FormatCustomValue(CustomTransformConfig cfg, ReadOnlySpan<byte> data)
        {
            if (!TryDecodeCustom(cfg, data, out double val)) return "N/A";
            return cfg.Mode is CustomTransformMode.BigEndianInt32 or CustomTransformMode.XorConstant
                ? Math.Round(val).ToString("0", CultureInfo.InvariantCulture)
                : FormatNumber(ScanValueType.Float, val);
        }

    }
}