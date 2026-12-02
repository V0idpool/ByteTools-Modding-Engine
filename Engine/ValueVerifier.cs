#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class SmartVerifyReport
    {
        public int TestedCount { get; set; }
        public int SourcesFound { get; set; }
        public int VerifiedRealCount { get; set; }
        public int LinkedMirrorsFound { get; set; }
        public int DisplayMirrorsFound { get; set; }
        public int HighJitterFound { get; set; }
        public int UeAttributePairsFound { get; set; }
        public ScanHit? TopRecommendation { get; set; }

        public int TotalReal => SourcesFound + VerifiedRealCount;
        public int TotalFakes => DisplayMirrorsFound + LinkedMirrorsFound + HighJitterFound;
    }

    public sealed class ValueVerifier
    {
        private readonly MemoryProcess _process;

        public ValueVerifier(MemoryProcess process)
        {
            _process = process;
        }

        public async Task<VerifyStatus> VerifyCandidateAsync(ScanHit hit, int settleDelayMs = 160, CancellationToken ct = default)
        {
            if (!_process.IsAttached || ct.IsCancellationRequested)
            {
                hit.VerifyStatus = ct.IsCancellationRequested ? VerifyStatus.Unverified : VerifyStatus.Unreadable;
                return hit.VerifyStatus;
            }

            if (!_process.ReadValue(hit.Address, hit.ValueType, out double originalVal, out byte[] originalRaw))
            {
                hit.VerifyStatus = VerifyStatus.Unreadable;
                hit.VerifyNote = "UNREADABLE";
                hit.RealScore = -1000;
                return hit.VerifyStatus;
            }

            hit.VerifyStatus = VerifyStatus.Testing;
            double nudgedVal = ValueCodec.ComputeNudgeTarget(hit.ValueType, originalVal);

            if (!_process.WriteNumber(hit.Address, hit.ValueType, nudgedVal))
            {
                hit.VerifyStatus = VerifyStatus.Unreadable;
                hit.VerifyNote = "WRITE DENIED";
                hit.RealScore = -1000;
                return hit.VerifyStatus;
            }

            try
            {
                if (!await DelayCancellableAsync(settleDelayMs, ct))
                {
                    hit.VerifyStatus = VerifyStatus.Unverified;
                    return hit.VerifyStatus;
                }

                if (!_process.ReadValue(hit.Address, hit.ValueType, out double afterVal, out _))
                {
                    hit.VerifyStatus = VerifyStatus.Unreadable;
                    return hit.VerifyStatus;
                }

                bool snappedBack = Math.Abs(afterVal - originalVal) <= 0.05;
                if (snappedBack)
                {
                    hit.VerifyStatus = VerifyStatus.DisplayMirror;
                    hit.VerifyNote = "HUD FAKE (REVERTED)";
                    hit.RealScore = -500;
                }
                else
                {
                    hit.VerifyStatus = VerifyStatus.VerifiedReal;
                    if (string.IsNullOrWhiteSpace(hit.VerifyNote))
                        hit.VerifyNote = "WRITABLE";
                    hit.RealScore = Math.Max(hit.RealScore, 200);
                }

                return hit.VerifyStatus;
            }
            finally
            {
                _process.WriteBytes(hit.Address, originalRaw);
            }
        }

        public async Task<(int VerifiedCount, int MirrorCount)> VerifyTopCandidatesAsync(
            IReadOnlyList<ScanHit> candidates,
            int maxToTest = 20,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            SmartVerifyReport report = await SmartVerifyAndClusterAsync(
                candidates,
                GameEngineType.Unknown,
                maxToTest,
                progress,
                ct);

            return (report.TotalReal, report.TotalFakes);
        }

        public async Task<SmartVerifyReport> SmartVerifyAndClusterAsync(
            IReadOnlyList<ScanHit> candidates,
            GameEngineType engineType,
            int maxToTest = 40,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            var report = new SmartVerifyReport();
            if (!_process.IsAttached || candidates.Count == 0) return report;

            int count = Math.Min(Math.Clamp(maxToTest, 1, 80), candidates.Count);
            var pool = new List<ScanHit>(count);
            for (int i = 0; i < count; i++)
            {
                ScanHit h = candidates[i];
                h.VerifyNote = string.Empty;
                h.LinkedSourceAddress = 0;
                h.LinkedMirrorCount = 0;
                h.RealScore = h.IsStatic ? 15 : 0;
                pool.Add(h);
            }

            progress?.Report((5, $"SAMPLING {count} CANDIDATES FOR HUD JITTER..."));
            int[] changeCounts = new int[count];
            double[] lastVals = new double[count];
            bool[] readable = new bool[count];

            for (int i = 0; i < count; i++)
            {
                readable[i] = _process.ReadValue(pool[i].Address, pool[i].ValueType, out lastVals[i], out _);
                if (!readable[i])
                {
                    pool[i].VerifyStatus = VerifyStatus.Unreadable;
                    pool[i].VerifyNote = "UNREADABLE";
                    pool[i].RealScore = -1000;
                }
            }

            for (int sample = 0; sample < 3; sample++)
            {
                if (!await DelayCancellableAsync(30, ct))
                {
                    progress?.Report((0, "VERIFICATION CANCELED"));
                    return report;
                }

                for (int i = 0; i < count; i++)
                {
                    if (!readable[i]) continue;
                    if (_process.ReadValue(pool[i].Address, pool[i].ValueType, out double cur, out _))
                    {
                        if (Math.Abs(cur - lastVals[i]) > 0.0005)
                        {
                            changeCounts[i]++;
                            lastVals[i] = cur;
                        }
                    }
                }
            }

            bool isUnreal = engineType == GameEngineType.UnrealEngine5 || engineType == GameEngineType.UnrealEngine4;

            for (int i = 0; i < count; i++)
            {
                if (!readable[i]) continue;
                ScanHit hit = pool[i];

                if (changeCounts[i] >= 3)
                {
                    hit.VerifyStatus = VerifyStatus.HighJitterHud;
                    hit.VerifyNote = "HIGH-JITTER HUD / TIMER";
                    hit.RealScore = -250;
                    report.HighJitterFound++;
                    continue;
                }

                if (HasAdjacentPairedAttribute(hit, lastVals[i]))
                {
                    hit.RealScore += isUnreal ? 60 : 35;
                    hit.VerifyNote = isUnreal ? "UE5 ATTR PAIR" : "PAIRED STAT";
                    report.UeAttributePairsFound++;
                }

                if (hit.ValueType == ScanValueType.Float || hit.ValueType == ScanValueType.Int32)
                    hit.RealScore += 10;
            }

            var testOrder = Enumerable.Range(0, count)
                .Where(i => readable[i] && pool[i].VerifyStatus != VerifyStatus.HighJitterHud)
                .OrderByDescending(i => pool[i].RealScore)
                .ThenBy(i => pool[i].Address)
                .ToList();

            double[] preSnapshots = new double[count];
            bool[] preValid = new bool[count];

            for (int step = 0; step < testOrder.Count; step++)
            {
                if (ct.IsCancellationRequested)
                {
                    progress?.Report((0, "VERIFICATION CANCELED"));
                    return report;
                }

                int idx = testOrder[step];
                ScanHit target = pool[idx];

                if (target.VerifyStatus == VerifyStatus.LinkedMirror)
                {
                    continue;
                }

                if (!_process.ReadValue(target.Address, target.ValueType, out double origVal, out byte[] origRaw))
                {
                    target.VerifyStatus = VerifyStatus.Unreadable;
                    target.RealScore = -1000;
                    continue;
                }

                for (int j = 0; j < count; j++)
                {
                    if (j == idx || !readable[j])
                    {
                        preValid[j] = false;
                        continue;
                    }
                    preValid[j] = _process.ReadValue(pool[j].Address, pool[j].ValueType, out preSnapshots[j], out _);
                }

                string existingTag = target.VerifyNote;
                target.VerifyStatus = VerifyStatus.Testing;
                double nudgedVal = ValueCodec.ComputeNudgeTarget(target.ValueType, origVal);
                double expectedDelta = nudgedVal - origVal;

                if (!_process.WriteNumber(target.Address, target.ValueType, nudgedVal))
                {
                    target.VerifyStatus = VerifyStatus.Unreadable;
                    target.VerifyNote = "WRITE DENIED";
                    target.RealScore = -1000;
                    continue;
                }

                report.TestedCount++;
                bool droveMirrors = false;

                try
                {
                    if (!await DelayCancellableAsync(145, ct))
                    {
                        target.VerifyStatus = VerifyStatus.Unverified;
                        return report;
                    }

                    if (!_process.ReadValue(target.Address, target.ValueType, out double afterVal, out _))
                    {
                        target.VerifyStatus = VerifyStatus.Unreadable;
                        target.RealScore = -1000;
                        continue;
                    }

                    bool snappedBack = Math.Abs(afterVal - origVal) <= 0.05;
                    if (snappedBack)
                    {
                        target.VerifyStatus = VerifyStatus.DisplayMirror;
                        target.VerifyNote = "HUD FAKE (REVERTED)";
                        target.RealScore = -500;
                        report.DisplayMirrorsFound++;
                    }
                    else
                    {
                        int drivenCount = 0;

                        for (int j = 0; j < count; j++)
                        {
                            if (!preValid[j] || j == idx) continue;
                            ScanHit other = pool[j];
                            if (other.Address == target.Address) continue;

                            if (!_process.ReadValue(other.Address, other.ValueType, out double otherAfter, out _))
                                continue;

                            double otherDelta = otherAfter - preSnapshots[j];
                            bool sameDelta = Math.Abs(otherDelta - expectedDelta) <= 0.15;
                            bool sameAbsValue = Math.Abs(otherAfter - nudgedVal) <= 0.15 && Math.Abs(preSnapshots[j] - nudgedVal) > 0.25;

                            if (sameDelta || sameAbsValue)
                            {
                                if (other.VerifyStatus != VerifyStatus.LinkedSource)
                                {
                                    if (other.VerifyStatus != VerifyStatus.LinkedMirror)
                                        report.LinkedMirrorsFound++;

                                    other.VerifyStatus = VerifyStatus.LinkedMirror;
                                    other.LinkedSourceAddress = target.Address;
                                    other.VerifyNote = $"MIRROR OF 0x{target.Address:X}";
                                    other.RealScore = -300;
                                }
                                drivenCount++;
                            }
                        }

                        target.LinkedMirrorCount = drivenCount;
                        if (drivenCount > 0)
                        {
                            droveMirrors = true;
                            target.VerifyStatus = VerifyStatus.LinkedSource;
                            target.RealScore += 500 + (drivenCount * 75);
                            string mirrorTag = $"REAL SOURCE ({drivenCount} MIRROR{(drivenCount == 1 ? "" : "S")})";
                            target.VerifyNote = string.IsNullOrEmpty(existingTag) ? mirrorTag : $"{mirrorTag} • {existingTag}";
                            report.SourcesFound++;
                        }
                        else
                        {
                            target.VerifyStatus = VerifyStatus.VerifiedReal;
                            target.RealScore += 200;
                            target.VerifyNote = string.IsNullOrEmpty(existingTag) ? "WRITABLE" : $"WRITABLE • {existingTag}";
                            report.VerifiedRealCount++;
                        }
                    }
                }
                finally
                {
                    _process.WriteBytes(target.Address, origRaw);
                }

                if (droveMirrors)
                {
                    await DelayCancellableAsync(35, ct);
                }

                int pct = 10 + (int)Math.Clamp(((step + 1) * 90L) / Math.Max(1, testOrder.Count), 0, 90);
                progress?.Report((pct,
                    $"VERIFY {step + 1}/{testOrder.Count}  |  SOURCES: {report.SourcesFound}  REAL: {report.VerifiedRealCount}  FAKES: {report.TotalFakes}"));
            }

            report.TopRecommendation = pool
                .Where(h => h.VerifyStatus == VerifyStatus.LinkedSource || h.VerifyStatus == VerifyStatus.VerifiedReal)
                .OrderByDescending(h => h.RealScore)
                .FirstOrDefault();

            string summary = report.SourcesFound > 0
                ? $"SMART VERIFY DONE  |  {report.SourcesFound} REAL SOURCE(S), {report.LinkedMirrorsFound} LINKED MIRROR(S), {report.DisplayMirrorsFound} HUD FAKE(S)"
                : $"SMART VERIFY DONE  |  {report.VerifiedRealCount} REAL WRITABLE, {report.TotalFakes} FAKE/JITTER FILTERED";

            progress?.Report((100, summary));
            return report;
        }

        private bool HasAdjacentPairedAttribute(ScanHit hit, double currentVal)
        {
            if (hit.ValueType != ScanValueType.Float && hit.ValueType != ScanValueType.Double)
                return false;

            if (Math.Abs(currentVal) < 0.001) return false;

            ulong step = (ulong)ValueCodec.GetByteSize(hit.ValueType);
            ulong[] neighbors =
            {
                hit.Address + step,
                hit.Address >= step ? hit.Address - step : 0UL
            };

            for (int i = 0; i < neighbors.Length; i++)
            {
                if (neighbors[i] < 0x10000UL) continue;
                if (_process.ReadValue(neighbors[i], hit.ValueType, out double neighborVal, out _))
                {
                    if (double.IsFinite(neighborVal) && Math.Abs(neighborVal - currentVal) <= 0.05)
                        return true;
                }
            }

            return false;
        }

        private static async Task<bool> DelayCancellableAsync(int totalMs, CancellationToken ct)
        {
            int elapsed = 0;
            while (elapsed < totalMs)
            {
                if (ct.IsCancellationRequested) return false;
                int step = Math.Min(25, totalMs - elapsed);
                await Task.Delay(step);
                elapsed += step;
            }
            return !ct.IsCancellationRequested;
        }
    }
}