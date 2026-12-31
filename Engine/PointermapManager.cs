#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public static class PointermapManager
    {
        private const uint FileMagic = 0x4D505642;
        private const ushort FormatVersion = 1;
        private const int MaxStringBytes = 4096;

        public static PointermapSummary SavePointermap(
            string filePath,
            string processName,
            ulong targetAddress,
            IReadOnlyList<PointerChain> chains)
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            DateTime createdUtc = DateTime.UtcNow;

            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
            using var bw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false);

            bw.Write(FileMagic);
            bw.Write(FormatVersion);
            bw.Write(processName ?? string.Empty);
            bw.Write(targetAddress);
            bw.Write(createdUtc.Ticks);
            bw.Write(chains.Count);

            for (int i = 0; i < chains.Count; i++)
            {
                PointerChain c = chains[i];
                bw.Write(c.AnchorKey ?? string.Empty);
                bw.Write(c.ModuleName ?? string.Empty);
                bw.Write(c.BaseOffset);
                bw.Write(c.Confidence);

                long[] offsets = c.Offsets ?? Array.Empty<long>();
                bw.Write(offsets.Length);
                for (int k = 0; k < offsets.Length; k++)
                    bw.Write(offsets[k]);
            }

            return new PointermapSummary
            {
                FilePath = filePath,
                ProcessName = processName ?? string.Empty,
                TargetAddress = targetAddress,
                ChainCount = chains.Count,
                CreatedUtc = createdUtc
            };
        }

        public static List<PointerChain> LoadPointermap(string filePath, out PointermapSummary summary)
        {
            summary = new PointermapSummary { FilePath = filePath };
            var chains = new List<PointerChain>();

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return chains;

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
            using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);

            if (fs.Length < 16) return chains;

            uint magic = br.ReadUInt32();
            ushort version = br.ReadUInt16();
            if (magic != FileMagic || version != FormatVersion)
                throw new InvalidDataException("Not a valid ByteTools Pointermap (.btptr) file.");

            summary.ProcessName = ReadBoundedString(br, fs, MaxStringBytes);
            summary.TargetAddress = br.ReadUInt64();
            long ticks = br.ReadInt64();
            if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
                throw new InvalidDataException("Pointermap timestamp is out of valid bounds.");
            summary.CreatedUtc = new DateTime(ticks, DateTimeKind.Utc);
            int count = br.ReadInt32();

            if (count < 0 || count > 2_000_000)
                throw new InvalidDataException("Pointermap chain count is out of valid bounds.");

            long maxPossible = Math.Max(0, (fs.Length - fs.Position) / 18);
            chains.Capacity = (int)Math.Min(count, maxPossible);
            for (int i = 0; i < count; i++)
            {
                string anchorKey = ReadBoundedString(br, fs, MaxStringBytes);
                string moduleName = ReadBoundedString(br, fs, MaxStringBytes);
                ulong baseOffset = br.ReadUInt64();
                int confidence = br.ReadInt32();
                int offLen = br.ReadInt32();

                if (offLen < 0 || offLen > 32)
                    throw new InvalidDataException("Corrupt offset depth in pointermap.");

                long[] offsets = offLen > 0 ? new long[offLen] : Array.Empty<long>();
                for (int k = 0; k < offLen; k++)
                    offsets[k] = br.ReadInt64();

                chains.Add(new PointerChain
                {
                    AnchorKey = anchorKey,
                    ModuleName = moduleName,
                    BaseOffset = baseOffset,
                    Confidence = confidence,
                    Offsets = offsets
                });
            }

            summary.ChainCount = chains.Count;
            return chains;
        }

        public static List<PointerChain> IntersectWithLiveTarget(
            string pointermapPath,
            ulong newTargetAddress,
            MemoryProcess process,
            out int originalCount,
            out int survivedCount)
        {
            originalCount = 0;
            survivedCount = 0;

            if (!process.IsAttached || newTargetAddress < 0x10000UL)
                return new List<PointerChain>();

            List<PointerChain> saved = LoadPointermap(pointermapPath, out _);
            originalCount = saved.Count;
            if (saved.Count == 0) return new List<PointerChain>();

            var survived = new List<PointerChain>();
            var dedupe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < saved.Count; i++)
            {
                PointerChain chain = saved[i];
                if (process.ResolvePointerChain(chain, out ulong resolved) && resolved == newTargetAddress)
                {
                    if (dedupe.Add(chain.FormatChain()))
                    {
                        chain.Confidence += 25;
                        chain.ResolvedAddress = resolved;
                        survived.Add(chain);
                    }
                }
            }

            survivedCount = survived.Count;
            return SortChains(survived, process.ProcessName + ".exe");
        }

        public static List<PointerChain> RescanPointermapByValue(
            string pointermapPath,
            ScanValueType valueType,
            double expectedValue,
            MemoryProcess process,
            bool looseFloat,
            out int originalCount)
        {
            originalCount = 0;
            if (!process.IsAttached) return new List<PointerChain>();

            List<PointerChain> saved = LoadPointermap(pointermapPath, out _);
            originalCount = saved.Count;
            if (saved.Count == 0) return new List<PointerChain>();

            var matched = new List<PointerChain>();
            var dedupe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < saved.Count; i++)
            {
                PointerChain chain = saved[i];
                if (!process.ResolvePointerChain(chain, out ulong resolved)) continue;
                if (!process.ReadValue(resolved, valueType, out double liveVal, out _)) continue;

                if (ValueCodec.MatchesExact(valueType, liveVal, expectedValue, looseFloat))
                {
                    if (dedupe.Add(chain.FormatChain()))
                    {
                        chain.Confidence += 15;
                        chain.ResolvedAddress = resolved;
                        chain.LastValidValue = ValueCodec.FormatNumber(valueType, liveVal);
                        matched.Add(chain);
                    }
                }
            }

            return SortChains(matched, process.ProcessName + ".exe");
        }

        public static List<PointerChain> IntersectTwoPointermaps(
            string mapPathA,
            string mapPathB,
            out int countA,
            out int countB)
        {
            List<PointerChain> listA = LoadPointermap(mapPathA, out PointermapSummary sumA);
            List<PointerChain> listB = LoadPointermap(mapPathB, out _);
            countA = listA.Count;
            countB = listB.Count;

            if (listA.Count == 0 || listB.Count == 0)
                return new List<PointerChain>();

            var keysB = new HashSet<string>(listB.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < listB.Count; i++)
                keysB.Add(BuildCanonicalKey(listB[i]));

            var intersection = new List<PointerChain>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < listA.Count; i++)
            {
                PointerChain c = listA[i];
                string key = BuildCanonicalKey(c);
                if (keysB.Contains(key) && seen.Add(key))
                {
                    c.Confidence += 25;
                    intersection.Add(c);
                }
            }

            string mainExe = string.IsNullOrWhiteSpace(sumA.ProcessName) ? string.Empty : sumA.ProcessName + ".exe";
            return SortChains(intersection, mainExe);
        }

        private static string ReadBoundedString(BinaryReader br, Stream stream, int maxBytes)
        {
            int byteLen = br.Read7BitEncodedInt();
            if (byteLen < 0 || byteLen > maxBytes || stream.Position + byteLen > stream.Length)
                throw new InvalidDataException("Corrupt or oversized string in pointermap.");
            if (byteLen == 0) return string.Empty;
            byte[] data = br.ReadBytes(byteLen);
            if (data.Length != byteLen)
                throw new InvalidDataException("Unexpected end of pointermap stream.");
            return Encoding.UTF8.GetString(data);
        }

        private static string BuildCanonicalKey(PointerChain c)
        {
            var sb = new StringBuilder(64);
            sb.Append(c.AnchorKey ?? string.Empty).Append('|')
              .Append(c.ModuleName ?? string.Empty).Append('|')
              .Append(c.BaseOffset.ToString("X"));

            for (int i = 0; i < c.Offsets.Length; i++)
                sb.Append('|').Append(c.Offsets[i].ToString("X"));

            return sb.ToString();
        }

        private static List<PointerChain> SortChains(List<PointerChain> chains, string mainExeName)
        {
            return chains
                .OrderByDescending(c => !string.IsNullOrWhiteSpace(c.AnchorKey))
                .ThenByDescending(c => !string.IsNullOrEmpty(mainExeName) &&
                                        c.ModuleName.Equals(mainExeName, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(c => c.Confidence)
                .ThenBy(c => c.Offsets.Length)
                .ThenBy(c => c.Offsets.Sum(o => Math.Abs(o)))
                .ToList();
        }
    }
}