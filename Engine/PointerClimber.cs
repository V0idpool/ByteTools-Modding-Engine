#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class PointerClimber
    {
        private sealed class FrontierNode
        {
            public readonly ulong Address;
            public readonly long[] Offsets;
            public readonly long LastOffset;

            public FrontierNode(ulong address, long[] offsets, long lastOffset)
            {
                Address = address;
                Offsets = offsets;
                LastOffset = lastOffset;
            }
        }

        private static readonly HashSet<string> IgnoredSystemModules = new(StringComparer.OrdinalIgnoreCase)
        {
            "ntdll.dll",
            "kernel32.dll",
            "kernelbase.dll",
            "ucrtbase.dll",
            "msvcrt.dll",
            "user32.dll",
            "win32u.dll",
            "gdi32.dll",
            "gdi32full.dll",
            "combase.dll",
            "rpcrt4.dll",
            "advapi32.dll",
            "ole32.dll",
            "oleaut32.dll",
            "sechost.dll",
            "shell32.dll"
        };

        private const int MaxFrontierPerLevel = 5000;
        private readonly MemoryProcess _process;
        private readonly SemaphoreSlim _climbGate = new(1, 1);

        public Func<List<LiveAnchor>>? AnchorProvider { get; set; }

        public PointerClimber(MemoryProcess process)
        {
            _process = process;
        }

        public async Task<List<PointerChain>> ClimbToStaticAsync(
            ulong targetAddress,
            int? maxDepthOverride = null,
            int? maxOffsetOverride = null,
            int maxChains = 512,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            try
            {
                await _climbGate.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                return new List<PointerChain>();
            }

            try
            {
                return await RunOnBelowNormalThreadAsync(() =>
                    RunClimbCore(targetAddress, maxDepthOverride, maxOffsetOverride, maxChains, progress, ct));
            }
            finally
            {
                _climbGate.Release();
            }
        }

        private List<PointerChain> RunClimbCore(
            ulong targetAddress,
            int? maxDepthOverride,
            int? maxOffsetOverride,
            int maxChains,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var anchoredChains = new List<PointerChain>();
            var mainExeChains = new List<PointerChain>();
            var otherModChains = new List<PointerChain>();

            if (!_process.IsAttached || targetAddress < 0x10000UL || ct.IsCancellationRequested)
                return anchoredChains;

            int maxDepth = Math.Clamp(maxDepthOverride ?? AppSettings.Current.MaxPointerDepth, 1, 8);
            ulong maxOffset = (ulong)Math.Clamp(maxOffsetOverride ?? AppSettings.Current.MaxPointerOffset, 0x100, 0x8000);
            string mainExeName = _process.ProcessName + ".exe";

            LiveAnchor[] liveAnchors = (AnchorProvider?.Invoke() ?? new List<LiveAnchor>())
                .Where(a => a.Address >= 0x10000UL && !string.IsNullOrWhiteSpace(a.Key))
                .OrderByDescending(a => a.Priority)
                .ToArray();

            var chainDedupe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int a = 0; a < liveAnchors.Length; a++)
            {
                LiveAnchor anchor = liveAnchors[a];
                if (targetAddress >= anchor.Address && targetAddress - anchor.Address <= maxOffset)
                {
                    var directAnchor = new PointerChain
                    {
                        AnchorKey = anchor.Key,
                        ModuleName = anchor.Key,
                        BaseOffset = targetAddress - anchor.Address,
                        Offsets = Array.Empty<long>(),
                        Confidence = 15 + (anchor.Priority / 10),
                        ResolvedAddress = targetAddress
                    };
                    if (chainDedupe.Add(directAnchor.FormatChain()))
                        anchoredChains.Add(directAnchor);
                }
            }

            ModuleEntry? directStatic = _process.FindModuleContaining(targetAddress);
            if (directStatic is not null)
            {
                mainExeChains.Add(new PointerChain
                {
                    ModuleName = directStatic.Name,
                    BaseOffset = targetAddress - directStatic.BaseAddress,
                    Offsets = Array.Empty<long>(),
                    Confidence = 10,
                    ResolvedAddress = targetAddress
                });
                progress?.Report((100, "STATIC ADDRESS DETECTED  |  1 DIRECT BASE"));
                return anchoredChains.Concat(mainExeChains).ToList();
            }

            if (anchoredChains.Any(c => IsTopPriorityAnchor(c.AnchorKey)))
            {
                progress?.Report((100, $"DIRECT ANCHOR MATCH  |  {anchoredChains[0].AnchorKey}"));
                return anchoredChains;
            }

            var regions = _process.QueryRegions(
                writableOnly: true,
                includeImages: true,
                includeMapped: AppSettings.Current.ScanMappedMemory);
            if (regions.Count == 0) return anchoredChains;

            int ptrSize = _process.PointerSize;
            int chunkSize = Math.Clamp(AppSettings.Current.ScanChunkSizeMB, 2, 16) * 1024 * 1024;
            int workerCount = Math.Clamp(AppSettings.Current.MaxScanThreads, 1, Math.Max(1, regions.Count));
            long totalBytesPerPass = regions.Sum(r => (long)r.RegionSize);

            var visited = new HashSet<ulong> { targetAddress };
            var currentFrontier = new FrontierNode[] { new(targetAddress, Array.Empty<long>(), 0) };

            for (int depth = 1; depth <= maxDepth; depth++)
            {
                if (ct.IsCancellationRequested || currentFrontier.Length == 0) break;

                ulong minAllowed = currentFrontier[0].Address > maxOffset
                    ? currentFrontier[0].Address - maxOffset
                    : 0x10000UL;
                ulong maxAllowed = currentFrontier[^1].Address;

                ulong[] blockFilter = BuildBlockFilter(currentFrontier, maxOffset);

                var levelAnchored = new ConcurrentBag<PointerChain>();
                var levelChains = new ConcurrentBag<PointerChain>();
                var nextNodesBag = new ConcurrentBag<FrontierNode>();
                long passProcessed = 0;
                long lastReportMs = 0;
                int nextRegion = -1;
                int foundSoFar = anchoredChains.Count + mainExeChains.Count;
                bool collectNextFrontier = depth < maxDepth;
                int curDepth = depth;
                FrontierNode[] frontierSnap = currentFrontier;

                var threads = new Thread[workerCount];
                for (int w = 0; w < workerCount; w++)
                {
                    threads[w] = new Thread(() =>
                    {
                        byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
                        long bytesSinceYield = 0;

                        try
                        {
                            while (!ct.IsCancellationRequested)
                            {
                                int rIdx = Interlocked.Increment(ref nextRegion);
                                if (rIdx >= regions.Count) break;

                                MemoryRegion region = regions[rIdx];
                                ulong offset = 0;

                                while (offset < region.RegionSize && !ct.IsCancellationRequested)
                                {
                                    int toRead = (int)Math.Min((ulong)chunkSize, region.RegionSize - offset);
                                    ulong chunkBase = region.BaseAddress + offset;

                                    if (_process.ReadBytes(chunkBase, buffer, toRead, out int read) && read >= ptrSize)
                                    {
                                        ReadOnlySpan<byte> span = buffer.AsSpan(0, read);
                                        int limit = read - ptrSize;

                                        for (int i = 0; i <= limit; i += ptrSize)
                                        {
                                            ulong ptrVal = ptrSize == 8
                                                ? BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i, 8))
                                                : BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(i, 4));

                                            if (ptrVal < minAllowed || ptrVal > maxAllowed || (ptrVal & 3UL) != 0)
                                                continue;

                                            ulong blk = ptrVal >> 16;
                                            uint slot = (uint)((blk ^ (blk >> 16)) & 0xFFFF);
                                            if ((blockFilter[slot >> 6] & (1UL << (int)(slot & 63))) == 0)
                                                continue;

                                            int idx = LowerBound(frontierSnap, ptrVal);
                                            ulong maxMatchAddr = ptrVal + maxOffset;
                                            if (maxMatchAddr < ptrVal) maxMatchAddr = ulong.MaxValue;

                                            ulong ptrAddr = chunkBase + (ulong)i;

                                            for (int k = idx; k < frontierSnap.Length; k++)
                                            {
                                                FrontierNode node = frontierSnap[k];
                                                if (node.Address > maxMatchAddr) break;

                                                long delta = (long)(node.Address - ptrVal);
                                                long[] nextOffsets = PrependOffset(delta, node.Offsets);

                                                for (int aIdx = 0; aIdx < liveAnchors.Length; aIdx++)
                                                {
                                                    LiveAnchor anchor = liveAnchors[aIdx];
                                                    if (ptrAddr >= anchor.Address && ptrAddr - anchor.Address <= maxOffset)
                                                    {
                                                        var anchorChain = new PointerChain
                                                        {
                                                            AnchorKey = anchor.Key,
                                                            ModuleName = anchor.Key,
                                                            BaseOffset = ptrAddr - anchor.Address,
                                                            Offsets = nextOffsets,
                                                            Confidence = Math.Max(1, 14 - nextOffsets.Length) + (anchor.Priority / 10),
                                                            ResolvedAddress = targetAddress
                                                        };

                                                        if (_process.ResolvePointerChain(anchorChain, out ulong verifiedA) && verifiedA == targetAddress)
                                                        {
                                                            levelAnchored.Add(anchorChain);
                                                        }
                                                    }
                                                }

                                                ModuleEntry? mod = _process.FindModuleContaining(ptrAddr);
                                                if (mod is not null)
                                                {
                                                    if (IgnoredSystemModules.Contains(mod.Name)) continue;

                                                    var chain = new PointerChain
                                                    {
                                                        ModuleName = mod.Name,
                                                        BaseOffset = ptrAddr - mod.BaseAddress,
                                                        Offsets = nextOffsets,
                                                        Confidence = Math.Max(1, 10 - nextOffsets.Length) + (mod.Name.Equals(mainExeName, StringComparison.OrdinalIgnoreCase) ? 4 : 0),
                                                        ResolvedAddress = targetAddress
                                                    };

                                                    if (_process.ResolvePointerChain(chain, out ulong verified) && verified == targetAddress)
                                                    {
                                                        levelChains.Add(chain);
                                                    }
                                                }
                                                else if (collectNextFrontier)
                                                {
                                                    nextNodesBag.Add(new FrontierNode(ptrAddr, nextOffsets, delta));
                                                }
                                            }
                                        }
                                    }

                                    offset += (ulong)toRead;
                                    bytesSinceYield += toRead;
                                    long done = Interlocked.Add(ref passProcessed, toRead);

                                    if (bytesSinceYield >= 32L * 1024 * 1024)
                                    {
                                        bytesSinceYield = 0;
                                        Thread.Sleep(1);
                                    }

                                    if (totalBytesPerPass > 0)
                                    {
                                        long now = Environment.TickCount64;
                                        long prev = Interlocked.Read(ref lastReportMs);
                                        if (now - prev >= 100 && Interlocked.CompareExchange(ref lastReportMs, now, prev) == prev)
                                        {
                                            double levelFrac = Math.Clamp((double)done / totalBytesPerPass, 0.0, 1.0);
                                            int pct = (int)Math.Clamp(((curDepth - 1 + levelFrac) / maxDepth) * 100.0, 0, 99);
                                            int totalFound = foundSoFar + levelAnchored.Count + levelChains.Count;
                                            progress?.Report((pct, $"LEVEL {curDepth}/{maxDepth} ({frontierSnap.Length:N0} NODES)  |  ANCHORS: {anchoredChains.Count + levelAnchored.Count}  CHAINS: {totalFound}"));
                                        }
                                    }
                                }
                            }
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(buffer);
                        }
                    })
                    {
                        IsBackground = true,
                        Priority = ThreadPriority.BelowNormal
                    };
                    threads[w].Start();
                }

                for (int w = 0; w < workerCount; w++) threads[w].Join();
                if (ct.IsCancellationRequested) break;

                foreach (PointerChain chain in levelAnchored)
                {
                    if (chainDedupe.Add(chain.FormatChain()))
                        anchoredChains.Add(chain);
                }

                foreach (PointerChain chain in levelChains)
                {
                    if (!chainDedupe.Add(chain.FormatChain())) continue;
                    if (chain.ModuleName.Equals(mainExeName, StringComparison.OrdinalIgnoreCase))
                        mainExeChains.Add(chain);
                    else
                        otherModChains.Add(chain);
                }

                if (anchoredChains.Any(c => IsTopPriorityAnchor(c.AnchorKey))) break;
                if (mainExeChains.Count >= maxChains) break;
                if (!collectNextFrontier) break;

                var dedupedNext = new Dictionary<ulong, FrontierNode>();
                foreach (FrontierNode cand in nextNodesBag)
                {
                    if (visited.Contains(cand.Address)) continue;

                    if (dedupedNext.TryGetValue(cand.Address, out FrontierNode? existing))
                    {
                        if (cand.LastOffset < existing.LastOffset)
                            dedupedNext[cand.Address] = cand;
                    }
                    else
                    {
                        dedupedNext[cand.Address] = cand;
                    }
                }

                var offsetBuckets = new Dictionary<long, int>();
                var prioritized = new List<FrontierNode>(MaxFrontierPerLevel);
                var overflow = new List<FrontierNode>();

                foreach (FrontierNode node in dedupedNext.Values
                    .OrderBy(n => (n.LastOffset & 7L) != 0 ? 1 : 0)
                    .ThenBy(n => n.LastOffset))
                {
                    offsetBuckets.TryGetValue(node.LastOffset, out int bucketCount);
                    if (bucketCount < 350)
                    {
                        offsetBuckets[node.LastOffset] = bucketCount + 1;
                        prioritized.Add(node);
                        if (prioritized.Count >= MaxFrontierPerLevel) break;
                    }
                    else
                    {
                        overflow.Add(node);
                    }
                }

                if (prioritized.Count < MaxFrontierPerLevel && overflow.Count > 0)
                    prioritized.AddRange(overflow.Take(MaxFrontierPerLevel - prioritized.Count));

                var trimmed = prioritized.OrderBy(n => n.Address).ToArray();
                for (int i = 0; i < trimmed.Length; i++) visited.Add(trimmed[i].Address);

                currentFrontier = trimmed;
            }

            var combined = anchoredChains
                .OrderByDescending(c => AnchorSortRank(c.AnchorKey))
                .ThenBy(c => c.Offsets.Length)
                .ThenBy(c => (long)c.BaseOffset + c.Offsets.Sum(o => Math.Abs(o)))
                .Concat(mainExeChains
                    .OrderBy(c => c.Offsets.Length)
                    .ThenBy(c => c.Offsets.Sum(o => Math.Abs(o))))
                .Concat(otherModChains
                    .OrderBy(c => c.Offsets.Length)
                    .ThenBy(c => c.Offsets.Sum(o => Math.Abs(o))))
                .Take(maxChains)
                .ToList();

            progress?.Report((100, ct.IsCancellationRequested
                ? $"POINTER CLIMB CANCELED  |  {combined.Count} CHAIN(S)"
                : (anchoredChains.Count > 0
                    ? $"ANCHORED CLIMB COMPLETE  |  {anchoredChains.Count} ANCHOR + {mainExeChains.Count} STATIC CHAIN(S)"
                    : $"POINTER CLIMB COMPLETE  |  {combined.Count} CHAIN(S)")));

            return combined;
        }

        public bool ResolveBestChain(WatchEntry entry)
        {
            if (!_process.HasHandle) return false;

            List<PointerChain> chains;
            ScanValueType valueType;
            double? minSanity;
            double? maxSanity;
            string savedText;

            lock (entry.SyncRoot)
            {
                if (entry.PointerChains.Count == 0) return false;
                chains = entry.PointerChains.ToList();
                valueType = entry.ValueType;
                minSanity = entry.MinSanity;
                maxSanity = entry.MaxSanity;
                savedText = !string.IsNullOrWhiteSpace(entry.FrozenValue) ? entry.FrozenValue : entry.CurrentValue;
            }

            string mainExeName = _process.ProcessName + ".exe";
            bool hasLastKnown = ValueCodec.TryParseDouble(savedText, out double lastKnownVal);

            var candidates = new List<(int Index, ulong Addr, double Val1)>();
            for (int i = 0; i < chains.Count; i++)
            {
                PointerChain chain = chains[i];
                if (!_process.ResolvePointerChain(chain, out ulong resolved)) continue;
                if (!_process.ReadValue(resolved, valueType, out double val, out _)) continue;

                bool inBounds = double.IsFinite(val) &&
                                (!minSanity.HasValue || val >= minSanity.Value) &&
                                (!maxSanity.HasValue || val <= maxSanity.Value);
                if (!inBounds) continue;

                candidates.Add((i, resolved, val));
            }

            if (candidates.Count == 0) return false;
            if (candidates.Count > 1) Thread.Sleep(60);

            int bestIndex = -1;
            ulong bestAddr = 0;
            string bestValText = string.Empty;
            int bestScore = int.MinValue;

            for (int c = 0; c < candidates.Count; c++)
            {
                var (idx, addr, val1) = candidates[c];
                PointerChain chain = chains[idx];

                double val2 = val1;
                if (candidates.Count > 1 && !_process.ReadValue(addr, valueType, out val2, out _)) continue;

                bool isStable = Math.Abs(val2 - val1) <= 0.0001;
                bool matchesLastKnown = hasLastKnown && ValueCodec.MatchesExact(valueType, val2, lastKnownVal, true);

                string formatted = ValueCodec.FormatNumber(valueType, val2);
                chain.LastValidValue = formatted;

                int anchorBonus = !string.IsNullOrWhiteSpace(chain.AnchorKey)
                    ? (500 + AnchorSortRank(chain.AnchorKey) * 100)
                    : 0;

                int score = anchorBonus
                            + chain.Confidence * 100
                            - chain.Offsets.Length * 10
                            + (chain.ModuleName.Equals(mainExeName, StringComparison.OrdinalIgnoreCase) ? 40 : 0)
                            + (isStable ? 250 : -1500)
                            + (matchesLastKnown ? 600 : 0)
                            + (Math.Abs(val2) > 0.0001 ? 25 : 0);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = idx;
                    bestAddr = addr;
                    bestValText = formatted;
                }
            }

            if (bestIndex < 0) return false;

            List<PointerChain> reordered = chains;
            if (bestIndex > 0)
            {
                reordered = new List<PointerChain>(chains.Count) { chains[bestIndex] };
                for (int i = 0; i < chains.Count; i++)
                {
                    if (i != bestIndex) reordered.Add(chains[i]);
                }
            }

            lock (entry.SyncRoot)
            {
                entry.PointerChains = reordered;
                entry.CurrentAddress = bestAddr;
                entry.CurrentValue = bestValText;
            }
            return true;
        }

        public int FilterChainsByValue(WatchEntry entry, double expectedValue, bool looseFloat = true)
        {
            if (!_process.HasHandle) return 0;

            List<PointerChain> chains;
            ScanValueType valueType;
            lock (entry.SyncRoot)
            {
                if (entry.PointerChains.Count == 0) return 0;
                chains = entry.PointerChains.ToList();
                valueType = entry.ValueType;
            }

            var firstPass = new List<(PointerChain Chain, ulong Addr, double Val1)>();
            for (int i = 0; i < chains.Count; i++)
            {
                PointerChain chain = chains[i];
                if (!_process.ResolvePointerChain(chain, out ulong resolved)) continue;
                if (!_process.ReadValue(resolved, valueType, out double val, out _)) continue;

                if (ValueCodec.MatchesExact(valueType, val, expectedValue, looseFloat))
                    firstPass.Add((chain, resolved, val));
            }

            if (firstPass.Count == 0) return 0;

            Thread.Sleep(60);

            var matched = new List<PointerChain>();
            for (int i = 0; i < firstPass.Count; i++)
            {
                var (chain, addr, val1) = firstPass[i];
                if (!_process.ReadValue(addr, valueType, out double val2, out _)) continue;
                if (Math.Abs(val2 - val1) > 0.0001) continue;

                chain.Confidence += 10;
                chain.LastValidValue = ValueCodec.FormatNumber(valueType, val2);
                matched.Add(chain);
            }

            if (matched.Count > 0)
            {
                var sorted = matched
                    .OrderByDescending(c => AnchorSortRank(c.AnchorKey))
                    .ThenByDescending(c => c.Confidence)
                    .ThenBy(c => c.Offsets.Length)
                    .ToList();

                lock (entry.SyncRoot)
                {
                    entry.PointerChains = sorted;
                    entry.CurrentAddress = sorted[0].ResolvedAddress;
                    entry.CurrentValue = sorted[0].LastValidValue;
                }
            }

            return matched.Count;
        }

        public int FilterChainsByAddress(WatchEntry entry, ulong expectedAddress)
        {
            if (!_process.HasHandle || expectedAddress < 0x10000UL) return 0;

            List<PointerChain> chains;
            ScanValueType valueType;
            lock (entry.SyncRoot)
            {
                if (entry.PointerChains.Count == 0) return 0;
                chains = entry.PointerChains.ToList();
                valueType = entry.ValueType;
            }

            var matched = new List<PointerChain>();
            for (int i = 0; i < chains.Count; i++)
            {
                PointerChain chain = chains[i];
                if (_process.ResolvePointerChain(chain, out ulong resolved) && resolved == expectedAddress)
                {
                    chain.Confidence += 15;
                    if (_process.ReadValue(resolved, valueType, out double val, out _))
                        chain.LastValidValue = ValueCodec.FormatNumber(valueType, val);
                    matched.Add(chain);
                }
            }

            if (matched.Count > 0)
            {
                var sorted = matched
                    .OrderByDescending(c => AnchorSortRank(c.AnchorKey))
                    .ThenByDescending(c => c.Confidence)
                    .ThenBy(c => c.Offsets.Length)
                    .ToList();

                lock (entry.SyncRoot)
                {
                    entry.PointerChains = sorted;
                    entry.CurrentAddress = expectedAddress;
                }
            }

            return matched.Count;
        }

        private static bool IsTopPriorityAnchor(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            return key.StartsWith("CAVE:", StringComparison.OrdinalIgnoreCase) ||
                   key.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase) ||
                   key.Equals("UE:LocalPlayer", StringComparison.OrdinalIgnoreCase) ||
                   key.Equals("UE:GameInstance", StringComparison.OrdinalIgnoreCase);
        }

        private static int AnchorSortRank(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return 0;
            if (key.StartsWith("CAVE:", StringComparison.OrdinalIgnoreCase)) return 5;
            if (key.Equals("UE:LocalPlayer", StringComparison.OrdinalIgnoreCase)) return 4;
            if (key.StartsWith("UNITY:Singleton:", StringComparison.OrdinalIgnoreCase)) return 4;
            if (key.Equals("UE:GameInstance", StringComparison.OrdinalIgnoreCase)) return 3;
            if (key.StartsWith("UNITY:", StringComparison.OrdinalIgnoreCase)) return 3;
            if (key.Equals("UE:PlayerController", StringComparison.OrdinalIgnoreCase)) return 2;
            if (key.Equals("UE:GWorld", StringComparison.OrdinalIgnoreCase)) return 1;
            return 1;
        }

        private static ulong[] BuildBlockFilter(FrontierNode[] frontier, ulong maxOffset)
        {
            ulong[] filter = new ulong[1024];
            for (int i = 0; i < frontier.Length; i++)
            {
                ulong addr = frontier[i].Address;
                ulong startBlock = addr > maxOffset ? (addr - maxOffset) >> 16 : 0UL;
                ulong endBlock = addr >> 16;

                for (ulong b = startBlock; b <= endBlock; b++)
                {
                    uint slot = (uint)((b ^ (b >> 16)) & 0xFFFF);
                    filter[slot >> 6] |= 1UL << (int)(slot & 63);
                }
            }
            return filter;
        }

        private static int LowerBound(FrontierNode[] nodes, ulong minTarget)
        {
            int lo = 0;
            int hi = nodes.Length;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (nodes[mid].Address < minTarget) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        private static long[] PrependOffset(long offset, long[] existing)
        {
            long[] combined = new long[existing.Length + 1];
            combined[0] = offset;
            if (existing.Length > 0) Array.Copy(existing, 0, combined, 1, existing.Length);
            return combined;
        }

        private static Task<List<PointerChain>> RunOnBelowNormalThreadAsync(Func<List<PointerChain>> work)
        {
            var tcs = new TaskCompletionSource<List<PointerChain>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { tcs.TrySetResult(work()); }
                catch (OperationCanceledException) { tcs.TrySetResult(new List<PointerChain>()); }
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