#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;
using Iced.Intel;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class CodeCaveManager : IDisposable
    {
        private sealed class ActiveCave
        {
            public string Key { get; init; } = string.Empty;
            public string RangeKey { get; init; } = string.Empty;
            public ulong HookRip { get; init; }
            public ulong CaveBase { get; init; }
            public nuint CaveSize { get; init; } = 0x2000;
            public ulong PtrSlotAddress => CaveBase + 0x1000UL;
            public byte[] OriginalBytes { get; init; } = Array.Empty<byte>();
            public long RegisterOffset { get; init; }
        }

        private const uint PROCESS_CAVE_ACCESS = 0x0008 | 0x0010 | 0x0020 | 0x0400;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint MEM_FREE = 0x10000;
        private const uint PAGE_READWRITE = 0x04;
        private const uint PAGE_EXECUTE_READ = 0x20;
        private const uint PAGE_EXECUTE_READWRITE = 0x40;
        private const uint TH32CS_SNAPTHREAD = 0x00000004;
        private const uint THREAD_SUSPEND_RESUME = 0x0002;
        private const uint THREAD_GET_CONTEXT = 0x0008;
        private const uint CONTEXT_CONTROL = 0x00100001;
        private const int CONTEXT64_SIZE = 1232;
        private const int OFF_CONTEXT_FLAGS = 0x30;
        private const int OFF_RIP = 0xF8;
        private const uint WOW64_CONTEXT_CONTROL = 0x00010001;
        private const int WOW64_CONTEXT_SIZE = 716;
        private const int OFF_W64_FLAGS = 0x00;
        private const int OFF_W64_EIP = 0xB8;

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORY_BASIC_INFORMATION64
        {
            public ulong BaseAddress;
            public ulong AllocationBase;
            public uint AllocationProtect;
            public uint __alignment1;
            public ulong RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
            public uint __alignment2;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct THREADENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ThreadID;
            public uint th32OwnerProcessID;
            public int tpBasePri;
            public int tpDeltaPri;
            public uint dwFlags;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(nint hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nuint VirtualQueryEx(nint hProcess, nuint lpAddress, out MEMORY_BASIC_INFORMATION64 lpBuffer, nuint dwLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nuint VirtualAllocEx(nint hProcess, nuint lpAddress, nuint dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFreeEx(nint hProcess, nuint lpAddress, nuint dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtectEx(nint hProcess, nuint lpAddress, nuint dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushInstructionCache(nint hProcess, nuint lpBaseAddress, nuint dwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Thread32First(nint hSnapshot, ref THREADENTRY32 lpte);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Thread32Next(nint hSnapshot, ref THREADENTRY32 lpte);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint OpenThread(uint dwDesiredAccess, bool bInheritHandle, uint dwThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint SuspendThread(nint hThread);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint ResumeThread(nint hThread);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetThreadContext(nint hThread, nint lpContext);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Wow64GetThreadContext(nint hThread, nint lpContext);

        private readonly MemoryProcess _process;
        private readonly AobScanner _aobScanner;
        private readonly object _sync = new();
        private readonly Dictionary<string, ActiveCave> _cavesByEntry = new();
        private readonly Dictionary<string, ActiveCave> _rootCavesByKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AppliedCodePatch> _patchesById = new();
        private readonly Dictionary<string, (ulong Start, ulong End)> _reservedRanges = new(StringComparer.Ordinal);
        private readonly Dictionary<ulong, nuint> _caveSizes = new();
        private readonly List<(ulong Base, nuint Size)> _quarantinedCaves = new();

        public CodeCaveManager(MemoryProcess process, AobScanner aobScanner)
        {
            _process = process;
            _aobScanner = aobScanner;
        }

        public bool HasActiveCave(string entryId)
        {
            lock (_sync) return _cavesByEntry.ContainsKey(entryId);
        }

        public List<AppliedCodePatch> GetActivePatches()
        {
            lock (_sync) return _patchesById.Values.ToList();
        }

        public bool InstallForEntry(WatchEntry entry, out string message)
        {
            message = string.Empty;
            CodeHookSignature? hook;
            lock (entry.SyncRoot) hook = entry.CodeHook;

            if (!_process.IsAttached || !_process.Is64Bit || hook is null || string.IsNullOrWhiteSpace(hook.Pattern))
            {
                message = "NO CODE HOOK SIGNATURE";
                return false;
            }

            if (!TryGetRegisterId(hook.RegisterName, out int regId))
            {
                message = $"UNSUPPORTED REGISTER {hook.RegisterName}";
                return false;
            }

            RemoveForEntry(entry.Id);

            if (!TryLocateHookRip(hook, out ulong hookRip))
            {
                message = "CODE AOB SIGNATURE NOT FOUND";
                return false;
            }

            ulong expectedVtAddr = ResolveVTableAddress(hook.VTableModule, hook.VTableRva);

            if (!InstallCaveInternal(entry.Id, $"entry:{entry.Id}", hookRip, regId, hook.RegisterOffset, expectedVtAddr, hook.VTableOffset, out ActiveCave? active, out message))
                return false;

            lock (_sync) _cavesByEntry[entry.Id] = active!;
            message = $"LIVE CAVE INSTALLED AT 0x{hookRip:X} -> 0x{active!.CaveBase:X}";
            return true;
        }

        public bool InstallRootAnchor(RootAnchorSignature anchor, out string message)
        {
            message = string.Empty;
            if (!_process.IsAttached || !_process.Is64Bit || string.IsNullOrWhiteSpace(anchor.Pattern))
            {
                message = "INVALID ROOT ANCHOR AOB";
                return false;
            }

            if (!TryGetRegisterId(anchor.RegisterName, out int regId))
            {
                message = $"UNSUPPORTED REGISTER {anchor.RegisterName}";
                return false;
            }

            string key = anchor.AnchorKey;
            RemoveRootAnchor(key);

            var tempHook = new CodeHookSignature
            {
                ModuleName = string.IsNullOrWhiteSpace(anchor.ModuleName) ? (_process.ProcessName + ".exe") : anchor.ModuleName,
                CodeRva = anchor.CodeRva,
                Pattern = anchor.Pattern,
                MatchOffset = anchor.MatchOffset
            };

            if (!TryLocateHookRip(tempHook, out ulong hookRip))
            {
                message = "ROOT ANCHOR AOB NOT FOUND IN MODULE";
                return false;
            }

            anchor.ModuleName = tempHook.ModuleName;
            anchor.CodeRva = tempHook.CodeRva;

            ulong expectedVtAddr = ResolveVTableAddress(anchor.VTableModule, anchor.VTableRva);

            if (!InstallCaveInternal(key, $"root:{key}", hookRip, regId, 0, expectedVtAddr, anchor.VTableOffset, out ActiveCave? active, out message))
                return false;

            lock (_sync) _rootCavesByKey[key] = active!;
            message = $"ROOT ANCHOR [{key}] INSTALLED AT 0x{hookRip:X}";
            return true;
        }

        public bool ApplyNopPatch(ulong address, int instructionLength, string label, out AppliedCodePatch? patch, out string message)
        {
            patch = null;
            message = string.Empty;

            if (!_process.IsAttached || address < 0x10000UL)
            {
                message = "ATTACH TO A GAME FIRST";
                return false;
            }

            int bitness = _process.Is64Bit ? 64 : 32;
            int len = instructionLength;

            if (len <= 0)
            {
                byte[]? probe = _process.ReadBytesExact(address, 16);
                if (probe is null || !X64InstructionEngine.TryDisassembleSingle(probe, 0, address, bitness, out _, out len, out _))
                {
                    message = $"COULD NOT DECODE INSTRUCTION AT 0x{address:X}";
                    return false;
                }
            }

            if (len <= 0 || len > 32)
            {
                message = "Invalid instruction length for NOP patch.";
                return false;
            }

            string patchId = Guid.NewGuid().ToString("N");
            string rangeKey = $"patch:{patchId}";
            if (!TryReservePatchRange(rangeKey, address, len, out message))
                return false;

            byte[]? orig = _process.ReadBytesExact(address, len);
            if (orig is null)
            {
                ReleasePatchRange(rangeKey);
                message = $"Could not read {len} bytes at 0x{address:X}.";
                return false;
            }

            byte[] nops = new byte[len];
            Array.Fill(nops, (byte)0x90);

            if (!PatchCodeSafe(address, nops, out string patchErr))
            {
                ReleasePatchRange(rangeKey);
                message = patchErr;
                return false;
            }

            patch = new AppliedCodePatch
            {
                Id = patchId,
                Label = string.IsNullOrWhiteSpace(label) ? $"NOP_0x{address:X}" : label.Trim(),
                Address = address,
                OriginalBytes = orig,
                PatchedBytes = nops,
                Description = $"NOP {len} byte(s) @ 0x{address:X}",
                IsActive = true
            };

            lock (_sync) _patchesById[patch.Id] = patch;
            message = $"NOP PATCH APPLIED AT 0x{address:X} ({len} BYTES) | RESTORABLE";
            return true;
        }

        public bool ApplyValueOverrideCave(
            ulong hookRip,
            string registerName,
            long regOffset,
            ScanValueType valueType,
            double overrideValue,
            string label,
            out AppliedCodePatch? patch,
            out string message)
        {
            patch = null;
            message = string.Empty;

            if (!_process.IsAttached || !_process.Is64Bit)
            {
                message = "OVERRIDE CAVE REQUIRES A 64-BIT ATTACHED PROCESS";
                return false;
            }

            if (!TryGetRegisterId(registerName, out int regId))
            {
                message = $"UNSUPPORTED REGISTER {registerName}";
                return false;
            }

            if (regOffset < int.MinValue || regOffset > int.MaxValue)
            {
                message = $"Register offset 0x{regOffset:X} exceeds 32-bit displacement range.";
                return false;
            }

            if (!ValueCodec.TryEncodeNumber(valueType, overrideValue, out byte[] rawVal) || rawVal.Length != 4)
            {
                message = "OVERRIDE CAVE CURRENTLY SUPPORTS 4-BYTE INT32 / FLOAT / SCALED VALUES";
                return false;
            }

            byte[]? probeCode = _process.ReadBytesExact(hookRip, 32);
            if (probeCode is null || !X64InstructionEngine.TryComputeStealInstructions(
                probeCode, 0, hookRip, 5, 64, out int stealLen, out Instruction[] stolenInstrs))
            {
                message = "HOOK SITE NOT SAFE FOR INLINE DETOUR";
                return false;
            }

            string patchId = Guid.NewGuid().ToString("N");
            string rangeKey = $"patch:{patchId}";
            if (!TryReservePatchRange(rangeKey, hookRip, stealLen, out message))
                return false;

            ulong caveBase = AllocateNearMemory(hookRip, 0x1000, readWriteExecute: false);
            if (caveBase == 0)
            {
                ReleasePatchRange(rangeKey);
                message = "Could not allocate cave within 2 GB of module.";
                return false;
            }

            try
            {
                if (!X64InstructionEngine.TryRelocateInstructions(stolenInstrs, caveBase, 64, out byte[] relocatedStolen, out string relocErr))
                {
                    FreeCaveMemory(caveBase);
                    ReleasePatchRange(rangeKey);
                    message = $"Relocation failed: {relocErr}";
                    return false;
                }

                byte[] payload = new byte[256];
                int p = 0;

                Buffer.BlockCopy(relocatedStolen, 0, payload, p, relocatedStolen.Length);
                p += relocatedStolen.Length;

                if (regId >= 8) payload[p++] = 0x41;
                payload[p++] = 0xC7;
                payload[p++] = (byte)(0x80 | (regId & 7));
                if ((regId & 7) == 4) payload[p++] = 0x24;
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(p, 4), (int)regOffset);
                p += 4;
                Buffer.BlockCopy(rawVal, 0, payload, p, 4);
                p += 4;

                payload[p++] = 0xE9;
                long returnAddr = (long)(hookRip + (ulong)stealLen);
                long nextIp = (long)(caveBase + (ulong)(p + 4));
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(p, 4), checked((int)(returnAddr - nextIp)));
                p += 4;

                if (!WriteAndProtectCodePage(caveBase, payload, 0x1000))
                {
                    FreeCaveMemory(caveBase);
                    ReleasePatchRange(rangeKey);
                    message = "Failed to write or protect override cave.";
                    return false;
                }

                byte[] origBytes = probeCode.AsSpan(0, stealLen).ToArray();
                byte[] jmpPatch = BuildNearJumpPatch(hookRip, caveBase, stealLen);

                if (!PatchCodeSafe(hookRip, jmpPatch, out string patchErr))
                {
                    FreeCaveMemory(caveBase);
                    ReleasePatchRange(rangeKey);
                    message = patchErr;
                    return false;
                }

                patch = new AppliedCodePatch
                {
                    Id = patchId,
                    Label = string.IsNullOrWhiteSpace(label) ? $"Override_0x{hookRip:X}" : label.Trim(),
                    Address = hookRip,
                    CaveBase = caveBase,
                    OriginalBytes = origBytes,
                    PatchedBytes = jmpPatch,
                    Description = $"Force [{registerName}+0x{regOffset:X}] = {ValueCodec.FormatNumber(valueType, overrideValue)}",
                    IsActive = true
                };

                lock (_sync) _patchesById[patch.Id] = patch;
                message = $"Override cave active at 0x{hookRip:X} -> [{registerName}+0x{regOffset:X}] = {ValueCodec.FormatNumber(valueType, overrideValue)}";
                return true;
            }
            catch (Exception ex)
            {
                FreeCaveMemory(caveBase);
                ReleasePatchRange(rangeKey);
                ExceptionHandler.LogError(ex);
                message = $"Override cave error: {ex.Message}";
                return false;
            }
        }

        public bool RemovePatch(string patchId)
        {
            AppliedCodePatch? patch;
            lock (_sync)
            {
                if (!_patchesById.TryGetValue(patchId, out patch)) return false;
            }

            if (_process.IsAttached && !PatchCodeSafe(patch.Address, patch.OriginalBytes, out _))
                return false;

            lock (_sync) _patchesById.Remove(patchId);
            ReleasePatchRange($"patch:{patchId}");

            if (patch.CaveBase >= 0x10000UL)
                FreeCaveMemory(patch.CaveBase, 0x1000);
            return true;
        }

        public int RemoveAllPatches()
        {
            List<AppliedCodePatch> list;
            lock (_sync) list = _patchesById.Values.ToList();

            int restored = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                AppliedCodePatch p = list[i];
                if (_process.IsAttached && !PatchCodeSafe(p.Address, p.OriginalBytes, out _))
                    continue;

                lock (_sync) _patchesById.Remove(p.Id);
                ReleasePatchRange($"patch:{p.Id}");
                if (p.CaveBase >= 0x10000UL)
                    FreeCaveMemory(p.CaveBase, 0x1000);
                restored++;
            }
            return restored;
        }

        public bool TryReadCapturedAddress(string entryId, out ulong liveAddress)
        {
            liveAddress = 0;
            ActiveCave? cave;
            lock (_sync)
            {
                if (!_cavesByEntry.TryGetValue(entryId, out cave)) return false;
            }

            if (!_process.HasHandle) return false;
            if (!_process.ReadPointer(cave.PtrSlotAddress, out ulong capturedBase) || !_process.IsValidUserAddress(capturedBase))
                return false;

            long shifted = unchecked((long)capturedBase + cave.RegisterOffset);
            if (shifted <= 0x10000L) return false;
            liveAddress = (ulong)shifted;
            return true;
        }

        public bool TryReadRootAnchor(string anchorKey, out ulong capturedBase)
        {
            capturedBase = 0;
            ActiveCave? cave;
            lock (_sync)
            {
                if (!_rootCavesByKey.TryGetValue(anchorKey, out cave)) return false;
            }

            if (!_process.HasHandle) return false;
            return _process.ReadPointer(cave.PtrSlotAddress, out capturedBase) && _process.IsValidUserAddress(capturedBase);
        }

        public List<LiveAnchor> GetLiveRootAnchors()
        {
            List<KeyValuePair<string, ActiveCave>> snapshot;
            lock (_sync) snapshot = _rootCavesByKey.ToList();

            var list = new List<LiveAnchor>(snapshot.Count);
            if (!_process.HasHandle) return list;

            for (int i = 0; i < snapshot.Count; i++)
            {
                if (_process.ReadPointer(snapshot[i].Value.PtrSlotAddress, out ulong basePtr) && _process.IsValidUserAddress(basePtr))
                {
                    list.Add(new LiveAnchor { Key = snapshot[i].Key, Address = basePtr, Priority = 100 });
                }
            }
            return list;
        }

        public void RemoveForEntry(string entryId)
        {
            ActiveCave? cave;
            lock (_sync)
            {
                if (!_cavesByEntry.TryGetValue(entryId, out cave)) return;
            }
            if (UninstallCave(cave))
                lock (_sync) _cavesByEntry.Remove(entryId);
        }

        public void RemoveRootAnchor(string anchorKey)
        {
            ActiveCave? cave;
            lock (_sync)
            {
                if (!_rootCavesByKey.TryGetValue(anchorKey, out cave)) return;
            }
            if (UninstallCave(cave))
                lock (_sync) _rootCavesByKey.Remove(anchorKey);
        }

        public void RemoveAllRootAnchors()
        {
            List<string> keys;
            lock (_sync) keys = _rootCavesByKey.Keys.ToList();
            for (int i = 0; i < keys.Count; i++) RemoveRootAnchor(keys[i]);
        }

        public void RemoveAll()
        {
            RemoveAllPatches();

            List<string> entryKeys;
            List<string> rootKeys;
            lock (_sync)
            {
                entryKeys = _cavesByEntry.Keys.ToList();
                rootKeys = _rootCavesByKey.Keys.ToList();
            }

            for (int i = 0; i < entryKeys.Count; i++) RemoveForEntry(entryKeys[i]);
            for (int i = 0; i < rootKeys.Count; i++) RemoveRootAnchor(rootKeys[i]);

            if (!_process.IsAttached)
            {
                lock (_sync)
                {
                    _reservedRanges.Clear();
                    _caveSizes.Clear();
                    _quarantinedCaves.Clear();
                }
            }
            else
            {
                DrainQuarantinedCaves();
            }
        }

        public ulong AllocateNearMemory(ulong targetRip, nuint size, bool readWriteExecute = true)
        {
            if (!_process.IsAttached || size == 0) return 0;
            DrainQuarantinedCaves();

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return 0;

            uint prot = readWriteExecute ? PAGE_EXECUTE_READWRITE : PAGE_READWRITE;
            try
            {
                ulong alloc = (!_process.Is64Bit || targetRip == 0)
                    ? (ulong)VirtualAllocEx(hProc, nuint.Zero, size, MEM_COMMIT | MEM_RESERVE, prot)
                    : AllocateNear(hProc, targetRip, size, prot);

                if (alloc >= 0x10000UL)
                    lock (_sync) _caveSizes[alloc] = size;

                return alloc;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public void FreeCaveMemory(ulong caveBase, nuint sizeHint = 0x1000)
        {
            if (caveBase < 0x10000UL) return;

            nuint size = sizeHint;
            lock (_sync)
            {
                if (_caveSizes.TryGetValue(caveBase, out nuint tracked))
                    size = tracked;
            }

            if (!_process.IsAttached)
            {
                lock (_sync) _caveSizes.Remove(caveBase);
                return;
            }

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return;

            try
            {
                if (TryFreeCaveIfIdle(hProc, (uint)_process.Pid, caveBase, size))
                {
                    lock (_sync) _caveSizes.Remove(caveBase);
                }
                else
                {
                    lock (_sync) _quarantinedCaves.Add((caveBase, size));
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private void DrainQuarantinedCaves()
        {
            if (!_process.IsAttached)
            {
                lock (_sync) _quarantinedCaves.Clear();
                return;
            }

            List<(ulong Base, nuint Size)> pending;
            lock (_sync)
            {
                if (_quarantinedCaves.Count == 0) return;
                pending = _quarantinedCaves.ToList();
            }

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return;

            try
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    var (addr, sz) = pending[i];
                    if (TryFreeCaveIfIdle(hProc, (uint)_process.Pid, addr, sz, maxAttempts: 1))
                    {
                        lock (_sync)
                        {
                            _quarantinedCaves.RemoveAll(q => q.Base == addr);
                            _caveSizes.Remove(addr);
                        }
                    }
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private bool TryFreeCaveIfIdle(nint hProc, uint pid, ulong caveBase, nuint size, int maxAttempts = 6)
        {
            bool is64 = _process.Is64Bit;
            ulong end = unchecked(caveBase + (ulong)size);

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                List<nint> suspended = SuspendTargetThreads(pid);
                try
                {
                    if (!AnyThreadIpInRange(suspended, caveBase, end, is64))
                        return VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                }
                finally
                {
                    ResumeThreads(suspended);
                }

                if (attempt + 1 < maxAttempts) Thread.Sleep(10);
            }
            return false;
        }

        private bool WriteAndProtectCodePage(ulong caveBase, byte[] codeBytes, nuint codePageSize)
        {
            if (!_process.WriteBytes(caveBase, codeBytes)) return false;

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return false;

            try
            {
                if (!VirtualProtectEx(hProc, (nuint)caveBase, codePageSize, PAGE_EXECUTE_READ, out _))
                    return false;
                FlushInstructionCache(hProc, (nuint)caveBase, (nuint)codeBytes.Length);
                return true;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public bool WriteAndFlushCave(ulong caveBase, byte[] data)
        {
            if (!_process.WriteBytes(caveBase, data)) return false;
            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return true;
            try
            {
                FlushInstructionCache(hProc, (nuint)caveBase, (nuint)data.Length);
                return true;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public bool PatchCodeSafe(ulong address, byte[] bytes, out string error)
        {
            error = string.Empty;
            if (!_process.IsAttached)
            {
                error = "NOT ATTACHED";
                return false;
            }

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero)
            {
                error = "OPENPROCESS FAILED FOR CODE PATCH";
                return false;
            }

            try
            {
                bool ok = PatchCodeSafe(hProc, (uint)_process.Pid, address, bytes);
                if (!ok) error = $"FAILED TO PATCH CODE AT 0x{address:X}";
                return ok;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public static byte[] BuildNearJumpPatch(ulong fromRip, ulong toTarget, int totalLen)
        {
            byte[] patchBytes = new byte[totalLen];
            patchBytes[0] = 0xE9;
            int rel = checked((int)((long)toTarget - (long)(fromRip + 5)));
            BinaryPrimitives.WriteInt32LittleEndian(patchBytes.AsSpan(1, 4), rel);
            for (int i = 5; i < totalLen; i++) patchBytes[i] = 0x90;
            return patchBytes;
        }

        public bool TryReservePatchRange(string ownerKey, ulong address, int length, out string conflictError)
        {
            conflictError = string.Empty;
            if (string.IsNullOrWhiteSpace(ownerKey) || address < 0x10000UL || length <= 0)
            {
                conflictError = "Invalid patch range.";
                return false;
            }

            ulong end = unchecked(address + (ulong)length);
            if (end < address)
            {
                conflictError = "Patch range overflows address space.";
                return false;
            }

            lock (_sync)
            {
                foreach (var kv in _reservedRanges)
                {
                    if (kv.Key.Equals(ownerKey, StringComparison.Ordinal)) continue;
                    if (kv.Value.Start < end && kv.Value.End > address)
                    {
                        conflictError = $"Patch range 0x{address:X}..0x{end:X} overlaps '{kv.Key}' (0x{kv.Value.Start:X}..0x{kv.Value.End:X}).";
                        return false;
                    }
                }
                _reservedRanges[ownerKey] = (address, end);
                return true;
            }
        }

        public void ReleasePatchRange(string ownerKey)
        {
            if (string.IsNullOrWhiteSpace(ownerKey)) return;
            lock (_sync) _reservedRanges.Remove(ownerKey);
        }

        private ulong ResolveVTableAddress(string vtModule, ulong vtRva)
        {
            if (vtRva == 0 || string.IsNullOrWhiteSpace(vtModule)) return 0;
            ModuleEntry? mod = _process.GetModule(vtModule);
            if (mod is null)
            {
                _process.RefreshModules();
                mod = _process.GetModule(vtModule);
            }
            return mod is not null ? mod.BaseAddress + vtRva : 0;
        }

        private bool InstallCaveInternal(
            string key,
            string rangeKey,
            ulong hookRip,
            int regId,
            long regOffset,
            ulong expectedVtAddr,
            long vtOffset,
            out ActiveCave? active,
            out string message)
        {
            active = null;
            message = string.Empty;

            if (expectedVtAddr != 0 && (vtOffset < int.MinValue || vtOffset > int.MaxValue))
            {
                message = "VTable offset exceeds 32-bit displacement range.";
                return false;
            }

            byte[]? probeCode = _process.ReadBytesExact(hookRip, 32);
            if (probeCode is null || !X64InstructionEngine.TryComputeStealInstructions(
                probeCode, 0, hookRip, 5, 64, out int stealLen, out Instruction[] stolenInstrs))
            {
                message = "Hook site is not safe for inline detour.";
                return false;
            }

            if (!TryReservePatchRange(rangeKey, hookRip, stealLen, out message))
                return false;

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero)
            {
                ReleasePatchRange(rangeKey);
                message = "OpenProcess failed for code cave.";
                return false;
            }

            const nuint totalCaveSize = 0x2000;
            ulong caveBase = 0;

            try
            {
                caveBase = AllocateNear(hProc, hookRip, totalCaveSize, PAGE_READWRITE);
                if (caveBase == 0)
                {
                    ReleasePatchRange(rangeKey);
                    message = "Could not allocate cave within 2 GB of module.";
                    return false;
                }

                byte[] originalBytes = probeCode.AsSpan(0, stealLen).ToArray();
                if (!TryBuildCavePayload(caveBase, hookRip, stealLen, stolenInstrs, regId, expectedVtAddr, vtOffset, out byte[] codePayload, out byte[] dataPayload, out string buildErr))
                {
                    VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                    ReleasePatchRange(rangeKey);
                    message = buildErr;
                    return false;
                }

                if (!_process.WriteBytes(caveBase, codePayload) ||
                    !_process.WriteBytes(caveBase + 0x1000UL, dataPayload) ||
                    !VirtualProtectEx(hProc, (nuint)caveBase, 0x1000, PAGE_EXECUTE_READ, out _))
                {
                    VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                    ReleasePatchRange(rangeKey);
                    message = "Failed writing or protecting cave memory.";
                    return false;
                }

                FlushInstructionCache(hProc, (nuint)caveBase, (nuint)codePayload.Length);

                byte[] patchBytes = BuildNearJumpPatch(hookRip, caveBase, stealLen);
                if (!PatchCodeSafe(hProc, (uint)_process.Pid, hookRip, patchBytes))
                {
                    VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                    ReleasePatchRange(rangeKey);
                    message = "Failed to patch game code safely (site may be active).";
                    return false;
                }

                lock (_sync) _caveSizes[caveBase] = totalCaveSize;
                active = new ActiveCave
                {
                    Key = key,
                    RangeKey = rangeKey,
                    HookRip = hookRip,
                    CaveBase = caveBase,
                    CaveSize = totalCaveSize,
                    OriginalBytes = originalBytes,
                    RegisterOffset = regOffset
                };
                return true;
            }
            catch (Exception ex)
            {
                if (caveBase >= 0x10000UL) VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                ReleasePatchRange(rangeKey);
                ExceptionHandler.LogError(ex);
                message = $"Cave error: {ex.Message}";
                return false;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private bool UninstallCave(ActiveCave cave)
        {
            if (!_process.IsAttached)
            {
                ReleasePatchRange(cave.RangeKey);
                lock (_sync) _caveSizes.Remove(cave.CaveBase);
                return true;
            }

            if (!PatchCodeSafe(cave.HookRip, cave.OriginalBytes, out _))
                return false;

            ReleasePatchRange(cave.RangeKey);
            FreeCaveMemory(cave.CaveBase, cave.CaveSize);
            return true;
        }

        private bool TryLocateHookRip(CodeHookSignature hook, out ulong hookRip)
        {
            hookRip = 0;
            ModuleEntry? mod = _process.GetModule(hook.ModuleName);
            if (mod is null)
            {
                _process.RefreshModules();
                mod = _process.GetModule(hook.ModuleName);
            }

            if (mod is not null && hook.CodeRva > 0 && AobScanner.TryParsePattern(hook.Pattern, out byte[] pat, out bool[] mask))
            {
                ulong fastRip = mod.BaseAddress + hook.CodeRva;
                ulong readStart = fastRip >= (ulong)hook.MatchOffset ? fastRip - (ulong)hook.MatchOffset : 0;
                byte[]? actual = readStart >= 0x10000UL ? _process.ReadBytesExact(readStart, pat.Length) : null;
                if (actual is not null && MatchesPattern(actual, pat, mask))
                {
                    hookRip = fastRip;
                    return true;
                }
            }

            var sig = new AobSignature
            {
                ModuleName = hook.ModuleName,
                Pattern = hook.Pattern,
                MatchOffset = hook.MatchOffset
            };

            if (_aobScanner.ResolveSignature(sig, out ulong scannedRip))
            {
                if (mod is not null && scannedRip >= mod.BaseAddress && scannedRip < mod.EndAddress)
                    hook.CodeRva = scannedRip - mod.BaseAddress;

                hookRip = scannedRip;
                return true;
            }

            return false;
        }

        private static bool TryBuildCavePayload(
            ulong caveBase,
            ulong hookRip,
            int originalStealLen,
            Instruction[] stolenInstrs,
            int regId,
            ulong expectedVtAddr,
            long vtOffset,
            out byte[] codePayload,
            out byte[] dataPayload,
            out string error)
        {
            error = string.Empty;
            codePayload = new byte[256];
            dataPayload = new byte[16];
            int p = 0;
            const int ptrSlotOff = 0x1000;
            const int vtSlotOff = 0x1008;

            BinaryPrimitives.WriteUInt64LittleEndian(dataPayload.AsSpan(0, 8), 0UL);
            BinaryPrimitives.WriteUInt64LittleEndian(dataPayload.AsSpan(8, 8), expectedVtAddr);

            if (expectedVtAddr != 0)
            {
                int sId = regId == 0 ? 2 : 0;

                codePayload[p++] = 0x9C;
                codePayload[p++] = (byte)(0x50 + sId);

                codePayload[p++] = (byte)(0x48 | ((regId >> 3) & 1));
                codePayload[p++] = 0x81;
                codePayload[p++] = (byte)(0xF8 | (regId & 7));
                BinaryPrimitives.WriteInt32LittleEndian(codePayload.AsSpan(p, 4), 0x10000);
                p += 4;

                codePayload[p++] = 0x72;
                int jbDispPos = p++;

                codePayload[p++] = (byte)(0x48 | ((regId >> 3) & 1));
                codePayload[p++] = 0x8B;
                codePayload[p++] = (byte)(0x80 | (sId << 3) | (regId & 7));
                if ((regId & 7) == 4) codePayload[p++] = 0x24;
                BinaryPrimitives.WriteInt32LittleEndian(codePayload.AsSpan(p, 4), (int)vtOffset);
                p += 4;

                codePayload[p++] = 0x48;
                codePayload[p++] = 0x3B;
                codePayload[p++] = (byte)((sId << 3) | 5);
                BinaryPrimitives.WriteInt32LittleEndian(codePayload.AsSpan(p, 4), vtSlotOff - (p + 4));
                p += 4;

                codePayload[p++] = 0x75;
                int jnzDispPos = p++;

                EmitStoreRegToSlot(codePayload, ref p, regId, ptrSlotOff);

                codePayload[jnzDispPos] = checked((byte)(p - (jnzDispPos + 1)));
                codePayload[jbDispPos] = checked((byte)(p - (jbDispPos + 1)));

                codePayload[p++] = (byte)(0x58 + sId);
                codePayload[p++] = 0x9D;
            }
            else
            {
                EmitStoreRegToSlot(codePayload, ref p, regId, ptrSlotOff);
            }

            if (!X64InstructionEngine.TryRelocateInstructions(stolenInstrs, caveBase + (ulong)p, 64, out byte[] relocated, out string relocErr))
            {
                error = $"Relocation failed: {relocErr}";
                return false;
            }

            if (p + relocated.Length + 5 > codePayload.Length)
            {
                error = "Relocated stolen bytes exceeded cave buffer.";
                return false;
            }

            Buffer.BlockCopy(relocated, 0, codePayload, p, relocated.Length);
            p += relocated.Length;

            codePayload[p++] = 0xE9;
            long returnAddr = (long)(hookRip + (ulong)originalStealLen);
            long nextIp = (long)(caveBase + (ulong)(p + 4));
            BinaryPrimitives.WriteInt32LittleEndian(codePayload.AsSpan(p, 4), checked((int)(returnAddr - nextIp)));

            return true;
        }

        private static void EmitStoreRegToSlot(byte[] buf, ref int p, int regId, int ptrSlotOff)
        {
            buf[p++] = (byte)(0x48 | (((regId >> 3) & 1) << 2));
            buf[p++] = 0x89;
            buf[p++] = (byte)(((regId & 7) << 3) | 5);
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(p, 4), ptrSlotOff - (p + 4));
            p += 4;
        }

        private bool PatchCodeSafe(nint hProc, uint pid, ulong address, byte[] bytes)
        {
            if (bytes.Length == 0) return false;
            ulong end = unchecked(address + (ulong)bytes.Length);
            if (end < address) return false;

            bool is64 = _process.Is64Bit;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                List<nint> suspended = SuspendTargetThreads(pid);
                try
                {
                    if (!AnyThreadIpInRange(suspended, address, end, is64))
                        return ProtectWriteFlush(_process, hProc, address, bytes);
                }
                finally
                {
                    ResumeThreads(suspended);
                }

                if (attempt + 1 < 10) Thread.Sleep(5);
            }
            return false;
        }

        private static bool ProtectWriteFlush(MemoryProcess process, nint hProc, ulong address, byte[] bytes)
        {
            var pages = new List<(ulong Base, ulong Size, uint OldProt)>(2);
            ulong cur = address;
            ulong end = address + (ulong)bytes.Length;
            nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();

            while (cur < end)
            {
                if (VirtualQueryEx(hProc, (nuint)cur, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize) == 0 || mbi.RegionSize == 0)
                    break;

                ulong segEnd = Math.Min(end, mbi.BaseAddress + mbi.RegionSize);
                ulong segLen = segEnd - cur;
                if (!VirtualProtectEx(hProc, (nuint)cur, (nuint)segLen, PAGE_EXECUTE_READWRITE, out uint oldProt))
                {
                    RestorePages(hProc, pages);
                    return false;
                }
                pages.Add((cur, segLen, oldProt));
                cur = segEnd;
            }

            if (pages.Count == 0 || cur < end)
            {
                RestorePages(hProc, pages);
                return false;
            }

            try
            {
                if (!process.WriteBytes(address, bytes)) return false;
                FlushInstructionCache(hProc, (nuint)address, (nuint)bytes.Length);
                return true;
            }
            finally
            {
                RestorePages(hProc, pages);
            }
        }

        private static void RestorePages(nint hProc, List<(ulong Base, ulong Size, uint OldProt)> pages)
        {
            for (int i = pages.Count - 1; i >= 0; i--)
                VirtualProtectEx(hProc, (nuint)pages[i].Base, (nuint)pages[i].Size, pages[i].OldProt, out _);
        }

        private static ulong AllocateNear(nint hProc, ulong targetRip, nuint size, uint protect = PAGE_EXECUTE_READWRITE)
        {
            const ulong maxDist = 0x70000000UL;
            ulong minAddr = targetRip > maxDist ? ((targetRip - maxDist) & ~0xFFFFUL) : 0x10000UL;
            ulong maxAddr = targetRip + maxDist;
            nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();

            ulong cursor = (targetRip + 0x10000UL) & ~0xFFFFUL;
            while (cursor < maxAddr)
            {
                if (VirtualQueryEx(hProc, (nuint)cursor, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize) == 0) break;
                if (mbi.State == MEM_FREE && mbi.RegionSize >= 0x10000UL)
                {
                    ulong aligned = (mbi.BaseAddress + 0xFFFFUL) & ~0xFFFFUL;
                    if (aligned + size <= mbi.BaseAddress + mbi.RegionSize)
                    {
                        nuint alloc = VirtualAllocEx(hProc, (nuint)aligned, size, MEM_COMMIT | MEM_RESERVE, protect);
                        if (alloc != 0 && Math.Abs((long)(ulong)alloc - (long)targetRip) < 0x7FFF0000L)
                            return (ulong)alloc;
                    }
                }
                ulong next = mbi.BaseAddress + mbi.RegionSize;
                if (next <= cursor) break;
                cursor = next;
            }

            cursor = minAddr;
            while (cursor < targetRip)
            {
                if (VirtualQueryEx(hProc, (nuint)cursor, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize) == 0) break;
                if (mbi.State == MEM_FREE && mbi.RegionSize >= 0x10000UL)
                {
                    ulong aligned = (mbi.BaseAddress + 0xFFFFUL) & ~0xFFFFUL;
                    if (aligned + size <= mbi.BaseAddress + mbi.RegionSize)
                    {
                        nuint alloc = VirtualAllocEx(hProc, (nuint)aligned, size, MEM_COMMIT | MEM_RESERVE, protect);
                        if (alloc != 0 && Math.Abs((long)(ulong)alloc - (long)targetRip) < 0x7FFF0000L)
                            return (ulong)alloc;
                    }
                }
                ulong next = mbi.BaseAddress + mbi.RegionSize;
                if (next <= cursor) break;
                cursor = next;
            }

            return 0;
        }

        private static List<nint> SuspendTargetThreads(uint pid)
        {
            var handles = new List<nint>(64);
            nint snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
            if (snap == nint.Zero || snap == new nint(-1)) return handles;

            try
            {
                THREADENTRY32 te = new() { dwSize = (uint)Marshal.SizeOf<THREADENTRY32>() };
                if (Thread32First(snap, ref te))
                {
                    do
                    {
                        if (te.th32OwnerProcessID != pid) continue;
                        nint hThread = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT, false, te.th32ThreadID);
                        if (hThread != nint.Zero)
                        {
                            if (SuspendThread(hThread) != uint.MaxValue)
                                handles.Add(hThread);
                            else
                                CloseHandle(hThread);
                        }
                    }
                    while (Thread32Next(snap, ref te));
                }
            }
            finally
            {
                CloseHandle(snap);
            }

            return handles;
        }

        private static bool AnyThreadIpInRange(List<nint> suspended, ulong start, ulong end, bool is64)
        {
            if (suspended.Count == 0) return false;
            int ctxSize = is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE;
            nint raw = Marshal.AllocHGlobal(ctxSize + 16);
            try
            {
                nint ctx = new((raw.ToInt64() + 15L) & ~15L);
                for (int i = 0; i < suspended.Count; i++)
                {
                    for (int z = 0; z + 8 <= ctxSize; z += 8) Marshal.WriteInt64(ctx, z, 0L);
                    for (int z = ctxSize & ~7; z < ctxSize; z++) Marshal.WriteByte(ctx, z, 0);

                    ulong ip;
                    if (is64)
                    {
                        Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_CONTROL));
                        if (!GetThreadContext(suspended[i], ctx)) return true;
                        ip = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RIP));
                    }
                    else
                    {
                        Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_CONTROL));
                        if (!Wow64GetThreadContext(suspended[i], ctx)) return true;
                        ip = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_EIP));
                    }

                    if (ip >= start && ip < end) return true;
                }
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(raw);
            }
        }

        private static void ResumeThreads(List<nint> handles)
        {
            for (int i = 0; i < handles.Count; i++)
            {
                ResumeThread(handles[i]);
                CloseHandle(handles[i]);
            }
        }

        private static bool TryGetRegisterId(string name, out int regId)
        {
            regId = name.ToUpperInvariant() switch
            {
                "RAX" => 0,
                "RCX" => 1,
                "RDX" => 2,
                "RBX" => 3,
                "RBP" => 5,
                "RSI" => 6,
                "RDI" => 7,
                "R8" => 8,
                "R9" => 9,
                "R10" => 10,
                "R11" => 11,
                "R12" => 12,
                "R13" => 13,
                "R14" => 14,
                "R15" => 15,
                _ => -1
            };
            return regId >= 0;
        }

        private static bool MatchesPattern(byte[] actual, byte[] pattern, bool[] mask)
        {
            if (actual.Length < pattern.Length) return false;
            for (int i = 0; i < pattern.Length; i++)
            {
                if (mask[i] && actual[i] != pattern[i]) return false;
            }
            return true;
        }

        public void Dispose() => RemoveAll();
    }
}