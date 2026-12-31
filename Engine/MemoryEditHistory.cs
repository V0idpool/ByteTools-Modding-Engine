#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class MemoryEditHistory
    {
        private const int MaxEntries = 250;
        private readonly MemoryProcess _process;
        private readonly object _lock = new();
        private readonly List<MemoryEditSnapshot> _history = new();

        public int Count
        {
            get { lock (_lock) return _history.Count; }
        }

        public MemoryEditHistory(MemoryProcess process)
        {
            _process = process;
        }

        public bool WriteNumberWithUndo(ulong address, ScanValueType type, double newValue, string label)
        {
            if (!_process.IsAttached || address < 0x10000UL) return false;

            if (!_process.ReadValue(address, type, out double beforeVal, out byte[] beforeRaw))
                return false;

            if (!_process.WriteNumber(address, type, newValue))
                return false;

            RecordSnapshot(new MemoryEditSnapshot
            {
                Label = label,
                Address = address,
                ValueType = type,
                OriginalBytes = beforeRaw,
                BeforeText = ValueCodec.FormatNumber(type, beforeVal),
                AfterText = ValueCodec.FormatNumber(type, newValue)
            });

            return true;
        }
        public bool WriteBitWithUndo(ulong address, byte bitMask, int bitIndex, bool newValue, string label)
        {
            if (!_process.IsAttached || address < 0x10000UL || bitMask == 0)
                return false;

            byte[]? beforeBytes = _process.ReadBytesExact(address, 1);
            if (beforeBytes is null) return false;

            bool oldBit = (beforeBytes[0] & bitMask) != 0;
            byte updatedByte = newValue
                ? (byte)(beforeBytes[0] | bitMask)
                : (byte)(beforeBytes[0] & ~bitMask);

            if (!_process.WriteBytes(address, new[] { updatedByte }))
                return false;

            RecordSnapshot(new MemoryEditSnapshot
            {
                Label = string.IsNullOrWhiteSpace(label) ? $"Bit{bitIndex}_0x{address:X}" : label,
                Address = address,
                ValueType = ScanValueType.Byte,
                OriginalBytes = beforeBytes,
                BitMask = bitMask,
                OldBitValue = oldBit,
                BeforeText = oldBit ? "1 (bit)" : "0 (bit)",
                AfterText = newValue ? "1 (bit)" : "0 (bit)"
            });

            return true;
        }
        public bool UndoLast(out MemoryEditSnapshot? restored)
        {
            restored = null;
            if (!_process.IsAttached) return false;

            MemoryEditSnapshot snap;
            lock (_lock)
            {
                if (_history.Count == 0) return false;
                snap = _history[^1];
                _history.RemoveAt(_history.Count - 1);
            }

            bool ok = RestoreSnapshot(snap);
            if (ok) restored = snap;
            return ok;
        }

        public int RestoreAll()
        {
            if (!_process.IsAttached) return 0;

            List<MemoryEditSnapshot> toRestore;
            lock (_lock)
            {
                if (_history.Count == 0) return 0;
                toRestore = _history.ToList();
                _history.Clear();
            }

            int restoredCount = 0;
            for (int i = toRestore.Count - 1; i >= 0; i--)
            {
                if (RestoreSnapshot(toRestore[i]))
                    restoredCount++;
            }

            return restoredCount;
        }

        private bool RestoreSnapshot(MemoryEditSnapshot snap)
        {
            if (snap.BitMask != 0 && snap.BitMask != 0xFF)
                return _process.WriteBit(snap.Address, snap.BitMask, snap.OldBitValue);
            return snap.OriginalBytes.Length > 0 && _process.WriteBytes(snap.Address, snap.OriginalBytes);
        }

        public IReadOnlyList<MemoryEditSnapshot> GetRecent(int max = 50)
        {
            lock (_lock)
            {
                return _history.TakeLast(max).Reverse().ToList();
            }
        }

        public void Clear()
        {
            lock (_lock) _history.Clear();
        }

        private void RecordSnapshot(MemoryEditSnapshot snap)
        {
            lock (_lock)
            {
                _history.Add(snap);
                if (_history.Count > MaxEntries)
                    _history.RemoveAt(0);
            }
        }
    }
}