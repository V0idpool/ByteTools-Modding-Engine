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
        private CancellationTokenSource? _cts;
        private Thread? _worker;

        public event Action? EntriesUpdated;
        public event Action? TargetProcessExited;

        public FreezeWatchdog(MemoryProcess process, CodeCaveManager? caveManager = null)
        {
            _process = process;
            _caveManager = caveManager;
        }

        public IReadOnlyList<WatchEntry> GetSnapshot()
        {
            lock (_entriesLock) return _entries.ToList();
        }

        public void SetEntries(IEnumerable<WatchEntry> entries)
        {
            lock (_entriesLock)
            {
                _entries.Clear();
                _entries.AddRange(entries);
            }
        }

        public void AddOrUpdateEntry(WatchEntry entry)
        {
            lock (_entriesLock)
            {
                int idx = _entries.FindIndex(e => e.Id == entry.Id);
                if (idx >= 0) _entries[idx] = entry;
                else _entries.Add(entry);
            }
        }

        public void RemoveEntry(string id)
        {
            lock (_entriesLock) _entries.RemoveAll(e => e.Id == id);
        }

        public void Clear()
        {
            lock (_entriesLock) _entries.Clear();
        }

        public void Start()
        {
            Stop();
            var cts = new CancellationTokenSource();
            _cts = cts;
            _worker = new Thread(() => RunLoop(cts.Token))
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            _worker.Start();
        }

        public void Stop()
        {
            CancellationTokenSource? cts = _cts;
            Thread? worker = _worker;
            _cts = null;
            _worker = null;

            if (cts is not null)
            {
                try { cts.Cancel(); } catch { }
            }

            if (worker is not null && worker.IsAlive)
            {
                try { worker.Join(500); } catch { }
            }

            cts?.Dispose();
        }

        private void RunLoop(CancellationToken ct)
        {
            bool wasAttached = _process.IsAttached;
            int tickCounter = 0;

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

                    List<WatchEntry> list;
                    lock (_entriesLock) list = _entries.ToList();

                    bool safeBounds = AppSettings.Current.SafeFreezeBounds;

                    for (int i = 0; i < list.Count && !ct.IsCancellationRequested; i++)
                    {
                        ProcessEntryTick(list[i], recheckPointers, safeBounds);
                    }

                    if ((tickCounter % 3) == 0)
                    {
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

        private void ProcessEntryTick(WatchEntry entry, bool recheckPointers, bool safeBounds)
        {
            lock (entry.SyncRoot)
            {
                if (_caveManager is not null && _caveManager.TryReadCapturedAddress(entry.Id, out ulong caveAddr))
                {
                    entry.CurrentAddress = caveAddr;
                }

                if ((entry.CurrentAddress < 0x10000UL || recheckPointers) && entry.PointerChains.Count > 0)
                {
                    TryHealPointerLocked(entry);
                }

                if (entry.CurrentAddress < 0x10000UL)
                {
                    entry.CurrentValue = "UNRESOLVED";
                    entry.FreezePausedByWatchdog = entry.Frozen;
                    return;
                }

                if (entry.IsBitField)
                {
                    if (!_process.ReadBit(entry.CurrentAddress, entry.BitMask, out bool liveBit))
                    {
                        if (!(entry.PointerChains.Count > 0 && TryHealPointerLocked(entry) &&
                              _process.ReadBit(entry.CurrentAddress, entry.BitMask, out liveBit)))
                        {
                            entry.CurrentValue = "UNREADABLE";
                            entry.FreezePausedByWatchdog = entry.Frozen;
                            return;
                        }
                    }

                    entry.FreezePausedByWatchdog = false;

                    if (entry.Frozen && !string.IsNullOrWhiteSpace(entry.FrozenValue))
                    {
                        bool targetBit = entry.FrozenValue is "1" or "true" or "True" or "TRUE";
                        if (liveBit != targetBit)
                        {
                            _process.WriteBit(entry.CurrentAddress, entry.BitMask, targetBit);
                            liveBit = targetBit;
                        }
                    }

                    entry.CurrentValue = liveBit ? "1" : "0";
                    entry.LastUpdatedUtc = DateTime.UtcNow;
                    return;
                }
                if (!_process.ReadValue(entry.CurrentAddress, entry.ValueType, out double liveVal, out _))
                {
                    if (entry.PointerChains.Count > 0 && TryHealPointerLocked(entry))
                    {
                        if (!_process.ReadValue(entry.CurrentAddress, entry.ValueType, out liveVal, out _))
                        {
                            entry.CurrentValue = "UNREADABLE";
                            entry.FreezePausedByWatchdog = entry.Frozen;
                            return;
                        }
                    }
                    else
                    {
                        entry.CurrentValue = "UNREADABLE";
                        entry.FreezePausedByWatchdog = entry.Frozen;
                        return;
                    }
                }

                if (safeBounds && !IsWithinSanityBounds(entry, liveVal))
                {
                    entry.CurrentValue = ValueCodec.FormatNumber(entry.ValueType, liveVal);
                    entry.FreezePausedByWatchdog = entry.Frozen;
                    return;
                }

                entry.FreezePausedByWatchdog = false;

                if (entry.Frozen && !string.IsNullOrWhiteSpace(entry.FrozenValue) &&
                    ValueCodec.TryParseDouble(entry.FrozenValue, out double desired) &&
                    Math.Abs(liveVal - desired) > 0.001)
                {
                    _process.WriteNumber(entry.CurrentAddress, entry.ValueType, desired);
                    liveVal = desired;
                }

                entry.CurrentValue = ValueCodec.FormatNumber(entry.ValueType, liveVal);
                entry.LastUpdatedUtc = DateTime.UtcNow;
            }
        }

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