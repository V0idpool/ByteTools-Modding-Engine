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
            public ulong HookRip { get; init; }
            public ulong CaveBase { get; init; }
            public ulong PtrSlotAddress => CaveBase + 0xE0UL;
            public byte[] OriginalBytes { get; init; } = Array.Empty<byte>();
            public long RegisterOffset { get; init; }
        }

        private const uint PROCESS_CAVE_ACCESS = 0x0008 | 0x0010 | 0x0020 | 0x0400;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint MEM_FREE = 0x10000;
        private const uint PAGE_EXECUTE_READWRITE = 0x40;
        private const uint TH32CS_SNAPTHREAD = 0x00000004;
        private const uint THREAD_SUSPEND_RESUME = 0x0002;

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

        private readonly MemoryProcess _process;
        private readonly AobScanner _aobScanner;
        private readonly object _sync = new();
        private readonly Dictionary<string, ActiveCave> _cavesByEntry = new();
        private readonly Dictionary<string, ActiveCave> _rootCavesByKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AppliedCodePatch> _patchesById = new();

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

            if (IsHookSiteOccupied(hookRip))
            {
                message = "CODE ADDRESS ALREADY HOOKED";
                return false;
            }

            ulong expectedVtAddr = ResolveVTableAddress(hook.VTableModule, hook.VTableRva);

            if (!InstallCaveInternal(entry.Id, hookRip, regId, hook.RegisterOffset, expectedVtAddr, hook.VTableOffset, out ActiveCave? active, out message))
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

            if (IsHookSiteOccupied(hookRip))
            {
                message = "CODE SITE ALREADY HOOKED";
                return false;
            }

            ulong expectedVtAddr = ResolveVTableAddress(anchor.VTableModule, anchor.VTableRva);

            if (!InstallCaveInternal(key, hookRip, regId, 0, expectedVtAddr, anchor.VTableOffset, out ActiveCave? active, out message))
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

            byte[]? orig = _process.ReadBytesExact(address, len);
            if (orig is null)
            {
                message = $"COULD NOT READ {len} BYTES AT 0x{address:X}";
                return false;
            }

            byte[] nops = new byte[len];
            Array.Fill(nops, (byte)0x90);

            if (!PatchCodeSafe(address, nops, out string patchErr))
            {
                message = patchErr;
                return false;
            }

            patch = new AppliedCodePatch
            {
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

            if (IsHookSiteOccupied(hookRip))
            {
                message = "CODE ADDRESS ALREADY HOOKED";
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

            ulong caveBase = AllocateNearMemory(hookRip, 0x1000);
            if (caveBase == 0)
            {
                message = "COULD NOT ALLOCATE CAVE WITHIN 2GB OF MODULE";
                return false;
            }

            try
            {
                if (!X64InstructionEngine.TryRelocateInstructions(stolenInstrs, caveBase, 64, out byte[] relocatedStolen, out string relocErr))
                {
                    FreeCaveMemory(caveBase);
                    message = $"RELOCATION FAILED: {relocErr}";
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

                if (!WriteAndFlushCave(caveBase, payload))
                {
                    FreeCaveMemory(caveBase);
                    message = "FAILED TO WRITE OVERRIDE CAVE";
                    return false;
                }

                byte[] origBytes = probeCode.AsSpan(0, stealLen).ToArray();
                byte[] jmpPatch = BuildNearJumpPatch(hookRip, caveBase, stealLen);

                if (!PatchCodeSafe(hookRip, jmpPatch, out string patchErr))
                {
                    FreeCaveMemory(caveBase);
                    message = patchErr;
                    return false;
                }

                patch = new AppliedCodePatch
                {
                    Label = string.IsNullOrWhiteSpace(label) ? $"Override_0x{hookRip:X}" : label.Trim(),
                    Address = hookRip,
                    CaveBase = caveBase,
                    OriginalBytes = origBytes,
                    PatchedBytes = jmpPatch,
                    Description = $"Force [{registerName}+0x{regOffset:X}] = {ValueCodec.FormatNumber(valueType, overrideValue)}",
                    IsActive = true
                };

                lock (_sync) _patchesById[patch.Id] = patch;
                message = $"OVERRIDE CAVE ACTIVE AT 0x{hookRip:X} -> [{registerName}+0x{regOffset:X}] = {ValueCodec.FormatNumber(valueType, overrideValue)}";
                return true;
            }
            catch (Exception ex)
            {
                FreeCaveMemory(caveBase);
                ExceptionHandler.LogError(ex);
                message = $"OVERRIDE CAVE ERROR: {ex.Message}";
                return false;
            }
        }

        public bool RemovePatch(string patchId)
        {
            AppliedCodePatch? patch;
            lock (_sync)
            {
                if (!_patchesById.TryGetValue(patchId, out patch)) return false;
                _patchesById.Remove(patchId);
            }

            if (!_process.IsAttached) return true;

            bool restored = PatchCodeSafe(patch.Address, patch.OriginalBytes, out _);
            if (patch.CaveBase >= 0x10000UL)
            {
                Thread.Sleep(20);
                FreeCaveMemory(patch.CaveBase);
            }
            return restored;
        }

        public int RemoveAllPatches()
        {
            List<AppliedCodePatch> list;
            lock (_sync)
            {
                list = _patchesById.Values.ToList();
                _patchesById.Clear();
            }

            int restored = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                AppliedCodePatch p = list[i];
                if (_process.IsAttached && PatchCodeSafe(p.Address, p.OriginalBytes, out _))
                    restored++;

                if (p.CaveBase >= 0x10000UL)
                {
                    Thread.Sleep(15);
                    FreeCaveMemory(p.CaveBase);
                }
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
                _cavesByEntry.Remove(entryId);
            }
            UninstallCave(cave);
        }

        public void RemoveRootAnchor(string anchorKey)
        {
            ActiveCave? cave;
            lock (_sync)
            {
                if (!_rootCavesByKey.TryGetValue(anchorKey, out cave)) return;
                _rootCavesByKey.Remove(anchorKey);
            }
            UninstallCave(cave);
        }

        public void RemoveAllRootAnchors()
        {
            List<ActiveCave> list;
            lock (_sync)
            {
                list = _rootCavesByKey.Values.ToList();
                _rootCavesByKey.Clear();
            }
            for (int i = 0; i < list.Count; i++) UninstallCave(list[i]);
        }

        public void RemoveAll()
        {
            RemoveAllPatches();

            List<ActiveCave> list;
            lock (_sync)
            {
                list = _cavesByEntry.Values.Concat(_rootCavesByKey.Values).ToList();
                _cavesByEntry.Clear();
                _rootCavesByKey.Clear();
            }
            for (int i = 0; i < list.Count; i++) UninstallCave(list[i]);
        }

        public ulong AllocateNearMemory(ulong targetRip, nuint size)
        {
            if (!_process.IsAttached) return 0;
            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return 0;

            try
            {
                if (!_process.Is64Bit || targetRip == 0)
                {
                    nuint alloc = VirtualAllocEx(hProc, nuint.Zero, size, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
                    return (ulong)alloc;
                }
                return AllocateNear(hProc, targetRip, size);
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public void FreeCaveMemory(ulong caveBase)
        {
            if (!_process.IsAttached || caveBase < 0x10000UL) return;
            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return;

            try
            {
                VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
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

        private bool IsHookSiteOccupied(ulong hookRip)
        {
            lock (_sync)
            {
                return _cavesByEntry.Values.Any(c => Math.Abs((long)c.HookRip - (long)hookRip) < 16) ||
                       _rootCavesByKey.Values.Any(c => Math.Abs((long)c.HookRip - (long)hookRip) < 16) ||
                       _patchesById.Values.Any(p => Math.Abs((long)p.Address - (long)hookRip) < 16);
            }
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

            byte[]? probeCode = _process.ReadBytesExact(hookRip, 32);
            if (probeCode is null || !X64InstructionEngine.TryComputeStealInstructions(
                probeCode, 0, hookRip, 5, 64, out int stealLen, out Instruction[] stolenInstrs))
            {
                message = "HOOK SITE NOT SAFE FOR INLINE DETOUR";
                return false;
            }

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero)
            {
                message = "OPENPROCESS FAILED FOR CODE CAVE";
                return false;
            }

            try
            {
                ulong caveBase = AllocateNear(hProc, hookRip, 0x1000);
                if (caveBase == 0)
                {
                    message = "COULD NOT ALLOCATE CAVE WITHIN 2GB OF MODULE";
                    return false;
                }

                byte[] originalBytes = probeCode.AsSpan(0, stealLen).ToArray();
                if (!TryBuildCavePayload(caveBase, hookRip, stealLen, stolenInstrs, regId, expectedVtAddr, vtOffset, out byte[] cavePayload, out string buildErr))
                {
                    VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                    message = buildErr;
                    return false;
                }

                if (!_process.WriteBytes(caveBase, cavePayload))
                {
                    VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                    message = "FAILED TO WRITE CAVE MEMORY";
                    return false;
                }

                FlushInstructionCache(hProc, (nuint)caveBase, (nuint)cavePayload.Length);

                byte[] patchBytes = BuildNearJumpPatch(hookRip, caveBase, stealLen);
                if (!PatchCodeSafe(hProc, (uint)_process.Pid, hookRip, patchBytes))
                {
                    VirtualFreeEx(hProc, (nuint)caveBase, 0, MEM_RELEASE);
                    message = "FAILED TO PATCH GAME CODE";
                    return false;
                }

                active = new ActiveCave
                {
                    Key = key,
                    HookRip = hookRip,
                    CaveBase = caveBase,
                    OriginalBytes = originalBytes,
                    RegisterOffset = regOffset
                };
                return true;
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                message = $"CAVE ERROR: {ex.Message}";
                return false;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private void UninstallCave(ActiveCave cave)
        {
            if (!_process.IsAttached) return;

            nint hProc = OpenProcess(PROCESS_CAVE_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero) return;

            try
            {
                PatchCodeSafe(hProc, (uint)_process.Pid, cave.HookRip, cave.OriginalBytes);
                Thread.Sleep(20);
                VirtualFreeEx(hProc, (nuint)cave.CaveBase, 0, MEM_RELEASE);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
            }
            finally
            {
                CloseHandle(hProc);
            }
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
            out byte[] payload,
            out string error)
        {
            error = string.Empty;
            payload = new byte[256];
            int p = 0;
            const int ptrSlotOff = 0xE0;
            const int vtSlotOff = 0xE8;

            BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(ptrSlotOff, 8), 0UL);
            BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(vtSlotOff, 8), expectedVtAddr);

            if (expectedVtAddr != 0)
            {
                int sId = regId == 0 ? 2 : 0;

                payload[p++] = 0x9C;
                payload[p++] = (byte)(0x50 + sId);

                payload[p++] = (byte)(0x48 | ((regId >> 3) & 1));
                payload[p++] = 0x81;
                payload[p++] = (byte)(0xF8 | (regId & 7));
                BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(p, 4), 0x10000U);
                p += 4;

                payload[p++] = 0x72;
                int jbDispPos = p++;

                payload[p++] = (byte)(0x48 | ((regId >> 3) & 1));
                payload[p++] = 0x8B;
                payload[p++] = (byte)(0x80 | (sId << 3) | (regId & 7));
                if ((regId & 7) == 4) payload[p++] = 0x24;
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(p, 4), (int)vtOffset);
                p += 4;

                payload[p++] = 0x48;
                payload[p++] = 0x3B;
                payload[p++] = (byte)((sId << 3) | 5);
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(p, 4), vtSlotOff - (p + 4));
                p += 4;

                payload[p++] = 0x75;
                payload[p++] = 0x07;

                EmitStoreRegToSlot(payload, ref p, regId, ptrSlotOff);

                payload[jbDispPos] = (byte)(p - (jbDispPos + 1));

                payload[p++] = (byte)(0x58 + sId);
                payload[p++] = 0x9D;
            }
            else
            {
                EmitStoreRegToSlot(payload, ref p, regId, ptrSlotOff);
            }

            if (!X64InstructionEngine.TryRelocateInstructions(stolenInstrs, caveBase + (ulong)p, 64, out byte[] relocated, out string relocErr))
            {
                error = $"RELOCATION FAILED: {relocErr}";
                return false;
            }

            if (p + relocated.Length + 5 > ptrSlotOff)
            {
                error = "RELOCATED STOLEN BYTES EXCEEDED CAVE SLOT";
                return false;
            }

            Buffer.BlockCopy(relocated, 0, payload, p, relocated.Length);
            p += relocated.Length;

            payload[p++] = 0xE9;
            long returnAddr = (long)(hookRip + (ulong)originalStealLen);
            long nextIp = (long)(caveBase + (ulong)(p + 4));
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(p, 4), checked((int)(returnAddr - nextIp)));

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
            List<nint> suspended = SuspendTargetThreads(pid);
            try
            {
                if (!VirtualProtectEx(hProc, (nuint)address, (nuint)bytes.Length, PAGE_EXECUTE_READWRITE, out uint oldProt))
                    return false;

                try
                {
                    if (!_process.WriteBytes(address, bytes)) return false;
                    FlushInstructionCache(hProc, (nuint)address, (nuint)bytes.Length);
                    return true;
                }
                finally
                {
                    VirtualProtectEx(hProc, (nuint)address, (nuint)bytes.Length, oldProt, out _);
                }
            }
            finally
            {
                ResumeThreads(suspended);
            }
        }

        private static ulong AllocateNear(nint hProc, ulong targetRip, nuint size)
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
                        nuint alloc = VirtualAllocEx(hProc, (nuint)aligned, size, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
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
                        nuint alloc = VirtualAllocEx(hProc, (nuint)aligned, size, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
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
                        nint hThread = OpenThread(THREAD_SUSPEND_RESUME, false, te.th32ThreadID);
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