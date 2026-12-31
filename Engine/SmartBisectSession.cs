#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class SmartBisectSession : IDisposable
    {
        private sealed class BisectBackup
        {
            public required ScanHit Hit { get; init; }
            public required byte[] OriginalRaw { get; init; }
            public required byte[] WrittenRaw { get; init; }
            public required double OriginalValue { get; init; }
        }

        private sealed class BisectFrame
        {
            public required List<ScanHit> Pool { get; init; }
            public required int StepNumber { get; init; }
        }

        private readonly MemoryProcess _process;
        private readonly object _sync = new();
        private readonly Stack<BisectFrame> _undoStack = new();
        private readonly List<BisectBackup> _currentlyModified = new();

        private List<ScanHit> _pool = new();
        private List<ScanHit> _testedHalf = new();
        private List<ScanHit> _otherHalf = new();
        private double? _customDelta;

        public bool IsActive { get; private set; }
        public int StepNumber { get; private set; }
        public int RemainingCount => _pool.Count;
        public int TestedHalfCount => _testedHalf.Count;
        public int EstimatedStepsLeft => _pool.Count <= 1 ? 0 : (int)Math.Ceiling(Math.Log2(_pool.Count));
        public bool CanUndo => IsActive && _undoStack.Count > 0;
        public ScanHit? Winner { get; private set; }
        public IReadOnlyList<ScanHit> CurrentPool => _pool;

        public string StatusSummary => !IsActive
            ? (Winner is not null
                ? $"BISECT LOCKED REAL ADDRESS: {Winner.AddressHex} ({Winner.DisplayValue})"
                : "BISECT IDLE")
            : $"BISECT STEP {StepNumber}  |  TESTING {TestedHalfCount}/{RemainingCount} CANDIDATES (~{EstimatedStepsLeft} CLICKS LEFT)  |  DID THE STAT CHANGE IN-GAME?";

        public SmartBisectSession(MemoryProcess process)
        {
            _process = process;
        }

        public bool Start(IReadOnlyList<ScanHit> candidates, double? customDelta, out string message)
        {
            lock (_sync)
            {
                CancelAndRestoreLocked();
                Winner = null;
                _undoStack.Clear();
                _customDelta = customDelta;

                if (!_process.IsAttached)
                {
                    message = "ATTACH TO A GAME FIRST";
                    return false;
                }

                var preferred = candidates
                    .Where(h => h.VerifyStatus != VerifyStatus.DisplayMirror &&
                                h.VerifyStatus != VerifyStatus.LinkedMirror &&
                                h.VerifyStatus != VerifyStatus.HighJitterHud &&
                                h.VerifyStatus != VerifyStatus.Unreadable)
                    .ToList();

                List<ScanHit> seed = preferred.Count >= 2 ? preferred : candidates.Where(h => h.VerifyStatus != VerifyStatus.Unreadable).ToList();

                if (seed.Count == 0)
                {
                    message = "NO READABLE CANDIDATES TO BISECT";
                    return false;
                }

                var deduped = new List<ScanHit>(Math.Min(500, seed.Count));
                ulong prevEnd = 0;
                foreach (ScanHit h in seed.OrderBy(x => x.Address))
                {
                    if (h.Address < prevEnd) continue;
                    deduped.Add(h);
                    prevEnd = h.Address + (ulong)ValueCodec.GetByteSize(h.ValueType);
                    if (deduped.Count >= 500) break;
                }

                if (deduped.Count == 1)
                {
                    Winner = deduped[0];
                    Winner.VerifyStatus = VerifyStatus.VerifiedReal;
                    Winner.VerifyNote = "ONLY CANDIDATE";
                    Winner.RealScore = Math.Max(Winner.RealScore, 500);
                    message = $"ONLY 1 CANDIDATE LEFT: {Winner.AddressHex}";
                    return true;
                }

                _pool = deduped;
                IsActive = true;
                StepNumber = 1;

                ApplyCurrentSplit();
                message = StatusSummary;
                return true;
            }
        }

        public (bool Finished, ScanHit? Winner, string Message) ReportInGameResult(bool changedInGame)
        {
            lock (_sync)
            {
                if (!IsActive)
                    return (true, Winner, "NO ACTIVE BISECT SESSION");

                RestoreModified();

                _undoStack.Push(new BisectFrame
                {
                    Pool = _pool.ToList(),
                    StepNumber = StepNumber
                });

                List<ScanHit> kept = changedInGame ? _testedHalf : _otherHalf;
                List<ScanHit> eliminated = changedInGame ? _otherHalf : _testedHalf;

                for (int i = 0; i < eliminated.Count; i++)
                {
                    if (eliminated[i].VerifyStatus == VerifyStatus.Unverified || eliminated[i].VerifyStatus == VerifyStatus.Testing)
                    {
                        eliminated[i].VerifyStatus = VerifyStatus.DisplayMirror;
                        eliminated[i].VerifyNote = "ELIMINATED BY BISECT";
                        eliminated[i].RealScore = -400;
                    }
                }

                _pool = kept;

                if (_pool.Count <= 1)
                {
                    IsActive = false;
                    Winner = _pool.FirstOrDefault();
                    if (Winner is not null)
                    {
                        Winner.VerifyStatus = VerifyStatus.VerifiedReal;
                        Winner.VerifyNote = "BISECT CONFIRMED REAL";
                        Winner.RealScore = 1000;
                        return (true, Winner, $"BISECT FOUND REAL ADDRESS: {Winner.AddressHex} ({Winner.DisplayValue})");
                    }
                    return (true, null, "BISECT COMPLETED WITH 0 MATCHES");
                }

                StepNumber++;
                ApplyCurrentSplit();
                return (false, null, StatusSummary);
            }
        }

        public bool UndoStep(out string message)
        {
            lock (_sync)
            {
                if (!IsActive || _undoStack.Count == 0)
                {
                    message = "NOTHING TO UNDO IN BISECT";
                    return false;
                }

                RestoreModified();
                BisectFrame prev = _undoStack.Pop();
                _pool = prev.Pool;
                StepNumber = prev.StepNumber;

                for (int i = 0; i < _pool.Count; i++)
                {
                    if (_pool[i].VerifyNote == "ELIMINATED BY BISECT")
                    {
                        _pool[i].VerifyStatus = VerifyStatus.Unverified;
                        _pool[i].VerifyNote = string.Empty;
                        _pool[i].RealScore = 0;
                    }
                }

                ApplyCurrentSplit();
                message = $"UNDID LAST CLICK  |  {StatusSummary}";
                return true;
            }
        }

        public void CancelAndRestore()
        {
            lock (_sync) CancelAndRestoreLocked();
        }

        private void CancelAndRestoreLocked()
        {
            RestoreModified();
            IsActive = false;
            StepNumber = 0;
            _pool.Clear();
            _testedHalf.Clear();
            _otherHalf.Clear();
            _undoStack.Clear();
        }

        private void ApplyCurrentSplit()
        {
            RestoreModified();

            int mid = Math.Max(1, _pool.Count / 2);
            _testedHalf = _pool.Take(mid).ToList();
            _otherHalf = _pool.Skip(mid).ToList();

            for (int i = 0; i < _testedHalf.Count; i++)
            {
                ScanHit hit = _testedHalf[i];
                if (!_process.ReadValue(hit.Address, hit.ValueType, out double origVal, out byte[] origRaw))
                    continue;

                double testVal = _customDelta.HasValue && Math.Abs(_customDelta.Value) > 0.0001
                    ? origVal + _customDelta.Value
                    : ComputeVisibleBisectTestValue(hit.ValueType, origVal);

                if (!ValueCodec.TryEncodeNumber(hit.ValueType, testVal, out byte[] testRaw))
                    continue;

                if (_process.WriteBytes(hit.Address, testRaw))
                {
                    _currentlyModified.Add(new BisectBackup
                    {
                        Hit = hit,
                        OriginalRaw = origRaw,
                        WrittenRaw = testRaw,
                        OriginalValue = origVal
                    });
                }
            }
        }

        private void RestoreModified()
        {
            if (_currentlyModified.Count == 0) return;

            if (_process.HasHandle)
            {
                for (int i = _currentlyModified.Count - 1; i >= 0; i--)
                {
                    BisectBackup b = _currentlyModified[i];
                    byte[]? current = _process.ReadBytesExact(b.Hit.Address, b.WrittenRaw.Length);
                    if (current is not null && current.AsSpan().SequenceEqual(b.WrittenRaw))
                        _process.WriteBytes(b.Hit.Address, b.OriginalRaw);
                }
            }

            _currentlyModified.Clear();
        }

        private static double ComputeVisibleBisectTestValue(ScanValueType type, double current)
        {
            if (type == ScanValueType.Byte)
                return current >= 5 ? current - 3 : current + 3;

            double abs = Math.Abs(current);
            if (abs >= 20.0) return current - Math.Round(Math.Clamp(abs * 0.10, 2.0, 25.0));
            if (abs >= 2.0) return current - 1.0;
            return current + 1.0;
        }

        public void Dispose() => CancelAndRestore();
    }
}