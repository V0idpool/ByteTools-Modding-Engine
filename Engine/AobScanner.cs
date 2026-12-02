#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class AobScanner
    {
        private readonly MemoryProcess _process;

        public AobScanner(MemoryProcess process)
        {
            _process = process;
        }

        public static bool TryParsePattern(string patternText, out byte[] bytes, out bool[] mask)
        {
            bytes = Array.Empty<byte>();
            mask = Array.Empty<bool>();
            if (string.IsNullOrWhiteSpace(patternText)) return false;

            string[] tokens = patternText.Split(new[] { ' ', '\t', ',', '-', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return false;

            byte[] parsed = new byte[tokens.Length];
            bool[] parsedMask = new bool[tokens.Length];
            bool hasConcreteByte = false;

            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i].Trim();
                if (tok == "?" || tok == "??" || tok == "*" || tok == "**")
                {
                    parsed[i] = 0;
                    parsedMask[i] = false;
                }
                else
                {
                    if (tok.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) tok = tok[2..];
                    if (!byte.TryParse(tok, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                        return false;

                    parsed[i] = b;
                    parsedMask[i] = true;
                    hasConcreteByte = true;
                }
            }

            if (!hasConcreteByte) return false;
            bytes = parsed;
            mask = parsedMask;
            return true;
        }

        public Task<List<ulong>> ScanModuleAsync(
            string moduleName,
            string patternText,
            int maxMatches = 32,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                var hits = new List<ulong>();
                if (!_process.IsAttached || ct.IsCancellationRequested) return hits;
                if (!TryParsePattern(patternText, out byte[] pattern, out bool[] mask)) return hits;

                ModuleEntry? mod = string.IsNullOrWhiteSpace(moduleName)
                    ? _process.Modules.FirstOrDefault()
                    : _process.GetModule(moduleName);

                if (mod is null || mod.Size == 0) return hits;

                ScanRange(mod.BaseAddress, mod.Size, pattern, mask, maxMatches, hits, progress, ct);
                if (!ct.IsCancellationRequested)
                    progress?.Report((100, $"AOB SCAN COMPLETE  |  {hits.Count} MATCH(ES)"));

                return hits;
            });
        }

        public Task<List<ulong>> ScanAllModulesAsync(
            string patternText,
            int maxMatches = 32,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                var hits = new List<ulong>();
                if (!_process.IsAttached || ct.IsCancellationRequested) return hits;
                if (!TryParsePattern(patternText, out byte[] pattern, out bool[] mask)) return hits;

                var regions = _process.QueryRegions(
                    writableOnly: false,
                    includeImages: true,
                    includeMapped: AppSettings.Current.ScanMappedMemory);

                long totalBytes = regions.Sum(r => (long)r.RegionSize);
                long doneBytes = 0;
                long lastReportMs = 0;

                for (int r = 0; r < regions.Count && hits.Count < maxMatches; r++)
                {
                    if (ct.IsCancellationRequested) break;
                    MemoryRegion reg = regions[r];
                    ScanRange(reg.BaseAddress, reg.RegionSize, pattern, mask, maxMatches, hits, null, ct);
                    doneBytes += (long)reg.RegionSize;

                    long now = Environment.TickCount64;
                    if (totalBytes > 0 && now - lastReportMs >= 100)
                    {
                        lastReportMs = now;
                        int pct = (int)Math.Clamp((doneBytes * 100L) / totalBytes, 0, 100);
                        progress?.Report((pct, $"AOB SCAN {pct}%  |  MATCHES: {hits.Count}"));
                    }
                }

                if (!ct.IsCancellationRequested)
                    progress?.Report((100, $"AOB SCAN COMPLETE  |  {hits.Count} MATCH(ES)"));

                return hits;
            });
        }

        public List<ulong> FindModulePatternMatches(
            string moduleName,
            string patternText,
            int maxMatches = 32,
            CancellationToken ct = default)
        {
            var hits = new List<ulong>();
            if (!_process.IsAttached || ct.IsCancellationRequested || string.IsNullOrWhiteSpace(patternText))
                return hits;
            if (!TryParsePattern(patternText, out byte[] pattern, out bool[] mask))
                return hits;

            ModuleEntry? mod = string.IsNullOrWhiteSpace(moduleName)
                ? _process.Modules.FirstOrDefault()
                : _process.GetModule(moduleName);

            if (mod is null)
            {
                _process.RefreshModules();
                mod = string.IsNullOrWhiteSpace(moduleName)
                    ? _process.Modules.FirstOrDefault()
                    : _process.GetModule(moduleName);
                if (mod is null || mod.Size == 0) return hits;
            }

            ScanRange(mod.BaseAddress, mod.Size, pattern, mask, maxMatches, hits, null, ct);
            return hits;
        }

        public bool ResolveSignature(AobSignature sig, out ulong resolvedAddress, CancellationToken ct = default)
        {
            resolvedAddress = 0;
            if (!_process.IsAttached || ct.IsCancellationRequested || string.IsNullOrWhiteSpace(sig.Pattern)) return false;

            List<ulong> hits = FindModulePatternMatches(sig.ModuleName, sig.Pattern, 1, ct);
            if (hits.Count == 0 || ct.IsCancellationRequested) return false;

            ulong matchAddr = hits[0];
            if (sig.RipRelativeOffset > 0 && sig.InstructionLength > 0 && _process.Is64Bit)
            {
                byte[]? dispBytes = _process.ReadBytesExact(matchAddr + (ulong)sig.RipRelativeOffset, 4);
                if (dispBytes is null) return false;
                int rel = BinaryPrimitives.ReadInt32LittleEndian(dispBytes);
                long target = unchecked((long)matchAddr + sig.InstructionLength + rel + sig.MatchOffset);
                if (target <= 0x10000L) return false;
                resolvedAddress = (ulong)target;
                return true;
            }

            long direct = unchecked((long)matchAddr + sig.MatchOffset);
            if (direct <= 0x10000L) return false;
            resolvedAddress = (ulong)direct;
            return true;
        }

        public AobSignature? CreateSignatureAt(ulong address, int byteLength = 16)
        {
            if (!_process.IsAttached || address < 0x10000UL) return null;
            int len = Math.Clamp(byteLength, 8, 64);
            byte[]? raw = _process.ReadBytesExact(address, len);
            if (raw is null) return null;

            ModuleEntry? mod = _process.FindModuleContaining(address);
            var sb = new StringBuilder(len * 3);
            for (int i = 0; i < raw.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(raw[i].ToString("X2", CultureInfo.InvariantCulture));
            }

            return new AobSignature
            {
                ModuleName = mod?.Name ?? string.Empty,
                Pattern = sb.ToString(),
                MatchOffset = 0,
                RipRelativeOffset = 0,
                InstructionLength = 0
            };
        }

        private void ScanRange(
            ulong baseAddress,
            ulong totalSize,
            byte[] pattern,
            bool[] mask,
            int maxMatches,
            List<ulong> hits,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            const int chunkSize = 2 * 1024 * 1024;
            int patLen = pattern.Length;
            int overlap = Math.Max(0, patLen - 1);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize + overlap);

            int anchorIdx = PickBestAnchorIndex(pattern, mask);
            if (anchorIdx < 0)
            {
                ArrayPool<byte>.Shared.Return(buffer);
                return;
            }

            byte anchorByte = pattern[anchorIdx];
            long lastReportMs = 0;
            long bytesSinceYield = 0;

            try
            {
                ulong offset = 0;
                while (offset < totalSize && hits.Count < maxMatches && !ct.IsCancellationRequested)
                {
                    ulong remaining = totalSize - offset;
                    int toRead = (int)Math.Min((ulong)(chunkSize + overlap), remaining);
                    int advance = (int)Math.Min((ulong)chunkSize, remaining);
                    ulong curAddr = baseAddress + offset;

                    if (_process.ReadBytes(curAddr, buffer, toRead, out int read) && read >= patLen)
                    {
                        ReadOnlySpan<byte> span = buffer.AsSpan(0, read);
                        int maxStart = Math.Min(advance - 1, read - patLen);
                        int pos = 0;

                        while (pos <= maxStart && hits.Count < maxMatches)
                        {
                            int foundAnchor = span.Slice(pos + anchorIdx, maxStart - pos + 1).IndexOf(anchorByte);
                            if (foundAnchor < 0) break;

                            int candidate = pos + foundAnchor;
                            bool matched = true;

                            for (int j = 0; j < patLen; j++)
                            {
                                if (mask[j] && span[candidate + j] != pattern[j])
                                {
                                    matched = false;
                                    break;
                                }
                            }

                            if (matched)
                            {
                                hits.Add(curAddr + (ulong)candidate);
                            }

                            pos = candidate + 1;
                        }
                    }

                    if (advance <= 0) break;
                    offset += (ulong)advance;
                    bytesSinceYield += advance;

                    if (bytesSinceYield >= 32L * 1024 * 1024)
                    {
                        bytesSinceYield = 0;
                        Thread.Sleep(1);
                    }

                    long now = Environment.TickCount64;
                    if (progress is not null && totalSize > 0 && now - lastReportMs >= 100)
                    {
                        lastReportMs = now;
                        int pct = (int)Math.Clamp((offset * 100UL) / totalSize, 0UL, 100UL);
                        progress.Report((pct, $"AOB SCAN {pct}%  |  MATCHES: {hits.Count}"));
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private static int PickBestAnchorIndex(byte[] pattern, bool[] mask)
        {
            int fallback = -1;
            for (int i = 0; i < pattern.Length; i++)
            {
                if (!mask[i]) continue;
                if (fallback < 0) fallback = i;

                byte b = pattern[i];
                if (b != 0x00 && b != 0xFF && b != 0x48 && b != 0x4C && b != 0x8B && b != 0x90 && b != 0xCC)
                    return i;
            }
            return fallback;
        }

        private static Task<List<ulong>> RunOnBelowNormalThreadAsync(Func<List<ulong>> work)
        {
            var tcs = new TaskCompletionSource<List<ulong>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { tcs.TrySetResult(work()); }
                catch (OperationCanceledException) { tcs.TrySetResult(new List<ulong>()); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            thread.Start();
            return tcs.Task;
        }
    }
}