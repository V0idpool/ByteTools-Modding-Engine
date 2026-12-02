#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class MemoryScanner : IDisposable
    {
        private struct ScanRecord
        {
            public ulong Address;
            public ulong RawBits;
            public ulong PrevBits;
            public ScanValueType ValueType;
            public VerifyStatus VerifyStatus;
        }

        private readonly struct SnapshotRegionMeta
        {
            public readonly ulong BaseAddress;
            public readonly int Length;
            public readonly long FileOffset;

            public SnapshotRegionMeta(ulong baseAddress, int length, long fileOffset)
            {
                BaseAddress = baseAddress;
                Length = length;
                FileOffset = fileOffset;
            }
        }

        private const int MaxStoredResults = 8_000_000;
        private const int MaxVisibleHits = 250;
        private const int BatchMaxSpanBytes = 256 * 1024;
        private const ulong BatchMaxGapBytes = 8 * 1024;
        private const uint MEM_PRIVATE = 0x20000;

        private static readonly string SnapshotTempDir = Path.Combine(Path.GetTempPath(), "ByteToolsScans");

        private readonly MemoryProcess _process;
        private readonly object _stateLock = new();
        private ScanRecord[] _records = Array.Empty<ScanRecord>();
        private List<ScanHit> _visibleHits = new();

        private string? _snapshotFilePath;
        private List<SnapshotRegionMeta> _snapshotRegions = new();
        private ScanValueType _snapshotValueType = ScanValueType.Int32;
        private bool _snapshotAllTypes;
        private long _snapshotTotalBytes;

        public bool SkipUnpagedMemory { get; set; }
        public CustomTransformConfig ActiveTransform { get; private set; } = new();

        public IReadOnlyList<ScanHit> Results
        {
            get { lock (_stateLock) return _visibleHits; }
        }

        public int TotalMatchCount
        {
            get
            {
                lock (_stateLock)
                {
                    if (_snapshotFilePath is not null && _snapshotTotalBytes > 0)
                    {
                        int stride = _snapshotAllTypes ? 4 : ValueCodec.GetAlignment(_snapshotValueType);
                        return (int)Math.Min(int.MaxValue, _snapshotTotalBytes / Math.Max(1, stride));
                    }
                    return _records.Length;
                }
            }
        }

        public bool HasDiskSnapshot
        {
            get { lock (_stateLock) return _snapshotFilePath is not null && File.Exists(_snapshotFilePath); }
        }

        public long SnapshotTotalBytes
        {
            get { lock (_stateLock) return _snapshotTotalBytes; }
        }

        public bool HasResults => TotalMatchCount > 0 || HasDiskSnapshot;
        public int ScanPassCount { get; private set; }

        public MemoryScanner(MemoryProcess process)
        {
            _process = process;
            CleanupStaleSnapshots();
        }

        public static void CleanupStaleSnapshots()
        {
            try
            {
                if (!Directory.Exists(SnapshotTempDir)) return;
                foreach (string f in Directory.EnumerateFiles(SnapshotTempDir, "snap_*.bvsnap"))
                {
                    try { File.Delete(f); } catch { }
                }
            }
            catch { }
        }

        public void Reset()
        {
            lock (_stateLock)
            {
                DeleteSnapshotLocked();
                _records = Array.Empty<ScanRecord>();
                _visibleHits = new List<ScanHit>();
                ActiveTransform = new CustomTransformConfig();
                ScanPassCount = 0;
            }
        }

        private void DeleteSnapshotLocked()
        {
            if (!string.IsNullOrEmpty(_snapshotFilePath))
            {
                string path = _snapshotFilePath;
                _snapshotFilePath = null;
                try { if (File.Exists(path)) File.Delete(path); } catch { }
            }
            _snapshotRegions.Clear();
            _snapshotTotalBytes = 0;
            _snapshotAllTypes = false;
        }

        public Task<int> FirstScanSmartAsync(
            string inputText,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached || ct.IsCancellationRequested) return ct.IsCancellationRequested ? -1 : 0;
                if (!ValueCodec.TryParseDouble(inputText, out double target)) return 0;

                bool isWholeInput = !inputText.Contains('.') && !inputText.Contains(',');
                List<MemoryRegion> regions = QueryScanRegions();
                if (regions.Count == 0) return 0;

                bool checkInt32 = target >= int.MinValue && target <= int.MaxValue && isWholeInput;
                int targetInt32 = checkInt32 ? (int)Math.Round(target) : 0;

                bool checkScaled100 = Math.Abs(target) >= 0.01 && Math.Abs(target * 100.0) <= int.MaxValue - 10;
                int scaled100Min = checkScaled100 ? (int)Math.Floor((target - 0.05) * 100.0) : 0;
                int scaled100Max = checkScaled100 ? (int)Math.Ceiling((target + 0.05) * 100.0) : 0;

                bool checkScaled1000 = Math.Abs(target) >= 0.01 && Math.Abs(target * 1000.0) <= int.MaxValue - 100;
                int scaled1000Min = checkScaled1000 ? (int)Math.Floor((target - 0.05) * 1000.0) : 0;
                int scaled1000Max = checkScaled1000 ? (int)Math.Ceiling((target + 0.05) * 1000.0) : 0;

                ScanRecord[] found = ExecuteParallelRegionScan(
                    regions,
                    (span, advance, chunkBase, localList, ref hitCount) =>
                        ScanChunkMultiType(
                            span, advance, chunkBase, target, isWholeInput,
                            checkInt32, targetInt32,
                            checkScaled100, scaled100Min, scaled100Max,
                            checkScaled1000, scaled1000Min, scaled1000Max,
                            localList, ref hitCount),
                    "SMART SCAN",
                    progress,
                    ct);

                if (ct.IsCancellationRequested) return -1;

                Array.Sort(found, static (a, b) => a.Address.CompareTo(b.Address));
                List<ScanHit> visible = BuildVisibleHits(found, MaxVisibleHits, new CustomTransformConfig());

                lock (_stateLock)
                {
                    DeleteSnapshotLocked();
                    ActiveTransform = new CustomTransformConfig();
                    _records = found;
                    _visibleHits = visible;
                    ScanPassCount = 1;
                }

                progress?.Report((100, $"SMART SCAN COMPLETE  |  {found.Length:N0} MATCHES"));
                return found.Length;
            });
        }

        public Task<int> FirstScanSmartUnknownAsync(
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            return CaptureUnknownSnapshotAsync(ScanValueType.Int32, allTypes: true, new CustomTransformConfig(), progress, ct);
        }

        public Task<int> FirstScanTypedAsync(
            ScanValueType valueType,
            ScanCompareMode mode,
            string inputA,
            string inputB,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (mode == ScanCompareMode.UnknownInitial)
                return CaptureUnknownSnapshotAsync(valueType, allTypes: false, new CustomTransformConfig(), progress, ct);

            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached || ct.IsCancellationRequested) return ct.IsCancellationRequested ? -1 : 0;

                double targetA = 0;
                double targetB = 0;
                if (mode == ScanCompareMode.Exact && !ValueCodec.TryParseDouble(inputA, out targetA)) return 0;
                if (mode == ScanCompareMode.Between)
                {
                    if (!ValueCodec.TryParseDouble(inputA, out targetA) || !ValueCodec.TryParseDouble(inputB, out targetB)) return 0;
                    if (targetA > targetB) (targetA, targetB) = (targetB, targetA);
                }

                bool looseFloat = !inputA.Contains('.') && !inputA.Contains(',');
                List<MemoryRegion> regions = QueryScanRegions();
                if (regions.Count == 0) return 0;

                int size = ValueCodec.GetByteSize(valueType);
                int align = ValueCodec.GetAlignment(valueType);

                ScanRecord[] found = ExecuteParallelRegionScan(
                    regions,
                    (span, advance, chunkBase, localList, ref hitCount) =>
                    {
                        int maxStart = Math.Min(advance - 1, span.Length - size);
                        for (int i = 0; i <= maxStart; i += align)
                        {
                            if (Volatile.Read(ref hitCount) >= MaxStoredResults) return;

                            ReadOnlySpan<byte> slice = span.Slice(i, size);
                            if (!ValueCodec.TryDecodeToDouble(valueType, slice, out double val)) continue;

                            bool match = mode switch
                            {
                                ScanCompareMode.Exact => ValueCodec.MatchesExact(valueType, val, targetA, looseFloat),
                                ScanCompareMode.Between => val >= targetA && val <= targetB,
                                _ => false
                            };

                            if (!match) continue;
                            if (Interlocked.Increment(ref hitCount) > MaxStoredResults) return;

                            ulong packed = ValueCodec.PackBits(slice);
                            localList.Add(new ScanRecord
                            {
                                Address = chunkBase + (ulong)i,
                                RawBits = packed,
                                PrevBits = packed,
                                ValueType = valueType,
                                VerifyStatus = VerifyStatus.Unverified
                            });
                        }
                    },
                    "SCANNING",
                    progress,
                    ct);

                if (ct.IsCancellationRequested) return -1;

                Array.Sort(found, static (a, b) => a.Address.CompareTo(b.Address));
                List<ScanHit> visible = BuildVisibleHits(found, MaxVisibleHits, new CustomTransformConfig());

                lock (_stateLock)
                {
                    DeleteSnapshotLocked();
                    ActiveTransform = new CustomTransformConfig();
                    _records = found;
                    _visibleHits = visible;
                    ScanPassCount = 1;
                }

                progress?.Report((100, $"SCAN COMPLETE  |  {found.Length:N0} MATCHES"));
                return found.Length;
            });
        }

        public Task<int> FirstScanCustomTransformAsync(
            CustomTransformConfig transform,
            ScanCompareMode mode,
            string inputA,
            string inputB,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (transform is null || !transform.IsActive)
                return FirstScanSmartAsync(inputA, progress, ct);

            if (mode == ScanCompareMode.UnknownInitial)
                return CaptureUnknownSnapshotAsync(ScanValueType.Int32, allTypes: false, transform, progress, ct);

            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached || ct.IsCancellationRequested) return ct.IsCancellationRequested ? -1 : 0;

                double targetA = 0;
                double targetB = 0;
                if (mode == ScanCompareMode.Exact && !ValueCodec.TryParseDouble(inputA, out targetA)) return 0;
                if (mode == ScanCompareMode.Between)
                {
                    if (!ValueCodec.TryParseDouble(inputA, out targetA) || !ValueCodec.TryParseDouble(inputB, out targetB)) return 0;
                    if (targetA > targetB) (targetA, targetB) = (targetB, targetA);
                }

                bool looseFloat = !inputA.Contains('.') && !inputA.Contains(',');
                List<MemoryRegion> regions = QueryScanRegions();
                if (regions.Count == 0) return 0;

                ScanValueType storageType = transform.Mode == CustomTransformMode.BigEndianFloat
                    ? ScanValueType.Float
                    : ScanValueType.Int32;

                ScanRecord[] found = ExecuteParallelRegionScan(
                    regions,
                    (span, advance, chunkBase, localList, ref hitCount) =>
                    {
                        int maxStart = Math.Min(advance - 1, span.Length - 4);
                        for (int i = 0; i <= maxStart; i += 4)
                        {
                            if (Volatile.Read(ref hitCount) >= MaxStoredResults) return;

                            ReadOnlySpan<byte> slice = span.Slice(i, 4);
                            if (!ValueCodec.TryDecodeCustom(transform, slice, out double val)) continue;

                            bool match = mode switch
                            {
                                ScanCompareMode.Exact => ValueCodec.MatchesCustomExact(transform, val, targetA, looseFloat),
                                ScanCompareMode.Between => val >= targetA && val <= targetB,
                                _ => false
                            };

                            if (!match) continue;
                            if (Interlocked.Increment(ref hitCount) > MaxStoredResults) return;

                            ulong packed = ValueCodec.PackBits(slice);
                            localList.Add(new ScanRecord
                            {
                                Address = chunkBase + (ulong)i,
                                RawBits = packed,
                                PrevBits = packed,
                                ValueType = storageType,
                                VerifyStatus = VerifyStatus.Unverified
                            });
                        }
                    },
                    $"FORMULA ({transform.Summary.ToUpperInvariant()})",
                    progress,
                    ct);

                if (ct.IsCancellationRequested) return -1;

                Array.Sort(found, static (a, b) => a.Address.CompareTo(b.Address));
                List<ScanHit> visible = BuildVisibleHits(found, MaxVisibleHits, transform);

                lock (_stateLock)
                {
                    DeleteSnapshotLocked();
                    ActiveTransform = transform;
                    _records = found;
                    _visibleHits = visible;
                    ScanPassCount = 1;
                }

                progress?.Report((100, $"FORMULA SCAN DONE  |  {found.Length:N0} MATCHES ({transform.Summary})"));
                return found.Length;
            });
        }

        private Task<int> CaptureUnknownSnapshotAsync(
            ScanValueType valueType,
            bool allTypes,
            CustomTransformConfig transform,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached || ct.IsCancellationRequested) return ct.IsCancellationRequested ? -1 : 0;

                List<MemoryRegion> regions = QueryScanRegions();
                if (regions.Count == 0) return 0;

                Directory.CreateDirectory(SnapshotTempDir);
                string snapPath = Path.Combine(SnapshotTempDir, $"snap_{Guid.NewGuid():N}.bvsnap");
                const int chunkBytes = 2 * 1024 * 1024;
                byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkBytes);
                var metas = new List<SnapshotRegionMeta>(regions.Count * 2);

                long totalPlanned = regions.Sum(r => (long)r.RegionSize);
                long writtenTotal = 0;
                long bytesSinceYield = 0;
                long lastReportMs = 0;

                try
                {
                    using (var fs = new FileStream(snapPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144))
                    {
                        for (int r = 0; r < regions.Count && !ct.IsCancellationRequested; r++)
                        {
                            MemoryRegion reg = regions[r];
                            ulong offset = 0;

                            while (offset < reg.RegionSize && !ct.IsCancellationRequested)
                            {
                                int toRead = (int)Math.Min((ulong)chunkBytes, reg.RegionSize - offset);
                                ulong curBase = reg.BaseAddress + offset;

                                if (_process.ReadBytes(curBase, buffer, toRead, out int read) && read >= 4)
                                {
                                    long fileOff = fs.Position;
                                    fs.Write(buffer, 0, read);
                                    metas.Add(new SnapshotRegionMeta(curBase, read, fileOff));
                                    writtenTotal += read;
                                }

                                offset += (ulong)toRead;
                                bytesSinceYield += toRead;

                                if (bytesSinceYield >= 32L * 1024 * 1024)
                                {
                                    bytesSinceYield = 0;
                                    Thread.Sleep(1);
                                }

                                long now = Environment.TickCount64;
                                if (totalPlanned > 0 && now - lastReportMs >= 90)
                                {
                                    lastReportMs = now;
                                    int pct = (int)Math.Clamp((writtenTotal * 100L) / Math.Max(1, totalPlanned), 0, 99);
                                    progress?.Report((pct, $"SNAPSHOT {pct}%  |  {writtenTotal / (1024.0 * 1024.0):0.0} MB CAPTURED"));
                                }
                            }
                        }
                    }

                    if (ct.IsCancellationRequested || writtenTotal == 0)
                    {
                        try { if (File.Exists(snapPath)) File.Delete(snapPath); } catch { }
                        return ct.IsCancellationRequested ? -1 : 0;
                    }

                    lock (_stateLock)
                    {
                        DeleteSnapshotLocked();
                        ActiveTransform = transform;
                        _records = Array.Empty<ScanRecord>();
                        _visibleHits = new List<ScanHit>();
                        _snapshotFilePath = snapPath;
                        _snapshotRegions = metas;
                        _snapshotValueType = valueType;
                        _snapshotAllTypes = allTypes;
                        _snapshotTotalBytes = writtenTotal;
                        ScanPassCount = 1;
                    }

                    int stride = allTypes ? 4 : ValueCodec.GetAlignment(valueType);
                    int virtualCount = (int)Math.Min(int.MaxValue, writtenTotal / Math.Max(1, stride));
                    progress?.Report((100, $"SNAPSHOT READY ({writtenTotal / (1024.0 * 1024.0):0.0} MB, NO CAP)  |  CHANGE STAT & CLICK 2. NEXT FILTER"));
                    return virtualCount;
                }
                catch
                {
                    try { if (File.Exists(snapPath)) File.Delete(snapPath); } catch { }
                    throw;
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            });
        }

        public Task<int> NextScanAsync(
            ScanCompareMode mode,
            string inputA,
            string inputB,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (HasDiskSnapshot)
                return NextScanFromSnapshotAsync(mode, inputA, inputB, progress, ct);

            return RunOnBelowNormalThreadAsync(() =>
            {
                ScanRecord[] snapshot;
                CustomTransformConfig activeTransform;
                lock (_stateLock)
                {
                    SyncVerifyStatusesFromVisibleLocked();
                    snapshot = _records;
                    activeTransform = ActiveTransform;
                }

                if (!_process.IsAttached || snapshot.Length == 0) return 0;
                if (ct.IsCancellationRequested) return -1;

                double targetA = 0;
                double targetB = 0;
                if (mode == ScanCompareMode.Exact && !ValueCodec.TryParseDouble(inputA, out targetA)) return 0;
                if (mode == ScanCompareMode.Between)
                {
                    if (!ValueCodec.TryParseDouble(inputA, out targetA) || !ValueCodec.TryParseDouble(inputB, out targetB)) return 0;
                    if (targetA > targetB) (targetA, targetB) = (targetB, targetA);
                }

                bool looseFloat = !inputA.Contains('.') && !inputA.Contains(',');

                var batches = new List<(int StartIdx, int EndIdx, ulong BaseAddr, int ByteLen)>(2048);
                int idx = 0;
                while (idx < snapshot.Length)
                {
                    ulong spanStart = snapshot[idx].Address;
                    ulong spanEnd = spanStart + (ulong)ValueCodec.GetByteSize(snapshot[idx].ValueType);
                    int endIdx = idx + 1;

                    while (endIdx < snapshot.Length)
                    {
                        ulong nextAddr = snapshot[endIdx].Address;
                        ulong nextEnd = nextAddr + (ulong)ValueCodec.GetByteSize(snapshot[endIdx].ValueType);
                        if (nextAddr < spanStart) break;

                        ulong gap = nextAddr > spanEnd ? nextAddr - spanEnd : 0UL;
                        ulong totalSpan = nextEnd - spanStart;
                        if (gap > BatchMaxGapBytes || totalSpan > BatchMaxSpanBytes) break;

                        if (nextEnd > spanEnd) spanEnd = nextEnd;
                        endIdx++;
                    }

                    batches.Add((idx, endIdx, spanStart, (int)(spanEnd - spanStart)));
                    idx = endIdx;
                }

                int workerCount = Math.Clamp(AppSettings.Current.MaxScanThreads, 1, Math.Max(1, batches.Count));
                var perWorkerKept = new List<ScanRecord>[workerCount];
                int nextBatch = -1;
                int processedRecords = 0;
                int totalKept = 0;
                long lastReportMs = 0;

                var threads = new Thread[workerCount];
                for (int w = 0; w < workerCount; w++)
                {
                    int workerId = w;
                    perWorkerKept[workerId] = new List<ScanRecord>(Math.Min(65536, snapshot.Length / workerCount + 64));

                    threads[w] = new Thread(() =>
                    {
                        byte[] readBuf = ArrayPool<byte>.Shared.Rent(BatchMaxSpanBytes);
                        Span<byte> prevRaw = stackalloc byte[8];
                        int batchesSinceYield = 0;

                        try
                        {
                            while (!ct.IsCancellationRequested)
                            {
                                int bIdx = Interlocked.Increment(ref nextBatch);
                                if (bIdx >= batches.Count) break;

                                var (startIdx, endIdx, baseAddr, byteLen) = batches[bIdx];
                                if (_process.ReadBytes(baseAddr, readBuf, byteLen, out int read) && read > 0)
                                {
                                    ReadOnlySpan<byte> mem = readBuf.AsSpan(0, read);
                                    for (int i = startIdx; i < endIdx; i++)
                                    {
                                        ScanRecord rec = snapshot[i];
                                        int sz = ValueCodec.GetByteSize(rec.ValueType);
                                        int relOff = (int)(rec.Address - baseAddr);
                                        if (relOff < 0 || relOff + sz > read) continue;

                                        ReadOnlySpan<byte> curSlice = mem.Slice(relOff, sz);
                                        ValueCodec.UnpackBits(rec.RawBits, prevRaw);
                                        ReadOnlySpan<byte> prevSlice = prevRaw.Slice(0, sz);

                                        double curVal;
                                        double prevVal;
                                        if (activeTransform.IsActive)
                                        {
                                            if (!ValueCodec.TryDecodeCustom(activeTransform, curSlice, out curVal) ||
                                                !ValueCodec.TryDecodeCustom(activeTransform, prevSlice, out prevVal))
                                                continue;
                                        }
                                        else
                                        {
                                            if (!ValueCodec.TryDecodeToDouble(rec.ValueType, curSlice, out curVal) ||
                                                !ValueCodec.TryDecodeToDouble(rec.ValueType, prevSlice, out prevVal))
                                                continue;
                                        }

                                        bool match = mode switch
                                        {
                                            ScanCompareMode.Exact => activeTransform.IsActive
                                                ? ValueCodec.MatchesCustomExact(activeTransform, curVal, targetA, looseFloat)
                                                : ValueCodec.MatchesExact(rec.ValueType, curVal, targetA, looseFloat),
                                            ScanCompareMode.Increased => curVal > prevVal + 0.0001,
                                            ScanCompareMode.Decreased => curVal < prevVal - 0.0001,
                                            ScanCompareMode.Changed => Math.Abs(curVal - prevVal) > 0.0001,
                                            ScanCompareMode.Unchanged => Math.Abs(curVal - prevVal) <= 0.0001,
                                            ScanCompareMode.Between => curVal >= targetA && curVal <= targetB,
                                            _ => false
                                        };

                                        if (match)
                                        {
                                            rec.PrevBits = rec.RawBits;
                                            rec.RawBits = ValueCodec.PackBits(curSlice);
                                            perWorkerKept[workerId].Add(rec);
                                            Interlocked.Increment(ref totalKept);
                                        }
                                    }
                                }

                                int done = Interlocked.Add(ref processedRecords, endIdx - startIdx);
                                long now = Environment.TickCount64;
                                long prev = Interlocked.Read(ref lastReportMs);
                                if (now - prev >= 80 && Interlocked.CompareExchange(ref lastReportMs, now, prev) == prev)
                                {
                                    int pct = (int)Math.Clamp((done * 100L) / Math.Max(1, snapshot.Length), 0, 100);
                                    progress?.Report((pct, $"FILTERING {pct}%  |  REMAINING: {Volatile.Read(ref totalKept):N0}"));
                                }

                                if (++batchesSinceYield >= 48)
                                {
                                    batchesSinceYield = 0;
                                    Thread.Sleep(1);
                                }
                            }
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(readBuf);
                        }
                    })
                    {
                        IsBackground = true,
                        Priority = ThreadPriority.BelowNormal
                    };
                    threads[w].Start();
                }

                for (int w = 0; w < workerCount; w++) threads[w].Join();
                if (ct.IsCancellationRequested) return -1;

                int finalCount = perWorkerKept.Sum(l => l.Count);
                var merged = new ScanRecord[finalCount];
                int dst = 0;
                for (int w = 0; w < workerCount; w++)
                {
                    perWorkerKept[w].CopyTo(merged, dst);
                    dst += perWorkerKept[w].Count;
                }

                Array.Sort(merged, static (a, b) =>
                {
                    int vCmp = (b.VerifyStatus == VerifyStatus.VerifiedReal || b.VerifyStatus == VerifyStatus.LinkedSource)
                        .CompareTo(a.VerifyStatus == VerifyStatus.VerifiedReal || a.VerifyStatus == VerifyStatus.LinkedSource);
                    return vCmp != 0 ? vCmp : a.Address.CompareTo(b.Address);
                });

                List<ScanHit> visible = BuildVisibleHits(merged, MaxVisibleHits, activeTransform);

                lock (_stateLock)
                {
                    _records = merged;
                    _visibleHits = visible;
                    ScanPassCount++;
                }

                progress?.Report((100, $"FILTER PASS {ScanPassCount}  |  {merged.Length:N0} MATCHES"));
                return merged.Length;
            });
        }

        private Task<int> NextScanFromSnapshotAsync(
            ScanCompareMode mode,
            string inputA,
            string inputB,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                string? snapPath;
                List<SnapshotRegionMeta> metas;
                ScanValueType valueType;
                bool allTypes;
                CustomTransformConfig activeTransform;
                long totalBytes;

                lock (_stateLock)
                {
                    snapPath = _snapshotFilePath;
                    metas = _snapshotRegions.ToList();
                    valueType = _snapshotValueType;
                    allTypes = _snapshotAllTypes;
                    activeTransform = ActiveTransform;
                    totalBytes = _snapshotTotalBytes;
                }

                if (!_process.IsAttached || string.IsNullOrEmpty(snapPath) || !File.Exists(snapPath))
                    return 0;

                double targetA = 0;
                double targetB = 0;
                if (mode == ScanCompareMode.Exact && !ValueCodec.TryParseDouble(inputA, out targetA)) return 0;
                if (mode == ScanCompareMode.Between)
                {
                    if (!ValueCodec.TryParseDouble(inputA, out targetA) || !ValueCodec.TryParseDouble(inputB, out targetB)) return 0;
                    if (targetA > targetB) (targetA, targetB) = (targetB, targetA);
                }

                bool looseFloat = !inputA.Contains('.') && !inputA.Contains(',');
                int maxChunk = metas.Max(m => m.Length);
                byte[] oldBuf = ArrayPool<byte>.Shared.Rent(maxChunk);
                byte[] liveBuf = ArrayPool<byte>.Shared.Rent(maxChunk);
                var kept = new List<ScanRecord>(65536);

                long processed = 0;
                long bytesSinceYield = 0;
                long lastReportMs = 0;
                int size = activeTransform.IsActive ? 4 : ValueCodec.GetByteSize(valueType);
                int align = activeTransform.IsActive ? 4 : ValueCodec.GetAlignment(valueType);

                try
                {
                    using var fs = new FileStream(snapPath, FileMode.Open, FileAccess.Read, FileShare.Read, 262144);

                    for (int m = 0; m < metas.Count && kept.Count < MaxStoredResults && !ct.IsCancellationRequested; m++)
                    {
                        SnapshotRegionMeta meta = metas[m];
                        fs.Position = meta.FileOffset;

                        int oldRead = ReadFull(fs, oldBuf, meta.Length);
                        if (oldRead >= 4 && _process.ReadBytes(meta.BaseAddress, liveBuf, oldRead, out int liveRead) && liveRead >= 4)
                        {
                            int usable = Math.Min(oldRead, liveRead);
                            ReadOnlySpan<byte> oldSpan = oldBuf.AsSpan(0, usable);
                            ReadOnlySpan<byte> liveSpan = liveBuf.AsSpan(0, usable);

                            if (allTypes)
                            {
                                CompareSnapshotChunkAllTypes(oldSpan, liveSpan, meta.BaseAddress, mode, targetA, targetB, looseFloat, kept);
                            }
                            else
                            {
                                CompareSnapshotChunkSingleType(
                                    oldSpan, liveSpan, meta.BaseAddress, valueType, size, align,
                                    activeTransform, mode, targetA, targetB, looseFloat, kept);
                            }
                        }

                        processed += meta.Length;
                        bytesSinceYield += meta.Length;
                        if (bytesSinceYield >= 32L * 1024 * 1024)
                        {
                            bytesSinceYield = 0;
                            Thread.Sleep(1);
                        }

                        long now = Environment.TickCount64;
                        if (totalBytes > 0 && now - lastReportMs >= 90)
                        {
                            lastReportMs = now;
                            int pct = (int)Math.Clamp((processed * 100L) / totalBytes, 0, 99);
                            progress?.Report((pct, $"COMPARING SNAPSHOT {pct}%  |  MATCHES: {kept.Count:N0}"));
                        }
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(oldBuf);
                    ArrayPool<byte>.Shared.Return(liveBuf);
                }

                if (ct.IsCancellationRequested) return -1;

                ScanRecord[] merged = kept.ToArray();
                Array.Sort(merged, static (a, b) => a.Address.CompareTo(b.Address));
                List<ScanHit> visible = BuildVisibleHits(merged, MaxVisibleHits, activeTransform);

                lock (_stateLock)
                {
                    DeleteSnapshotLocked();
                    _records = merged;
                    _visibleHits = visible;
                    ScanPassCount++;
                }

                progress?.Report((100, $"SNAPSHOT FILTER DONE  |  {merged.Length:N0} MATCHES"));
                return merged.Length;
            });
        }

        private static void CompareSnapshotChunkSingleType(
            ReadOnlySpan<byte> oldSpan,
            ReadOnlySpan<byte> liveSpan,
            ulong baseAddr,
            ScanValueType valueType,
            int size,
            int align,
            CustomTransformConfig transform,
            ScanCompareMode mode,
            double targetA,
            double targetB,
            bool looseFloat,
            List<ScanRecord> kept)
        {
            int limit = oldSpan.Length - size;
            bool needDiff = mode is ScanCompareMode.Changed or ScanCompareMode.Increased or ScanCompareMode.Decreased;

            for (int i = 0; i <= limit && kept.Count < MaxStoredResults; i += align)
            {
                ReadOnlySpan<byte> oldSlice = oldSpan.Slice(i, size);
                ReadOnlySpan<byte> liveSlice = liveSpan.Slice(i, size);

                bool sameRaw = oldSlice.SequenceEqual(liveSlice);
                if (needDiff && sameRaw) continue;
                if (mode == ScanCompareMode.Unchanged && !sameRaw) continue;

                if (mode == ScanCompareMode.Changed && !transform.IsActive &&
                    (valueType == ScanValueType.Int32 || valueType == ScanValueType.Int16 || valueType == ScanValueType.Int64 || valueType == ScanValueType.Byte))
                {
                    kept.Add(new ScanRecord
                    {
                        Address = baseAddr + (ulong)i,
                        PrevBits = ValueCodec.PackBits(oldSlice),
                        RawBits = ValueCodec.PackBits(liveSlice),
                        ValueType = valueType
                    });
                    continue;
                }

                double prevVal;
                double curVal;
                if (transform.IsActive)
                {
                    if (!ValueCodec.TryDecodeCustom(transform, oldSlice, out prevVal) ||
                        !ValueCodec.TryDecodeCustom(transform, liveSlice, out curVal))
                        continue;
                }
                else
                {
                    if (!ValueCodec.TryDecodeToDouble(valueType, oldSlice, out prevVal) ||
                        !ValueCodec.TryDecodeToDouble(valueType, liveSlice, out curVal))
                        continue;
                }

                bool match = mode switch
                {
                    ScanCompareMode.Exact => transform.IsActive
                        ? ValueCodec.MatchesCustomExact(transform, curVal, targetA, looseFloat)
                        : ValueCodec.MatchesExact(valueType, curVal, targetA, looseFloat),
                    ScanCompareMode.Increased => curVal > prevVal + 0.0001,
                    ScanCompareMode.Decreased => curVal < prevVal - 0.0001,
                    ScanCompareMode.Changed => Math.Abs(curVal - prevVal) > 0.0001,
                    ScanCompareMode.Unchanged => Math.Abs(curVal - prevVal) <= 0.0001,
                    ScanCompareMode.Between => curVal >= targetA && curVal <= targetB,
                    _ => false
                };

                if (!match) continue;

                kept.Add(new ScanRecord
                {
                    Address = baseAddr + (ulong)i,
                    PrevBits = ValueCodec.PackBits(oldSlice),
                    RawBits = ValueCodec.PackBits(liveSlice),
                    ValueType = valueType
                });
            }
        }

        private static void CompareSnapshotChunkAllTypes(
            ReadOnlySpan<byte> oldSpan,
            ReadOnlySpan<byte> liveSpan,
            ulong baseAddr,
            ScanCompareMode mode,
            double targetA,
            double targetB,
            bool looseFloat,
            List<ScanRecord> kept)
        {
            int limit4 = oldSpan.Length - 4;
            int limit8 = oldSpan.Length - 8;
            bool needDiff = mode is ScanCompareMode.Changed or ScanCompareMode.Increased or ScanCompareMode.Decreased;

            for (int i = 0; i <= limit4 && kept.Count < MaxStoredResults; i += 4)
            {
                uint oldU32 = BinaryPrimitives.ReadUInt32LittleEndian(oldSpan.Slice(i, 4));
                uint liveU32 = BinaryPrimitives.ReadUInt32LittleEndian(liveSpan.Slice(i, 4));

                if (!(needDiff && oldU32 == liveU32) && !(mode == ScanCompareMode.Unchanged && oldU32 != liveU32))
                {
                    int oldI32 = unchecked((int)oldU32);
                    int liveI32 = unchecked((int)liveU32);
                    bool i32Match = mode switch
                    {
                        ScanCompareMode.Changed => oldU32 != liveU32,
                        ScanCompareMode.Unchanged => oldU32 == liveU32 && liveU32 != 0 && liveU32 != 0xFFFFFFFFU,
                        ScanCompareMode.Increased => liveI32 > oldI32,
                        ScanCompareMode.Decreased => liveI32 < oldI32,
                        ScanCompareMode.Exact => ValueCodec.MatchesExact(ScanValueType.Int32, liveI32, targetA, looseFloat),
                        ScanCompareMode.Between => liveI32 >= targetA && liveI32 <= targetB,
                        _ => false
                    };

                    if (i32Match && kept.Count < MaxStoredResults)
                    {
                        kept.Add(new ScanRecord
                        {
                            Address = baseAddr + (ulong)i,
                            PrevBits = oldU32,
                            RawBits = liveU32,
                            ValueType = ScanValueType.Int32
                        });
                    }

                    float oldF = BitConverter.UInt32BitsToSingle(oldU32);
                    float liveF = BitConverter.UInt32BitsToSingle(liveU32);
                    if (float.IsFinite(oldF) && float.IsFinite(liveF) && Math.Abs(liveF) <= 1e8f && Math.Abs(oldF) <= 1e8f)
                    {
                        bool fMatch = mode switch
                        {
                            ScanCompareMode.Changed => Math.Abs(liveF - oldF) > 0.0001f,
                            ScanCompareMode.Unchanged => Math.Abs(liveF - oldF) <= 0.0001f && Math.Abs(liveF) >= 0.001f,
                            ScanCompareMode.Increased => liveF > oldF + 0.0001f,
                            ScanCompareMode.Decreased => liveF < oldF - 0.0001f,
                            ScanCompareMode.Exact => ValueCodec.MatchesExact(ScanValueType.Float, liveF, targetA, looseFloat),
                            ScanCompareMode.Between => liveF >= targetA && liveF <= targetB,
                            _ => false
                        };

                        if (fMatch && kept.Count < MaxStoredResults)
                        {
                            kept.Add(new ScanRecord
                            {
                                Address = baseAddr + (ulong)i,
                                PrevBits = oldU32,
                                RawBits = liveU32,
                                ValueType = ScanValueType.Float
                            });
                        }
                    }
                }

                if (i <= limit8 && (i & 7) == 0 && kept.Count < MaxStoredResults)
                {
                    ulong oldU64 = BinaryPrimitives.ReadUInt64LittleEndian(oldSpan.Slice(i, 8));
                    ulong liveU64 = BinaryPrimitives.ReadUInt64LittleEndian(liveSpan.Slice(i, 8));
                    if (needDiff && oldU64 == liveU64) continue;
                    if (mode == ScanCompareMode.Unchanged && oldU64 != liveU64) continue;

                    double oldD = BitConverter.UInt64BitsToDouble(oldU64);
                    double liveD = BitConverter.UInt64BitsToDouble(liveU64);
                    if (double.IsFinite(oldD) && double.IsFinite(liveD) && Math.Abs(liveD) <= 1e9 && Math.Abs(oldD) <= 1e9)
                    {
                        bool dMatch = mode switch
                        {
                            ScanCompareMode.Changed => Math.Abs(liveD - oldD) > 0.0001,
                            ScanCompareMode.Unchanged => Math.Abs(liveD - oldD) <= 0.0001 && Math.Abs(liveD) >= 0.001,
                            ScanCompareMode.Increased => liveD > oldD + 0.0001,
                            ScanCompareMode.Decreased => liveD < oldD - 0.0001,
                            ScanCompareMode.Exact => ValueCodec.MatchesExact(ScanValueType.Double, liveD, targetA, looseFloat),
                            ScanCompareMode.Between => liveD >= targetA && liveD <= targetB,
                            _ => false
                        };

                        if (dMatch)
                        {
                            kept.Add(new ScanRecord
                            {
                                Address = baseAddr + (ulong)i,
                                PrevBits = oldU64,
                                RawBits = liveU64,
                                ValueType = ScanValueType.Double
                            });
                        }
                    }
                }
            }
        }

        private static int ReadFull(FileStream fs, byte[] buffer, int length)
        {
            int total = 0;
            while (total < length)
            {
                int n = fs.Read(buffer, total, length - total);
                if (n <= 0) break;
                total += n;
            }
            return total;
        }

        public void RefreshDisplayedValues(int maxRows = MaxVisibleHits)
        {
            if (!_process.HasHandle) return;

            ScanHit[] snapshot;
            CustomTransformConfig activeTransform;
            lock (_stateLock)
            {
                if (_visibleHits.Count == 0) return;
                snapshot = _visibleHits.Take(Math.Min(maxRows, _visibleHits.Count)).ToArray();
                activeTransform = ActiveTransform;
            }

            byte[] buf = new byte[8];
            for (int i = 0; i < snapshot.Length; i++)
            {
                ScanHit hit = snapshot[i];
                int sz = activeTransform.IsActive ? 4 : ValueCodec.GetByteSize(hit.ValueType);
                if (_process.ReadBytes(hit.Address, buf, sz, out int read) && read >= sz)
                {
                    if (activeTransform.IsActive)
                    {
                        hit.DisplayValue = ValueCodec.FormatCustomValue(activeTransform, buf.AsSpan(0, 4));
                    }
                    else if (ValueCodec.TryDecodeToDouble(hit.ValueType, buf.AsSpan(0, sz), out double val))
                    {
                        hit.DisplayValue = ValueCodec.FormatNumber(hit.ValueType, val);
                    }
                }
            }
        }

        public void RemoveDisplayMirrors()
        {
            lock (_stateLock)
            {
                SyncVerifyStatusesFromVisibleLocked();
                static bool IsJunk(VerifyStatus st) =>
                    st == VerifyStatus.DisplayMirror ||
                    st == VerifyStatus.LinkedMirror ||
                    st == VerifyStatus.HighJitterHud ||
                    st == VerifyStatus.Unreadable;

                _visibleHits = _visibleHits.Where(h => !IsJunk(h.VerifyStatus)).ToList();
                _records = _records.Where(r => !IsJunk(r.VerifyStatus)).ToArray();
            }
        }

        public void SortVisibleHitsByScore()
        {
            lock (_stateLock)
            {
                _visibleHits = _visibleHits
                    .OrderByDescending(h => h.RealScore)
                    .ThenByDescending(h => h.VerifyStatus == VerifyStatus.LinkedSource)
                    .ThenByDescending(h => h.VerifyStatus == VerifyStatus.VerifiedReal)
                    .ThenBy(h => h.Address)
                    .ToList();
            }
        }

        private void SyncVerifyStatusesFromVisibleLocked()
        {
            if (_visibleHits.Count == 0 || _records.Length == 0) return;

            var statusMap = new Dictionary<(ulong Addr, ScanValueType Type), VerifyStatus>(_visibleHits.Count);
            for (int i = 0; i < _visibleHits.Count; i++)
            {
                ScanHit h = _visibleHits[i];
                if (h.VerifyStatus != VerifyStatus.Unverified)
                    statusMap[(h.Address, h.ValueType)] = h.VerifyStatus;
            }

            if (statusMap.Count == 0) return;

            for (int i = 0; i < _records.Length; i++)
            {
                if (statusMap.TryGetValue((_records[i].Address, _records[i].ValueType), out VerifyStatus st))
                    _records[i].VerifyStatus = st;
            }
        }

        private List<MemoryRegion> QueryScanRegions()
        {
            bool includeMapped = AppSettings.Current.ScanMappedMemory;
            List<MemoryRegion> regions = _process.QueryRegions(
                writableOnly: true,
                includeImages: true,
                includeMapped: includeMapped,
                skipUnpaged: SkipUnpagedMemory);

            return regions
                .OrderByDescending(r => r.Type == MEM_PRIVATE)
                .ThenBy(r => r.BaseAddress)
                .ToList();
        }

        private delegate void ChunkScanCallback(
            ReadOnlySpan<byte> span,
            int advanceBytes,
            ulong chunkBase,
            List<ScanRecord> localList,
            ref int globalHitCount);

        private ScanRecord[] ExecuteParallelRegionScan(
            List<MemoryRegion> regions,
            ChunkScanCallback scanChunk,
            string statusLabel,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            int chunkBytes = Math.Clamp(AppSettings.Current.ScanChunkSizeMB, 2, 16) * 1024 * 1024;
            int workerCount = Math.Clamp(AppSettings.Current.MaxScanThreads, 1, Math.Max(1, regions.Count));
            long totalBytes = regions.Sum(r => (long)r.RegionSize);
            long processedBytes = 0;
            long lastReportMs = 0;
            int hitCount = 0;
            int nextRegion = -1;

            var perWorker = new List<ScanRecord>[workerCount];
            var threads = new Thread[workerCount];

            for (int w = 0; w < workerCount; w++)
            {
                int workerId = w;
                perWorker[workerId] = new List<ScanRecord>(8192);

                threads[w] = new Thread(() =>
                {
                    const int overlap = 8;
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkBytes + overlap);
                    long bytesSinceYield = 0;

                    try
                    {
                        while (!ct.IsCancellationRequested && Volatile.Read(ref hitCount) < MaxStoredResults)
                        {
                            int rIdx = Interlocked.Increment(ref nextRegion);
                            if (rIdx >= regions.Count) break;

                            MemoryRegion region = regions[rIdx];
                            ulong offset = 0;

                            while (offset < region.RegionSize && !ct.IsCancellationRequested && Volatile.Read(ref hitCount) < MaxStoredResults)
                            {
                                ulong remaining = region.RegionSize - offset;
                                int toRead = (int)Math.Min((ulong)(chunkBytes + overlap), remaining);
                                int advance = (int)Math.Min((ulong)chunkBytes, remaining);
                                ulong chunkBase = region.BaseAddress + offset;

                                if (_process.ReadBytes(chunkBase, buffer, toRead, out int read) && read >= 4)
                                {
                                    scanChunk(buffer.AsSpan(0, read), advance, chunkBase, perWorker[workerId], ref hitCount);
                                }

                                offset += (ulong)advance;
                                bytesSinceYield += advance;
                                long done = Interlocked.Add(ref processedBytes, advance);

                                if (bytesSinceYield >= 32L * 1024 * 1024)
                                {
                                    bytesSinceYield = 0;
                                    Thread.Sleep(1);
                                }

                                if (totalBytes > 0)
                                {
                                    long now = Environment.TickCount64;
                                    long prev = Interlocked.Read(ref lastReportMs);
                                    if (now - prev >= 90 && Interlocked.CompareExchange(ref lastReportMs, now, prev) == prev)
                                    {
                                        int pct = (int)Math.Clamp((done * 100L) / totalBytes, 0, 100);
                                        progress?.Report((pct, $"{statusLabel} {pct}%  |  HITS: {Volatile.Read(ref hitCount):N0}"));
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
            if (ct.IsCancellationRequested) return Array.Empty<ScanRecord>();

            int total = perWorker.Sum(l => l.Count);
            var merged = new ScanRecord[total];
            int dst = 0;
            for (int w = 0; w < workerCount; w++)
            {
                perWorker[w].CopyTo(merged, dst);
                dst += perWorker[w].Count;
            }
            return merged;
        }

        private static void ScanChunkMultiType(
            ReadOnlySpan<byte> span,
            int advanceBytes,
            ulong chunkBase,
            double target,
            bool isWholeInput,
            bool checkInt32,
            int targetInt32,
            bool checkScaled100,
            int scaled100Min,
            int scaled100Max,
            bool checkScaled1000,
            int scaled1000Min,
            int scaled1000Max,
            List<ScanRecord> localList,
            ref int hitCount)
        {
            int maxStart4 = Math.Min(advanceBytes - 1, span.Length - 4);
            int maxStart8 = Math.Min(advanceBytes - 1, span.Length - 8);

            for (int i = 0; i <= maxStart4; i += 4)
            {
                if (Volatile.Read(ref hitCount) >= MaxStoredResults) return;

                ReadOnlySpan<byte> slice4 = span.Slice(i, 4);
                int i32 = BinaryPrimitives.ReadInt32LittleEndian(slice4);

                if (checkInt32 && i32 == targetInt32)
                {
                    if (Interlocked.Increment(ref hitCount) <= MaxStoredResults)
                    {
                        ulong bits = (uint)i32;
                        localList.Add(new ScanRecord
                        {
                            Address = chunkBase + (ulong)i,
                            RawBits = bits,
                            PrevBits = bits,
                            ValueType = ScanValueType.Int32
                        });
                    }
                }

                if (checkScaled100 && i32 >= scaled100Min && i32 <= scaled100Max)
                {
                    if (Interlocked.Increment(ref hitCount) <= MaxStoredResults)
                    {
                        ulong bits = (uint)i32;
                        localList.Add(new ScanRecord
                        {
                            Address = chunkBase + (ulong)i,
                            RawBits = bits,
                            PrevBits = bits,
                            ValueType = ScanValueType.ScaledInt32x100
                        });
                    }
                }

                if (checkScaled1000 && i32 >= scaled1000Min && i32 <= scaled1000Max)
                {
                    if (Interlocked.Increment(ref hitCount) <= MaxStoredResults)
                    {
                        ulong bits = (uint)i32;
                        localList.Add(new ScanRecord
                        {
                            Address = chunkBase + (ulong)i,
                            RawBits = bits,
                            PrevBits = bits,
                            ValueType = ScanValueType.ScaledInt32x1000
                        });
                    }
                }

                float f32 = BinaryPrimitives.ReadSingleLittleEndian(slice4);
                if (float.IsFinite(f32) && ValueCodec.MatchesExact(ScanValueType.Float, f32, target, isWholeInput))
                {
                    if (Interlocked.Increment(ref hitCount) <= MaxStoredResults)
                    {
                        ulong bits = BitConverter.SingleToUInt32Bits(f32);
                        localList.Add(new ScanRecord
                        {
                            Address = chunkBase + (ulong)i,
                            RawBits = bits,
                            PrevBits = bits,
                            ValueType = ScanValueType.Float
                        });
                    }
                }

                if (i <= maxStart8 && (i & 7) == 0)
                {
                    ReadOnlySpan<byte> slice8 = span.Slice(i, 8);
                    double d64 = BinaryPrimitives.ReadDoubleLittleEndian(slice8);
                    if (double.IsFinite(d64) && ValueCodec.MatchesExact(ScanValueType.Double, d64, target, isWholeInput))
                    {
                        if (Interlocked.Increment(ref hitCount) <= MaxStoredResults)
                        {
                            ulong bits = BitConverter.DoubleToUInt64Bits(d64);
                            localList.Add(new ScanRecord
                            {
                                Address = chunkBase + (ulong)i,
                                RawBits = bits,
                                PrevBits = bits,
                                ValueType = ScanValueType.Double
                            });
                        }
                    }
                }
            }
        }

        private List<ScanHit> BuildVisibleHits(ScanRecord[] records, int maxCount, CustomTransformConfig transform)
        {
            int cap = Math.Min(maxCount, records.Length);
            var list = new List<ScanHit>(cap);
            Span<byte> curSpan = stackalloc byte[8];
            Span<byte> prevSpan = stackalloc byte[8];

            for (int i = 0; i < cap; i++)
            {
                ScanRecord r = records[i];
                int sz = transform.IsActive ? 4 : ValueCodec.GetByteSize(r.ValueType);

                ValueCodec.UnpackBits(r.RawBits, curSpan);
                ValueCodec.UnpackBits(r.PrevBits, prevSpan);

                byte[] rawCopy = curSpan.Slice(0, sz).ToArray();
                string formattedCur = transform.IsActive
                    ? ValueCodec.FormatCustomValue(transform, rawCopy)
                    : ValueCodec.FormatValue(r.ValueType, rawCopy);
                string formattedPrev = transform.IsActive
                    ? ValueCodec.FormatCustomValue(transform, prevSpan.Slice(0, sz))
                    : ValueCodec.FormatValue(r.ValueType, prevSpan.Slice(0, sz));

                ModuleEntry? mod = _process.FindModuleContaining(r.Address);

                list.Add(new ScanHit
                {
                    Address = r.Address,
                    ValueType = r.ValueType,
                    RawBytes = rawCopy,
                    DisplayValue = formattedCur,
                    PreviousValue = formattedPrev,
                    VerifyStatus = r.VerifyStatus,
                    IsStatic = mod is not null,
                    ModuleLabel = mod is not null ? $"{mod.Name}+0x{r.Address - mod.BaseAddress:X}" : string.Empty,
                    VerifyNote = transform.IsActive ? transform.Summary : string.Empty
                });
            }

            return list;
        }

        private static Task<int> RunOnBelowNormalThreadAsync(Func<int> work)
        {
            var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { tcs.TrySetResult(work()); }
                catch (OperationCanceledException) { tcs.TrySetResult(-1); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            thread.Start();
            return tcs.Task;
        }

        public void Dispose() => Reset();
    }
}