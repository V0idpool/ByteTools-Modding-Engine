#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class FreezeWatchdog : IDisposable
    {
        private readonly MemoryProcess _process;
        private readonly CodeCaveManager? _caveManager;
        private readonly object _entriesLock = new();
        private readonly List<WatchEntry> _entries = new();
        private WatchEntry[] _snapshot = Array.Empty<WatchEntry>();
        private CancellationTokenSource? _cts;
        private Thread? _worker;

        public event Action? EntriesUpdated;
        public event Action? TargetProcessExited;

        public FreezeWatchdog(MemoryProcess process, CodeCaveManager? caveManager = null)
        {
            _process = process;
            _caveManager = caveManager;
        }

        private void RebuildSnapshotLocked() => _snapshot = _entries.ToArray();

        public IReadOnlyList<WatchEntry> GetSnapshot() => Volatile.Read(ref _snapshot);

        public void SetEntries(IEnumerable<WatchEntry> entries)
        {
            lock (_entriesLock)
            {
                _entries.Clear();
                _entries.AddRange(entries);
                RebuildSnapshotLocked();
            }
        }

        public void AddOrUpdateEntry(WatchEntry entry)
        {
            lock (_entriesLock)
            {
                int idx = _entries.FindIndex(e => e.Id == entry.Id);
                if (idx >= 0) _entries[idx] = entry;
                else _entries.Add(entry);
                RebuildSnapshotLocked();
            }
        }

        public void RemoveEntry(string id)
        {
            lock (_entriesLock)
            {
                _entries.RemoveAll(e => e.Id == id);
                RebuildSnapshotLocked();
            }
        }

        public void Clear()
        {
            lock (_entriesLock)
            {
                _entries.Clear();
                RebuildSnapshotLocked();
            }
        }

        public void Start()
        {
            Stop();
            var cts = new CancellationTokenSource();
            Volatile.Write(ref _cts, cts);
            var worker = new Thread(() => RunLoop(cts))
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            Volatile.Write(ref _worker, worker);
            worker.Start();
        }

        public void Stop()
        {
            CancellationTokenSource? cts = Interlocked.Exchange(ref _cts, null);
            Thread? worker = Interlocked.Exchange(ref _worker, null);

            if (cts is not null)
            {
                try { cts.Cancel(); } catch (ObjectDisposedException) { }
            }

            if (worker is not null && worker.IsAlive && Thread.CurrentThread != worker)
            {
                try { worker.Join(500); } catch { }
            }
        }

        private void RunLoop(CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            bool wasAttached = _process.IsAttached;
            int tickCounter = 0;
            bool anyChanged = false;

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        if (!_process.IsAttached)
                        {
                            if (wasAttached)
                            {
                                wasAttached = false;
                                TargetProcessExited?.Invoke();
                            }
                            if (ct.WaitHandle.WaitOne(250)) break;
                            continue;
                        }

                        wasAttached = true;
                        tickCounter++;
                        bool recheckPointers = (tickCounter % 15) == 0;

                        WatchEntry[] list = Volatile.Read(ref _snapshot);
                        bool safeBounds = AppSettings.Current.SafeFreezeBounds;

                        for (int i = 0; i < list.Length && !ct.IsCancellationRequested; i++)
                        {
                            if (ProcessEntryTick(list[i], recheckPointers, safeBounds))
                                anyChanged = true;
                        }

                        if (anyChanged && (tickCounter % 3) == 0)
                        {
                            anyChanged = false;
                            EntriesUpdated?.Invoke();
                        }
                    }
                    catch (Exception ex)
                    {
                        ExceptionHandler.LogError(ex);
                    }

                    if (ct.WaitHandle.WaitOne(Math.Clamp(AppSettings.Current.FreezeIntervalMs, 15, 1000)))
                        break;
                }
            }
            finally
            {
                cts.Dispose();
            }
        }

        private bool ProcessEntryTick(WatchEntry entry, bool recheckPointers, bool safeBounds)
        {
            lock (entry.SyncRoot)
            {
                ulong prevAddr = entry.CurrentAddress;
                string prevVal = entry.CurrentValue;
                bool prevPaused = entry.FreezePausedByWatchdog;

                if (_caveManager is not null && _caveManager.TryReadCapturedAddress(entry.Id, out ulong caveAddr))
                    entry.CurrentAddress = caveAddr;

                if (entry.CurrentAddress < 0x10000UL && entry.PointerChains.Count > 0)
                    TryHealPointerLocked(entry);
                else if (recheckPointers && entry.PointerChains.Count > 0)
                    TryRefreshPrimaryChainLocked(entry);

                if (entry.CurrentAddress < 0x10000UL)
                {
                    entry.CurrentValue = "Unresolved";
                    entry.FreezePausedByWatchdog = entry.Frozen;
                    return HasChanged(entry, prevAddr, prevVal, prevPaused);
                }

                if (entry.IsBitField)
                {
                    if (!_process.ReadBit(entry.CurrentAddress, entry.BitMask, out bool liveBit))
                    {
                        if (!(entry.PointerChains.Count > 0 && TryHealPointerLocked(entry) &&
                              _process.ReadBit(entry.CurrentAddress, entry.BitMask, out liveBit)))
                        {
                            entry.CurrentValue = "Unreadable";
                            entry.FreezePausedByWatchdog = entry.Frozen;
                            return HasChanged(entry, prevAddr, prevVal, prevPaused);
                        }
                    }

                    entry.FreezePausedByWatchdog = false;

                    if (entry.Frozen && !string.IsNullOrWhiteSpace(entry.FrozenValue))
                    {
                        string trimmed = entry.FrozenValue.Trim();
                        bool targetBit = trimmed == "1" || trimmed.Equals("true", StringComparison.OrdinalIgnoreCase);
                        if (liveBit != targetBit)
                        {
                            _process.WriteBit(entry.CurrentAddress, entry.BitMask, targetBit);
                            liveBit = targetBit;
                        }
                    }

                    entry.CurrentValue = liveBit ? "1" : "0";
                    entry.LastUpdatedUtc = DateTime.UtcNow;
                    return HasChanged(entry, prevAddr, prevVal, prevPaused);
                }

                if (!_process.ReadValue(entry.CurrentAddress, entry.ValueType, out double liveVal, out _))
                {
                    if (!(entry.PointerChains.Count > 0 && TryHealPointerLocked(entry) &&
                          _process.ReadValue(entry.CurrentAddress, entry.ValueType, out liveVal, out _)))
                    {
                        entry.CurrentValue = "Unreadable";
                        entry.FreezePausedByWatchdog = entry.Frozen;
                        return HasChanged(entry, prevAddr, prevVal, prevPaused);
                    }
                }

                if (safeBounds && !IsWithinSanityBounds(entry, liveVal))
                {
                    if (entry.PointerChains.Count > 0 && TryHealPointerLocked(entry) &&
                        _process.ReadValue(entry.CurrentAddress, entry.ValueType, out double healedVal, out _) &&
                        IsWithinSanityBounds(entry, healedVal))
                    {
                        liveVal = healedVal;
                    }
                    else
                    {
                        entry.CurrentValue = ValueCodec.FormatNumber(entry.ValueType, liveVal);
                        entry.FreezePausedByWatchdog = entry.Frozen;
                        return HasChanged(entry, prevAddr, prevVal, prevPaused);
                    }
                }

                entry.FreezePausedByWatchdog = false;

                if (entry.Frozen && !string.IsNullOrWhiteSpace(entry.FrozenValue) &&
                    ValueCodec.TryParseDouble(entry.FrozenValue, out double desired))
                {
                    if (safeBounds && !IsWithinSanityBounds(entry, desired))
                        entry.FreezePausedByWatchdog = true;
                    else if (Math.Abs(liveVal - desired) > 0.001)
                    {
                        _process.WriteNumber(entry.CurrentAddress, entry.ValueType, desired);
                        liveVal = desired;
                    }
                }

                entry.CurrentValue = ValueCodec.FormatNumber(entry.ValueType, liveVal);
                entry.LastUpdatedUtc = DateTime.UtcNow;
                return HasChanged(entry, prevAddr, prevVal, prevPaused);
            }
        }

        private void TryRefreshPrimaryChainLocked(WatchEntry entry)
        {
            PointerChain primary = entry.PointerChains[0];
            if (!_process.ResolvePointerChain(primary, out ulong resolved) || resolved == entry.CurrentAddress)
                return;

            if (entry.IsBitField)
            {
                if (_process.ReadBit(resolved, entry.BitMask, out bool bitVal))
                {
                    entry.CurrentAddress = resolved;
                    primary.LastValidValue = bitVal ? "1" : "0";
                }
                return;
            }

            if (_process.ReadValue(resolved, entry.ValueType, out double val, out _) &&
                IsWithinSanityBounds(entry, val))
            {
                entry.CurrentAddress = resolved;
                primary.LastValidValue = ValueCodec.FormatNumber(entry.ValueType, val);
            }
        }

        private static bool HasChanged(WatchEntry e, ulong prevAddr, string prevVal, bool prevPaused) =>
            e.CurrentAddress != prevAddr ||
            !string.Equals(e.CurrentValue, prevVal, StringComparison.Ordinal) ||
            e.FreezePausedByWatchdog != prevPaused;

        private bool TryHealPointerLocked(WatchEntry entry)
        {
            var chains = entry.PointerChains;
            if (chains.Count == 0) return false;

            for (int i = 0; i < chains.Count; i++)
            {
                PointerChain chain = chains[i];
                if (entry.IsBitField)
                {
                    if (_process.ResolvePointerChain(chain, out ulong resolvedBit) &&
                        _process.ReadBit(resolvedBit, entry.BitMask, out bool bitVal))
                    {
                        entry.CurrentAddress = resolvedBit;
                        chain.LastValidValue = bitVal ? "1" : "0";
                        return true;
                    }
                    continue;
                }

                if (_process.ResolvePointerChain(chain, out ulong resolved) &&
                    _process.ReadValue(resolved, entry.ValueType, out double val, out _) &&
                    IsWithinSanityBounds(entry, val))
                {
                    entry.CurrentAddress = resolved;
                    chain.LastValidValue = ValueCodec.FormatNumber(entry.ValueType, val);
                    return true;
                }
            }

            return false;
        }

        private static bool IsWithinSanityBounds(WatchEntry entry, double val)
        {
            if (!double.IsFinite(val)) return false;
            if (entry.MinSanity.HasValue && val < entry.MinSanity.Value) return false;
            if (entry.MaxSanity.HasValue && val > entry.MaxSanity.Value) return false;
            return Math.Abs(val) < 1e12;
        }

        public void Dispose() => Stop();
    }
}