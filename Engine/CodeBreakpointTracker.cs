#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;
using Iced.Intel;
using Decoder = Iced.Intel.Decoder;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class CodeBreakpointTracker
    {
        private const uint TH32CS_SNAPTHREAD = 0x00000004;
        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint MEM_COMMIT = 0x1000;
        private const uint PAGE_NOACCESS = 0x01;
        private const uint THREAD_SUSPEND_RESUME = 0x0002;
        private const uint THREAD_GET_CONTEXT = 0x0008;
        private const uint THREAD_SET_CONTEXT = 0x0010;
        private const uint THREAD_ACCESS = THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT;
        private const uint EXCEPTION_DEBUG_EVENT = 1;
        private const uint CREATE_THREAD_DEBUG_EVENT = 2;
        private const uint CREATE_PROCESS_DEBUG_EVENT = 3;
        private const uint EXIT_PROCESS_DEBUG_EVENT = 5;
        private const uint LOAD_DLL_DEBUG_EVENT = 6;
        private const uint STATUS_GUARD_PAGE_VIOLATION = 0x80000001;
        private const uint EXCEPTION_BREAKPOINT = 0x80000003;
        private const uint EXCEPTION_SINGLE_STEP = 0x80000004;
        private const uint STATUS_WX86_SINGLE_STEP = 0x4000001E;
        private const uint STATUS_WX86_BREAKPOINT = 0x4000001F;
        private const uint DBG_CONTINUE = 0x00010002;
        private const uint DBG_EXCEPTION_NOT_HANDLED = 0x80010001;
        private const uint PAGE_GUARD = 0x100;
        private const uint CONTEXT_DEBUG_ONLY = 0x00100010;
        private const uint CONTEXT_CONTROL_DEBUG = 0x00100011;
        private const uint CONTEXT_AMD64_DEBUG = 0x00100013;
        private const int CONTEXT64_SIZE = 1232;
        private const int OFF_CONTEXT_FLAGS = 0x30;
        private const int OFF_EFLAGS = 0x44;
        private const int OFF_DR0 = 0x48;
        private const int OFF_DR6 = 0x68;
        private const int OFF_DR7 = 0x70;
        private const int OFF_RSP = 0x98;
        private const int OFF_RIP = 0xF8;
        private const uint WOW64_CONTEXT_DEBUG_ONLY = 0x00010010;
        private const uint WOW64_CONTEXT_CONTROL_DEBUG = 0x00010011;
        private const uint WOW64_CONTEXT_ALL_DEBUG = 0x00010013;
        private const int WOW64_CONTEXT_SIZE = 716;
        private const int OFF_W64_FLAGS = 0x00;
        private const int OFF_W64_DR0 = 0x04;
        private const int OFF_W64_DR6 = 0x14;
        private const int OFF_W64_DR7 = 0x18;
        private const int OFF_W64_EIP = 0xB8;
        private const int OFF_W64_EFLAGS = 0xC0;
        private const int OFF_W64_ESP = 0xC4;

        private const uint EFLAGS_TF = 0x00000100;
        private const uint EFLAGS_RF = 0x00010000;

        private static readonly HashSet<string> IgnoredCodeModules = new(StringComparer.OrdinalIgnoreCase)
        {
            "ntdll.dll", "kernel32.dll", "kernelbase.dll", "ucrtbase.dll",
            "msvcrt.dll", "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll",
            "user32.dll", "win32u.dll", "combase.dll", "rpcrt4.dll"
        };

        private static readonly (string Name, int Offset)[] GpRegisters64 =
        {
            ("RAX", 0x78), ("RCX", 0x80), ("RDX", 0x88), ("RBX", 0x90),
            ("RBP", 0xA0), ("RSI", 0xA8), ("RDI", 0xB0), ("R8",  0xB8),
            ("R9",  0xC0), ("R10", 0xC8), ("R11", 0xD0), ("R12", 0xD8),
            ("R13", 0xE0), ("R14", 0xE8), ("R15", 0xF0)
        };

        private static readonly (string Name, int Offset)[] GpRegisters32 =
        {
            ("EAX", 0xB0), ("ECX", 0xAC), ("EDX", 0xA8), ("EBX", 0xA4),
            ("EBP", 0xB4), ("ESI", 0xA0), ("EDI", 0x9C)
        };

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
        private static extern nuint VirtualQueryEx(nint hProcess, nuint lpAddress, out MEMORY_BASIC_INFORMATION64 lpBuffer, nuint dwLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtectEx(nint hProcess, nuint lpAddress, nuint dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DebugActiveProcess(uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DebugActiveProcessStop(uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DebugSetProcessKillOnExit(bool killOnExit);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WaitForDebugEvent([Out] byte[] lpDebugEvent, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ContinueDebugEvent(uint dwProcessId, uint dwThreadId, uint dwContinueStatus);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint OpenThread(uint dwDesiredAccess, bool bInheritHandle, uint dwThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint SuspendThread(nint hThread);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint ResumeThread(nint hThread);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetThreadContext(nint hThread, nint lpContext);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetThreadContext(nint hThread, nint lpContext);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Wow64GetThreadContext(nint hThread, nint lpContext);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Wow64SetThreadContext(nint hThread, nint lpContext);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(nint hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Thread32First(nint hSnapshot, ref THREADENTRY32 lpte);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool Thread32Next(nint hSnapshot, ref THREADENTRY32 lpte);

        private readonly MemoryProcess _process;
        private readonly AobScanner _aobScanner;
        private readonly VehDebugClient _vehClient;

        public CodeBreakpointTracker(MemoryProcess process, AobScanner aobScanner)
        {
            _process = process;
            _aobScanner = aobScanner;
            _vehClient = new VehDebugClient(process);
        }

        public Task<(List<CodeInspectorHit> Hits, string Message)> InspectAccessesAsync(
            ulong targetAddress,
            ScanValueType valueType,
            CodeWatchMode watchMode,
            int durationSeconds,
            bool useVehOptIn,
            Action<IReadOnlyList<CodeInspectorHit>>? onHitsUpdated,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (useVehOptIn)
            {
                return _vehClient.InspectAccessesViaVehAsync(
                    targetAddress, valueType, watchMode, durationSeconds, onHitsUpdated, progress, ct);
            }

            var tcs = new TaskCompletionSource<(List<CodeInspectorHit>, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = new Thread(() =>
            {
                try
                {
                    var result = RunInspectAccessesWin32(
                        targetAddress, valueType, watchMode, durationSeconds, onHitsUpdated, progress, ct);
                    tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    tcs.TrySetResult((new List<CodeInspectorHit>(), $"CODE INSPECTOR ERROR: {ex.Message}"));
                }
            })
            {
                IsBackground = true
            };

            worker.Start();
            return tcs.Task;
        }

        public Task<(CodeHookSignature? Hook, string Message)> CaptureWriterAsync(
            ulong targetAddress,
            ScanValueType valueType,
            int timeoutSeconds,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<(CodeHookSignature?, string)>(TaskCreationOptions.RunContinuationsAsynchronously);

            var worker = new Thread(() =>
            {
                try
                {
                    var result = RunCaptureOnDedicatedThread(targetAddress, valueType, timeoutSeconds, progress, ct);
                    tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    tcs.TrySetResult((null, $"CODE HOOK ERROR: {ex.Message}"));
                }
            })
            {
                IsBackground = true
            };

            worker.Start();
            return tcs.Task;
        }

        public Task<(ulong Address, string Message)> ReacquireAddressAsync(
            WatchEntry entry,
            double? valueHint,
            int timeoutSeconds,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<(ulong, string)>(TaskCreationOptions.RunContinuationsAsynchronously);

            var worker = new Thread(() =>
            {
                try
                {
                    var result = RunReacquireOnDedicatedThread(entry, valueHint, timeoutSeconds, progress, ct);
                    tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    tcs.TrySetResult((0UL, $"RE-ACQUIRE ERROR: {ex.Message}"));
                }
            })
            {
                IsBackground = true
            };

            worker.Start();
            return tcs.Task;
        }

        private (List<CodeInspectorHit> Hits, string Message) RunInspectAccessesWin32(
            ulong targetAddress,
            ScanValueType valueType,
            CodeWatchMode watchMode,
            int durationSeconds,
            Action<IReadOnlyList<CodeInspectorHit>>? onHitsUpdated,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var hitsByIp = new Dictionary<ulong, CodeInspectorHit>();
            if (!_process.IsAttached || targetAddress < 0x10000UL)
                return (new List<CodeInspectorHit>(), "ATTACH TO A GAME WITH A VALID ADDRESS FIRST");

            bool is64 = _process.Is64Bit;
            int bitness = is64 ? 64 : 32;
            uint pid = (uint)_process.Pid;

            if (!DebugActiveProcess(pid))
            {
                int err = Marshal.GetLastWin32Error();
                return (new List<CodeInspectorHit>(),
                    $"DEBUG ATTACH FAILED (WIN32 {err}) | RUN AS ADMIN OR ENABLE OPT-IN DEBUGGER IN SETTINGS");
            }

            DebugSetProcessKillOnExit(false);

            int watchSize = ValueCodec.GetByteSize(valueType);
            if (!is64 && watchSize > 4) watchSize = 4;
            if ((targetAddress & (ulong)(watchSize - 1)) != 0) watchSize = 1;

            byte[] evtBuf = new byte[256];
            long startTick = Environment.TickCount64;
            long deadline = startTick + (Math.Clamp(durationSeconds, 3, 120) * 1000L);
            long lastUiPush = 0;
            bool initialBreakSeen = false;
            int armedThreads = 0;
            int totalEvents = 0;

            try
            {
                string modeTag = watchMode == CodeWatchMode.WritesOnly ? "WRITES" : "ACCESSES";
                progress?.Report((5, $"ATTACHING {bitness}-BIT WATCHPOINT ({modeTag}) AT 0x{targetAddress:X}..."));

                while (!ct.IsCancellationRequested && Environment.TickCount64 < deadline)
                {
                    if (!WaitForDebugEvent(evtBuf, 60))
                    {
                        long now = Environment.TickCount64;
                        int elapsed = (int)((now - startTick) / 1000L);
                        int rem = Math.Max(0, (int)((deadline - now) / 1000L));
                        int pct = (int)Math.Clamp(((now - startTick) * 100L) / Math.Max(1, deadline - startTick), 5, 99);
                        progress?.Report((pct, $"WATCHING {modeTag} ({bitness}-BIT, {armedThreads} THR)  |  {hitsByIp.Count} INSTRUCTION(S), {totalEvents} HIT(S)  |  {rem}S LEFT"));
                        continue;
                    }

                    uint evtCode = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(0, 4));
                    uint evtPid = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(4, 4));
                    uint evtTid = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(8, 4));
                    uint continueStatus = DBG_CONTINUE;

                    if (evtCode == CREATE_PROCESS_DEBUG_EVENT || evtCode == LOAD_DLL_DEBUG_EVENT)
                    {
                        nint hFile = (nint)BinaryPrimitives.ReadInt64LittleEndian(evtBuf.AsSpan(16, 8));
                        if (hFile != nint.Zero) CloseHandle(hFile);
                    }
                    else if (evtCode == CREATE_THREAD_DEBUG_EVENT)
                    {
                        if (initialBreakSeen)
                        {
                            if (SetThreadHwBp(evtTid, targetAddress, isExecute: false, watchMode, watchSize, is64, suspendFirst: false))
                                armedThreads++;
                        }
                    }
                    else if (evtCode == EXIT_PROCESS_DEBUG_EVENT)
                    {
                        ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                        return (SortInspectorHits(hitsByIp), "TARGET GAME EXITED");
                    }
                    else if (evtCode == EXCEPTION_DEBUG_EVENT)
                    {
                        uint exCode = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(16, 4));

                        if ((exCode == EXCEPTION_BREAKPOINT || exCode == STATUS_WX86_BREAKPOINT) && !initialBreakSeen)
                        {
                            initialBreakSeen = true;
                            armedThreads = ArmHwBpAllThreads(pid, targetAddress, isExecute: false, watchMode, watchSize, is64, evtTid);
                            progress?.Report((15, $"ARMED {armedThreads} THREADS ({bitness}-BIT) | TRIGGER STAT IN-GAME"));
                            continueStatus = DBG_CONTINUE;
                        }
                        else if (exCode == EXCEPTION_SINGLE_STEP || exCode == STATUS_WX86_SINGLE_STEP)
                        {
                            if (TryCaptureInspectorSnapshot(evtTid, targetAddress, is64, watchMode, out ulong trapIp, out ulong rsp, out Dictionary<string, ulong> regs, out bool wasOurBp))
                            {
                                totalEvents++;
                                RecordInspectorHit(_process, hitsByIp, trapIp, rsp, targetAddress, is64, watchMode == CodeWatchMode.WritesOnly, regs, isPostTrap: true);

                                long now = Environment.TickCount64;
                                if (onHitsUpdated is not null && now - lastUiPush >= 150)
                                {
                                    lastUiPush = now;
                                    onHitsUpdated(SortInspectorHits(hitsByIp));
                                }
                            }

                            if (wasOurBp)
                            {
                                SetResumeFlag(evtTid, is64);
                                continueStatus = DBG_CONTINUE;
                            }
                            else
                            {
                                continueStatus = DBG_EXCEPTION_NOT_HANDLED;
                            }
                        }
                        else
                        {
                            continueStatus = DBG_EXCEPTION_NOT_HANDLED;
                        }
                    }

                    ContinueDebugEvent(evtPid, evtTid, continueStatus);
                }
            }
            finally
            {
                CleanupAndDetachDebugger(pid, is64);
            }

            List<CodeInspectorHit> finalList = SortInspectorHits(hitsByIp);
            onHitsUpdated?.Invoke(finalList);

            string summary = ct.IsCancellationRequested
                ? $"CODE INSPECTOR STOPPED  |  {finalList.Count} INSTRUCTION(S) CAPTURED ({totalEvents} HITS)"
                : $"CODE INSPECTOR DONE  |  {finalList.Count} INSTRUCTION(S) CAPTURED ({totalEvents} HITS)";
            progress?.Report((100, summary));
            return (finalList, summary);
        }

        internal static void RecordInspectorHit(
            MemoryProcess process,
            Dictionary<ulong, CodeInspectorHit> hitsByIp,
            ulong trapIp,
            ulong rsp,
            ulong targetAddress,
            bool is64,
            bool isWrite,
            Dictionary<string, ulong> regs,
            bool isPostTrap)
        {
            int bitness = is64 ? 64 : 32;
            ulong instrIp = isPostTrap ? ResolveTriggeringInstructionIp(process, trapIp, bitness) : trapIp;

            (string bestReg, long bestOff, ulong bestBase) = FindBestBaseRegister(targetAddress, rsp, regs);

            if (hitsByIp.TryGetValue(instrIp, out CodeInspectorHit? existing))
            {
                existing.HitCount++;
                existing.LastRegisters = regs;
                if (!string.IsNullOrEmpty(bestReg))
                {
                    existing.BaseRegister = bestReg;
                    existing.RegisterOffset = bestOff;
                    existing.LastBaseAddress = bestBase;
                }
                return;
            }

            ModuleEntry? mod = process.FindModuleContaining(instrIp);
            if (mod is null)
            {
                process.RefreshModules();
                mod = process.FindModuleContaining(instrIp);
            }

            string asmText = $"0x{instrIp:X}";
            string rawHex = string.Empty;
            int instrLen = 0;
            var context = new List<string>();

            ulong readStart = instrIp >= 48UL ? instrIp - 48UL : instrIp;
            int focusOff = (int)(instrIp - readStart);
            byte[]? window = process.ReadBytesExact(readStart, 112);
            if (window is not null)
            {
                if (X64InstructionEngine.TryDisassembleSingle(window, focusOff, instrIp, bitness, out string dis, out int len, out string hex))
                {
                    asmText = dis;
                    instrLen = len;
                    rawHex = hex;
                }
                context = X64InstructionEngine.DisassembleContextWindow(window, readStart, instrIp, bitness, maxBefore: 8, maxAfter: 6);
            }

            hitsByIp[instrIp] = new CodeInspectorHit
            {
                Address = instrIp,
                ModuleName = mod?.Name ?? "Dynamic",
                ModuleRva = mod is not null ? instrIp - mod.BaseAddress : 0,
                InstructionText = asmText,
                RawBytesHex = rawHex,
                InstructionLength = instrLen,
                HitCount = 1,
                IsWrite = isWrite,
                BaseRegister = bestReg,
                RegisterOffset = bestOff,
                LastBaseAddress = bestBase,
                LastRegisters = regs,
                ContextDisassembly = context
            };
        }

        internal static ulong ResolveTriggeringInstructionIp(MemoryProcess process, ulong trapIp, int bitness)
        {
            if (trapIp < 0x10010UL) return trapIp;

            const int lookback = 36;
            ulong readStart = trapIp - lookback;
            byte[]? buf = process.ReadBytesExact(readStart, lookback + 4);
            if (buf is null) return trapIp;

            for (int start = 0; start < lookback; start++)
            {
                var reader = new ByteArrayCodeReader(buf, start, lookback - start);
                var decoder = Decoder.Create(bitness, reader, readStart + (ulong)start);
                ulong prevIp = 0;
                bool clean = true;

                while (decoder.IP < trapIp && reader.CanReadByte)
                {
                    decoder.Decode(out Instruction ins);
                    if (ins.IsInvalid || ins.Length <= 0)
                    {
                        clean = false;
                        break;
                    }
                    prevIp = ins.IP;
                }

                if (clean && decoder.IP == trapIp && prevIp >= readStart)
                    return prevIp;
            }

            return trapIp;
        }

        internal static List<CodeInspectorHit> SortInspectorHits(Dictionary<ulong, CodeInspectorHit> map)
        {
            return map.Values
                .OrderByDescending(h => !IgnoredCodeModules.Contains(h.ModuleName))
                .ThenByDescending(h => h.HitCount)
                .ThenBy(h => h.Address)
                .ToList();
        }

        private static (string Reg, long Offset, ulong BaseVal) FindBestBaseRegister(
            ulong targetAddress,
            ulong rsp,
            Dictionary<string, ulong> regs)
        {
            string bestReg = string.Empty;
            long bestOff = 0;
            ulong bestBase = 0;
            int bestScore = int.MinValue;

            foreach (var kv in regs)
            {
                ulong rv = kv.Value;
                if (rv < 0x10000UL || IsNearStack(rv, rsp)) continue;

                long delta = unchecked((long)(targetAddress - rv));
                if (delta < -0x1000 || delta > 0x40000) continue;

                int score = (delta >= 0 ? 50000 : 0) - (int)Math.Min(int.MaxValue / 4, Math.Abs(delta));
                if (kv.Key.Equals("RBP", StringComparison.OrdinalIgnoreCase) || kv.Key.Equals("EBP", StringComparison.OrdinalIgnoreCase))
                    score -= 2000;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestReg = kv.Key;
                    bestOff = delta;
                    bestBase = rv;
                }
            }

            return (bestReg, bestOff, bestBase);
        }

        private bool TryCaptureInspectorSnapshot(
            uint threadId,
            ulong targetAddress,
            bool is64,
            CodeWatchMode watchMode,
            out ulong ip,
            out ulong sp,
            out Dictionary<string, ulong> regs,
            out bool wasOurBp)
        {
            ip = 0;
            sp = 0;
            regs = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            wasOurBp = false;

            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return false;

            int allocSize = is64 ? (CONTEXT64_SIZE + 16) : (WOW64_CONTEXT_SIZE + 16);
            nint rawBuf = Marshal.AllocHGlobal(allocSize);
            try
            {
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE);

                if (is64)
                {
                    Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_AMD64_DEBUG));
                    if (!GetThreadContext(hThread, ctx)) return false;

                    ulong dr6 = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_DR6));
                    if ((dr6 & 1UL) == 0) return false;

                    wasOurBp = true;
                    ip = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RIP));
                    sp = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RSP));

                    for (int i = 0; i < GpRegisters64.Length; i++)
                        regs[GpRegisters64[i].Name] = unchecked((ulong)Marshal.ReadInt64(ctx, GpRegisters64[i].Offset));
                    regs["RSP"] = sp;
                    return true;
                }
                else
                {
                    Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_ALL_DEBUG));
                    if (!Wow64GetThreadContext(hThread, ctx)) return false;

                    uint dr6 = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_DR6));
                    if ((dr6 & 1U) == 0) return false;

                    wasOurBp = true;
                    ip = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_EIP));
                    sp = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_ESP));

                    for (int i = 0; i < GpRegisters32.Length; i++)
                        regs[GpRegisters32[i].Name] = unchecked((uint)Marshal.ReadInt32(ctx, GpRegisters32[i].Offset));
                    regs["ESP"] = sp;
                    return true;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private (CodeHookSignature? Hook, string Message) RunCaptureOnDedicatedThread(
            ulong targetAddress,
            ScanValueType valueType,
            int timeoutSeconds,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            if (!_process.IsAttached || !_process.Is64Bit || targetAddress < 0x10000UL)
                return (null, "ATTACH TO A 64-BIT GAME WITH A LIVE STAT FIRST");

            uint pid = (uint)_process.Pid;
            nint hVmOp = OpenProcess(PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION, false, _process.Pid);

            if (!DebugActiveProcess(pid))
            {
                if (hVmOp != nint.Zero) CloseHandle(hVmOp);
                int err = Marshal.GetLastWin32Error();
                return (null, $"DEBUG ATTACH FAILED (WIN32 {err}) - RUN ByteTools AS ADMIN");
            }

            DebugSetProcessKillOnExit(false);

            int watchSize = ValueCodec.GetByteSize(valueType);
            if ((targetAddress & (ulong)(watchSize - 1)) != 0) watchSize = 1;

            bool hasInitialVal = _process.ReadValue(targetAddress, valueType, out double initialVal, out _);
            bool sawValueChangeInRam = false;

            ulong guardPageBase = targetAddress & ~0xFFFUL;
            uint guardOrigProtect = 0;
            bool guardArmed = false;
            bool everArmedGuard = false;
            var rearmGuardTids = new HashSet<uint>();
            int guardPageNoise = 0;

            byte[] evtBuf = new byte[256];
            CodeHookSignature? captured = null;
            string lastSkipReason = string.Empty;
            string resultMsg = "TIMED OUT WAITING FOR GAME CODE WRITE";
            long deadline = Environment.TickCount64 + (timeoutSeconds * 1000L);
            bool initialBreakSeen = false;
            int armedThreads = 0;
            int dr0Hits = 0;
            int skippedHits = 0;

            try
            {
                progress?.Report((10, "ATTACHING HARDWARE WATCHPOINT..."));

                while (!ct.IsCancellationRequested && Environment.TickCount64 < deadline)
                {
                    if (!WaitForDebugEvent(evtBuf, 100))
                    {
                        if (hasInitialVal && !sawValueChangeInRam &&
                            _process.ReadValue(targetAddress, valueType, out double nowVal, out _) &&
                            Math.Abs(nowVal - initialVal) > 0.0001)
                        {
                            sawValueChangeInRam = true;
                            initialVal = nowVal;

                            if (dr0Hits == 0 && !guardArmed && hVmOp != nint.Zero)
                            {
                                if (ArmPageGuard(hVmOp, guardPageBase, out guardOrigProtect))
                                {
                                    guardArmed = true;
                                    everArmedGuard = true;
                                    _process.RegisterGuardPage(guardPageBase);
                                    deadline = Math.Max(deadline, Environment.TickCount64 + 15000L);
                                    progress?.Report((45, "RAM CHANGED WITHOUT DR0 HIT - SWITCHED TO PAGE_GUARD, CHANGE STAT ONCE MORE"));
                                    continue;
                                }
                            }
                        }

                        int remSec = Math.Max(0, (int)((deadline - Environment.TickCount64) / 1000L));
                        string modeLabel = guardArmed ? "GUARD" : $"DR0({armedThreads} THR)";
                        string skipInfo = string.IsNullOrEmpty(lastSkipReason) ? "CHANGE STAT IN-GAME" : lastSkipReason;
                        progress?.Report((30, $"{modeLabel}  |  HITS: {dr0Hits}  |  {remSec}S  |  {skipInfo}"));
                        continue;
                    }

                    uint evtCode = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(0, 4));
                    uint evtPid = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(4, 4));
                    uint evtTid = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(8, 4));
                    uint continueStatus = DBG_CONTINUE;

                    if (evtCode == CREATE_PROCESS_DEBUG_EVENT || evtCode == LOAD_DLL_DEBUG_EVENT)
                    {
                        nint hFile = (nint)BinaryPrimitives.ReadInt64LittleEndian(evtBuf.AsSpan(16, 8));
                        if (hFile != nint.Zero) CloseHandle(hFile);
                    }
                    else if (evtCode == CREATE_THREAD_DEBUG_EVENT)
                    {
                        if (initialBreakSeen && !guardArmed)
                        {
                            if (SetThreadHwBp(evtTid, targetAddress, isExecute: false, CodeWatchMode.ReadsAndWrites, watchSize, is64: true, suspendFirst: false))
                                armedThreads++;
                        }
                    }
                    else if (evtCode == EXIT_PROCESS_DEBUG_EVENT)
                    {
                        ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                        return (null, "TARGET GAME EXITED");
                    }
                    else if (evtCode == EXCEPTION_DEBUG_EVENT)
                    {
                        uint exCode = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(16, 4));

                        if (exCode == EXCEPTION_BREAKPOINT && !initialBreakSeen)
                        {
                            initialBreakSeen = true;
                            armedThreads = ArmHwBpAllThreads(pid, targetAddress, isExecute: false, CodeWatchMode.ReadsAndWrites, watchSize, is64: true, evtTid);
                            progress?.Report((25, $"ARMED {armedThreads} THREADS - GAIN OR SPEND STAT ONCE IN-GAME"));
                            continueStatus = DBG_CONTINUE;
                        }
                        else if (exCode == STATUS_GUARD_PAGE_VIOLATION && guardArmed)
                        {
                            ulong accessType = BinaryPrimitives.ReadUInt64LittleEndian(evtBuf.AsSpan(48, 8));
                            ulong faultAddr = BinaryPrimitives.ReadUInt64LittleEndian(evtBuf.AsSpan(56, 8));
                            if ((faultAddr & ~0xFFFUL) != guardPageBase)
                            {
                                ContinueDebugEvent(evtPid, evtTid, DBG_EXCEPTION_NOT_HANDLED);
                                continue;
                            }
                            bool isTargetWrite = accessType == 1UL && faultAddr >= targetAddress && faultAddr < targetAddress + (ulong)watchSize;

                            if (isTargetWrite)
                            {
                                dr0Hits++;
                                if (InspectHitAndBuildHook(evtTid, targetAddress, requireDr6Bit0: false, out CodeHookSignature? hook, out _, out string skipReason))
                                {
                                    RestorePageGuard(hVmOp, guardPageBase, guardOrigProtect, ref guardArmed);
                                    _process.UnregisterGuardPage(guardPageBase);
                                    ClearHwBpAllThreads(pid, is64: true);
                                    ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                                    captured = hook;
                                    string vtTag = hook!.VTableRva > 0 ? $"  |  VT+0x{hook.VTableRva:X}" : string.Empty;
                                    resultMsg = $"CODE HOOK LOCKED ({hook.ModuleName}+0x{hook.CodeRva:X}  |  {hook.RegisterName}+0x{hook.RegisterOffset:X}{vtTag})";
                                    break;
                                }
                                else
                                {
                                    lastSkipReason = skipReason;
                                    skippedHits++;
                                }
                            }

                            guardPageNoise++;
                            if (guardPageNoise >= 2500)
                            {
                                RestorePageGuard(hVmOp, guardPageBase, guardOrigProtect, ref guardArmed);
                                _process.UnregisterGuardPage(guardPageBase);
                                resultMsg = string.IsNullOrEmpty(lastSkipReason)
                                    ? "PAGE TOO HOT FOR PAGE_GUARD TRAP"
                                    : lastSkipReason;
                                ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                                break;
                            }

                            rearmGuardTids.Add(evtTid);
                            SetTrapFlag(evtTid, enable: true, is64: true);
                            continueStatus = DBG_CONTINUE;
                        }
                        else if (exCode == EXCEPTION_SINGLE_STEP)
                        {
                            if (rearmGuardTids.Remove(evtTid))
                            {
                                SetTrapFlag(evtTid, enable: false, is64: true);
                                if (guardArmed && rearmGuardTids.Count == 0)
                                    ReapplyPageGuard(hVmOp, guardPageBase, guardOrigProtect);
                                continueStatus = DBG_CONTINUE;
                            }
                            else if (InspectHitAndBuildHook(evtTid, targetAddress, requireDr6Bit0: true, out CodeHookSignature? hook, out bool wasOurBp, out string skipReason))
                            {
                                dr0Hits++;
                                RestorePageGuard(hVmOp, guardPageBase, guardOrigProtect, ref guardArmed);
                                _process.UnregisterGuardPage(guardPageBase);
                                ClearHwBpAllThreads(pid, is64: true);
                                SetResumeFlag(evtTid, is64: true);
                                ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                                captured = hook;
                                string vtTag = hook!.VTableRva > 0 ? $"  |  VT+0x{hook.VTableRva:X}" : string.Empty;
                                resultMsg = $"CODE HOOK LOCKED ({hook.ModuleName}+0x{hook.CodeRva:X}  |  {hook.RegisterName}+0x{hook.RegisterOffset:X}{vtTag})";
                                break;
                            }
                            else if (wasOurBp)
                            {
                                dr0Hits++;
                                skippedHits++;
                                lastSkipReason = skipReason;
                                SetResumeFlag(evtTid, is64: true);
                                continueStatus = DBG_CONTINUE;
                                if (skippedHits >= 12)
                                {
                                    resultMsg = string.IsNullOrEmpty(lastSkipReason)
                                        ? "WRITE ONLY HIT UNHOOKABLE CRT/MEMCPY CODE"
                                        : lastSkipReason;
                                    ClearHwBpAllThreads(pid, is64: true);
                                    ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                                    break;
                                }
                            }
                            else
                            {
                                continueStatus = DBG_EXCEPTION_NOT_HANDLED;
                            }
                        }
                        else
                        {
                            continueStatus = DBG_EXCEPTION_NOT_HANDLED;
                        }
                    }

                    ContinueDebugEvent(evtPid, evtTid, continueStatus);
                }

                if (ct.IsCancellationRequested)
                {
                    resultMsg = "CODE HOOK CAPTURE CANCELED";
                }
                else if (captured is null && resultMsg == "TIMED OUT WAITING FOR GAME CODE WRITE")
                {
                    if (!string.IsNullOrEmpty(lastSkipReason))
                        resultMsg = $"TIMED OUT ({dr0Hits} HIT(S), LAST: {lastSkipReason})";
                    else if (sawValueChangeInRam)
                        resultMsg = $"VALUE CHANGED IN RAM BUT WRITE TRAP MISSED ({armedThreads} THR ARMED)";
                    else
                        resultMsg = $"TIMED OUT - VALUE AT 0x{targetAddress:X} NEVER CHANGED IN RAM ({armedThreads} THR ARMED)";
                }
            }
            finally
            {
                RestorePageGuard(hVmOp, guardPageBase, guardOrigProtect, ref guardArmed);
                if (everArmedGuard) _process.UnregisterGuardPage(guardPageBase);
                foreach (uint tid in rearmGuardTids)
                    SetTrapFlag(tid, enable: false, is64: true, suspendFirst: true);
                CleanupAndDetachDebugger(pid, is64: true, everArmedGuard ? guardPageBase : 0UL, rearmGuardTids);
                if (hVmOp != nint.Zero) CloseHandle(hVmOp);
            }

            progress?.Report((captured is not null ? 100 : 0, resultMsg));
            return (captured, resultMsg);
        }

        private (ulong Address, string Message) RunReacquireOnDedicatedThread(
            WatchEntry entry,
            double? valueHint,
            int timeoutSeconds,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            CodeHookSignature? hook = entry.CodeHook;
            if (!_process.IsAttached || !_process.Is64Bit || hook is null || string.IsNullOrWhiteSpace(hook.Pattern))
                return (0UL, "NO SAVED CODE HOOK ON SELECTED STAT");

            if (!TryResolveRegisterOffset64(hook.RegisterName, out int regContextOffset))
                return (0UL, $"INVALID HOOK REGISTER: {hook.RegisterName}");

            progress?.Report((10, "LOCATING SAVED CODE SIGNATURE..."));
            if (!TryLocateHookInstruction(hook, ct, out ulong hookRip))
                return (0UL, "SAVED CODE SIGNATURE NOT FOUND (GAME MAY HAVE PATCHED)");

            ulong expectedVTableAddr = 0;
            if (hook.VTableRva > 0 && !string.IsNullOrWhiteSpace(hook.VTableModule))
            {
                ModuleEntry? vtMod = _process.GetModule(hook.VTableModule);
                if (vtMod is null)
                {
                    _process.RefreshModules();
                    vtMod = _process.GetModule(hook.VTableModule);
                }
                if (vtMod is not null)
                    expectedVTableAddr = vtMod.BaseAddress + hook.VTableRva;
            }

            uint pid = (uint)_process.Pid;
            if (!DebugActiveProcess(pid))
            {
                int err = Marshal.GetLastWin32Error();
                return (0UL, $"DEBUG ATTACH FAILED (WIN32 {err}) - RUN ByteTools AS ADMIN");
            }

            DebugSetProcessKillOnExit(false);

            byte[] evtBuf = new byte[256];
            var candidates = new Dictionary<ulong, double>();
            long deadline = Environment.TickCount64 + (timeoutSeconds * 1000L);
            long settleUntil = 0;
            bool initialBreakSeen = false;
            int armedThreads = 0;
            int totalBpHits = 0;

            try
            {
                progress?.Report((20, $"ARMING EXECUTE HOOK FOR '{entry.Label.ToUpperInvariant()}'..."));

                while (!ct.IsCancellationRequested && Environment.TickCount64 < deadline)
                {
                    if (settleUntil > 0 && Environment.TickCount64 >= settleUntil)
                        break;

                    if (!WaitForDebugEvent(evtBuf, 80))
                    {
                        int remSec = Math.Max(0, (int)((deadline - Environment.TickCount64) / 1000L));
                        string state = candidates.Count > 0
                            ? $"CAPTURED {candidates.Count} CANDIDATE(S) - VERIFYING..."
                            : $"ARMED {armedThreads} THR  |  HITS: {totalBpHits}  |  {remSec}S  |  CHANGE '{entry.Label.ToUpperInvariant()}' IN-GAME";
                        progress?.Report((45, state));
                        continue;
                    }

                    uint evtCode = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(0, 4));
                    uint evtPid = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(4, 4));
                    uint evtTid = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(8, 4));
                    uint continueStatus = DBG_CONTINUE;

                    if (evtCode == CREATE_PROCESS_DEBUG_EVENT || evtCode == LOAD_DLL_DEBUG_EVENT)
                    {
                        nint hFile = (nint)BinaryPrimitives.ReadInt64LittleEndian(evtBuf.AsSpan(16, 8));
                        if (hFile != nint.Zero) CloseHandle(hFile);
                    }
                    else if (evtCode == CREATE_THREAD_DEBUG_EVENT)
                    {
                        if (initialBreakSeen)
                        {
                            if (SetThreadHwBp(evtTid, hookRip, isExecute: true, CodeWatchMode.WritesOnly, 1, is64: true, suspendFirst: false))
                                armedThreads++;
                        }
                    }
                    else if (evtCode == EXIT_PROCESS_DEBUG_EVENT)
                    {
                        ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                        return (0UL, "TARGET GAME EXITED");
                    }
                    else if (evtCode == EXCEPTION_DEBUG_EVENT)
                    {
                        uint exCode = BinaryPrimitives.ReadUInt32LittleEndian(evtBuf.AsSpan(16, 4));

                        if (exCode == EXCEPTION_BREAKPOINT && !initialBreakSeen)
                        {
                            initialBreakSeen = true;
                            armedThreads = ArmHwBpAllThreads(pid, hookRip, isExecute: true, CodeWatchMode.WritesOnly, 1, is64: true, evtTid);
                            progress?.Report((35, $"ARMED {armedThreads} THR - CHANGE '{entry.Label.ToUpperInvariant()}' ONCE IN-GAME"));
                            continueStatus = DBG_CONTINUE;
                        }
                        else if (exCode == EXCEPTION_SINGLE_STEP)
                        {
                            if (InspectReacquireHit(
                                evtTid, hookRip, regContextOffset, hook.RegisterOffset,
                                expectedVTableAddr, hook.VTableOffset, entry,
                                out ulong candAddr, out double candVal, out bool wasOurBp))
                            {
                                candidates[candAddr] = candVal;
                                bool strongHit = expectedVTableAddr != 0 || Math.Abs(candVal) > 0.0001;
                                if (strongHit && settleUntil == 0)
                                    settleUntil = Environment.TickCount64 + 250L;
                            }

                            if (wasOurBp)
                            {
                                totalBpHits++;
                                SetResumeFlag(evtTid, is64: true);
                                continueStatus = DBG_CONTINUE;

                                if (candidates.Count >= 24 || totalBpHits >= 600)
                                {
                                    ClearHwBpAllThreads(pid, is64: true);
                                    ContinueDebugEvent(evtPid, evtTid, DBG_CONTINUE);
                                    break;
                                }
                            }
                            else
                            {
                                continueStatus = DBG_EXCEPTION_NOT_HANDLED;
                            }
                        }
                        else
                        {
                            continueStatus = DBG_EXCEPTION_NOT_HANDLED;
                        }
                    }

                    ContinueDebugEvent(evtPid, evtTid, continueStatus);
                }
            }
            finally
            {
                CleanupAndDetachDebugger(pid, is64: true);
            }

            if (ct.IsCancellationRequested)
            {
                progress?.Report((0, "CODE HOOK RE-LOCK CANCELED"));
                return (0UL, "CODE HOOK RE-LOCK CANCELED");
            }

            if (candidates.Count == 0)
            {
                string msg = totalBpHits > 0
                    ? $"CODE HIT {totalBpHits}X BUT CLASS VTABLE DID NOT MATCH - RE-CAPTURE CODE HOOK ONCE"
                    : $"TIMED OUT ({armedThreads} THR ARMED, 0 HITS) - CHANGE STAT ONCE IN-GAME";
                progress?.Report((0, msg));
                return (0UL, msg);
            }

            progress?.Report((85, $"STABILITY-CHECKING {candidates.Count} CANDIDATE(S)..."));
            ulong winner = SelectBestStableCandidate(candidates, entry, valueHint, out double winnerVal);

            if (winner < 0x10000UL)
            {
                string msg = "CAPTURED ADDRESSES WERE VOLATILE/TEMPORARY - RE-CAPTURE CODE HOOK";
                progress?.Report((0, msg));
                return (0UL, msg);
            }

            string okMsg = $"CODE HOOK RE-LOCKED '{entry.Label}' AT 0x{winner:X} (VALUE: {ValueCodec.FormatNumber(entry.ValueType, winnerVal)})";
            progress?.Report((100, okMsg));
            return (winner, okMsg);
        }

        private ulong SelectBestStableCandidate(
            Dictionary<ulong, double> captured,
            WatchEntry entry,
            double? valueHint,
            out double finalValue)
        {
            finalValue = 0;
            var sample1 = new List<(ulong Addr, double Val1)>(captured.Count);

            foreach (var kv in captured)
            {
                if (_process.ReadValue(kv.Key, entry.ValueType, out double v1, out _) && double.IsFinite(v1))
                    sample1.Add((kv.Key, v1));
            }

            if (sample1.Count == 0) return 0UL;
            Thread.Sleep(150);

            ulong bestAddr = 0;
            double bestVal = 0;
            double bestScore = double.NegativeInfinity;

            for (int i = 0; i < sample1.Count; i++)
            {
                var (addr, v1) = sample1[i];
                if (!_process.ReadValue(addr, entry.ValueType, out double v2, out _) || !double.IsFinite(v2))
                    continue;
                if (Math.Abs(v2 - v1) > 0.0001) continue;
                if (entry.MinSanity.HasValue && v2 < entry.MinSanity.Value) continue;
                if (entry.MaxSanity.HasValue && v2 > entry.MaxSanity.Value) continue;

                double score = 100.0;
                if (Math.Abs(v2) > 0.0001) score += 150.0;
                if (Math.Abs(v2) > 1e8) score -= 500.0;

                if (valueHint.HasValue && double.IsFinite(valueHint.Value))
                {
                    double hint = valueHint.Value;
                    double diff = Math.Abs(v2 - hint);
                    if (diff <= 0.5) score += 500.0;
                    else if (Math.Abs(hint) > 1.0)
                    {
                        double rel = diff / Math.Abs(hint);
                        if (rel <= 0.5) score += 350.0 - (rel * 200.0);
                        else if (rel <= 3.0) score += 100.0;
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestAddr = addr;
                    bestVal = v2;
                }
            }

            finalValue = bestVal;
            return bestAddr;
        }

        private bool TryLocateHookInstruction(CodeHookSignature hook, CancellationToken ct, out ulong ripAddress)
        {
            ripAddress = 0;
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
                    ripAddress = fastRip;
                    return true;
                }
            }

            var aobSig = new AobSignature
            {
                ModuleName = hook.ModuleName,
                Pattern = hook.Pattern,
                MatchOffset = hook.MatchOffset
            };

            if (_aobScanner.ResolveSignature(aobSig, out ulong scannedRip, ct))
            {
                if (mod is not null && scannedRip >= mod.BaseAddress && scannedRip < mod.EndAddress)
                    hook.CodeRva = scannedRip - mod.BaseAddress;
                ripAddress = scannedRip;
                return true;
            }

            return false;
        }

        private bool InspectHitAndBuildHook(
            uint threadId,
            ulong targetAddress,
            bool requireDr6Bit0,
            out CodeHookSignature? hook,
            out bool wasOurBp,
            out string skipReason)
        {
            hook = null;
            wasOurBp = false;
            skipReason = string.Empty;

            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return false;

            nint rawBuf = Marshal.AllocHGlobal(CONTEXT64_SIZE + 16);
            try
            {
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, CONTEXT64_SIZE);
                Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_AMD64_DEBUG));

                if (!GetThreadContext(hThread, ctx)) return false;

                if (requireDr6Bit0)
                {
                    ulong dr6 = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_DR6));
                    if ((dr6 & 1UL) == 0) return false;
                }
                wasOurBp = true;

                ulong rip = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RIP));
                ulong rsp = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RSP));

                if (IsNearStack(targetAddress, rsp))
                {
                    skipReason = "TARGET ADDRESS IS ON THREAD STACK";
                    return false;
                }

                ModuleEntry? mod = _process.FindModuleContaining(rip);
                if (mod is null)
                {
                    _process.RefreshModules();
                    mod = _process.FindModuleContaining(rip);
                }

                if (mod is null)
                {
                    skipReason = $"SKIPPED DYNAMIC CODE AT 0x{rip:X}";
                    return false;
                }

                if (IgnoredCodeModules.Contains(mod.Name))
                {
                    skipReason = $"SKIPPED {mod.Name}+0x{rip - mod.BaseAddress:X} (CRT/MEMCPY)";
                    return false;
                }

                string bestReg = string.Empty;
                long bestOffset = 0;
                string bestVtMod = string.Empty;
                ulong bestVtRva = 0;
                long bestVtOff = 0;
                int bestScore = int.MinValue;

                for (int i = 0; i < GpRegisters64.Length; i++)
                {
                    ulong regVal = unchecked((ulong)Marshal.ReadInt64(ctx, GpRegisters64[i].Offset));
                    if (regVal < 0x10000UL || IsNearStack(regVal, rsp)) continue;

                    long delta = unchecked((long)(targetAddress - regVal));
                    if (delta < -0x1000 || delta > 0x40000) continue;

                    string vtMod = string.Empty;
                    ulong vtRva = 0;
                    long vtOff = 0;
                    bool hasVt = delta >= 0 && delta <= 0x8000 && TryFindVTable(regVal, out vtMod, out vtRva, out vtOff);

                    int absDelta = (int)Math.Min(int.MaxValue / 4, Math.Abs(delta));
                    int score = (hasVt ? 500000 : 0) + (delta >= 0 ? 50000 : 0) - absDelta;
                    if (GpRegisters64[i].Name == "RBP") score -= 2000;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestReg = GpRegisters64[i].Name;
                        bestOffset = delta;
                        bestVtMod = vtMod;
                        bestVtRva = vtRva;
                        bestVtOff = vtOff;
                    }
                }

                if (string.IsNullOrEmpty(bestReg))
                {
                    skipReason = $"SKIPPED {mod.Name}+0x{rip - mod.BaseAddress:X} (NO BASE REG)";
                    return false;
                }

                const int preBytes = 8;
                const int totalBytes = 40;
                ulong sigStart = rip >= preBytes ? rip - preBytes : rip;
                int matchOff = (int)(rip - sigStart);
                byte[]? codeBytes = _process.ReadBytesExact(sigStart, totalBytes);
                if (codeBytes is null)
                {
                    skipReason = $"FAILED READING CODE AT 0x{rip:X}";
                    return false;
                }

                if (!X64InstructionEngine.TryComputeStealInstructions(codeBytes, matchOff, rip, 5, 64, out _, out _))
                {
                    skipReason = $"SKIPPED {mod.Name}+0x{rip - mod.BaseAddress:X} (RET/UNHOOKABLE)";
                    return false;
                }

                var sb = new StringBuilder(24 * 3);
                for (int i = 0; i < 24 && i < codeBytes.Length; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(codeBytes[i].ToString("X2", CultureInfo.InvariantCulture));
                }

                hook = new CodeHookSignature
                {
                    ModuleName = mod.Name,
                    CodeRva = rip - mod.BaseAddress,
                    Pattern = sb.ToString(),
                    MatchOffset = matchOff,
                    RegisterName = bestReg,
                    RegisterOffset = bestOffset,
                    VTableModule = bestVtMod,
                    VTableRva = bestVtRva,
                    VTableOffset = bestVtOff
                };

                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private bool InspectReacquireHit(
            uint threadId,
            ulong expectedRip,
            int regContextOffset,
            long registerOffset,
            ulong expectedVTableAddr,
            long vtableOffset,
            WatchEntry entry,
            out ulong resolvedAddr,
            out double resolvedVal,
            out bool wasOurBp)
        {
            resolvedAddr = 0;
            resolvedVal = 0;
            wasOurBp = false;

            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return false;

            nint rawBuf = Marshal.AllocHGlobal(CONTEXT64_SIZE + 16);
            try
            {
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, CONTEXT64_SIZE);
                Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_AMD64_DEBUG));

                if (!GetThreadContext(hThread, ctx)) return false;

                ulong dr6 = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_DR6));
                ulong rip = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RIP));
                if ((dr6 & 1UL) == 0 && rip != expectedRip) return false;
                wasOurBp = true;

                ulong rsp = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_RSP));
                ulong regVal = unchecked((ulong)Marshal.ReadInt64(ctx, regContextOffset));
                if (regVal < 0x10000UL || IsNearStack(regVal, rsp)) return false;

                if (expectedVTableAddr != 0)
                {
                    long vtSlot = unchecked((long)regVal + vtableOffset);
                    if (vtSlot <= 0x10000L) return false;
                    if (!_process.ReadPointer((ulong)vtSlot, out ulong actualVt) || actualVt != expectedVTableAddr)
                        return false;
                }

                long shifted = unchecked((long)regVal + registerOffset);
                if (shifted <= 0x10000L) return false;

                ulong candidate = (ulong)shifted;
                if (IsNearStack(candidate, rsp)) return false;

                if (!_process.ReadValue(candidate, entry.ValueType, out double val, out _)) return false;
                if (!double.IsFinite(val)) return false;

                if (entry.MinSanity.HasValue && val < entry.MinSanity.Value) return false;
                if (entry.MaxSanity.HasValue && val > entry.MaxSanity.Value) return false;

                resolvedAddr = candidate;
                resolvedVal = val;
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private bool TryFindVTable(ulong baseRegVal, out string moduleName, out ulong vtableRva, out long vtableOffset)
        {
            moduleName = string.Empty;
            vtableRva = 0;
            vtableOffset = 0;

            for (long off = 0; off >= -0x100; off -= 8)
            {
                long probe = unchecked((long)baseRegVal + off);
                if (probe <= 0x10000L) break;

                if (!_process.ReadPointer((ulong)probe, out ulong vtPtr) || vtPtr < 0x10000UL) continue;

                ModuleEntry? vtMod = _process.FindModuleContaining(vtPtr);
                if (vtMod is null || IgnoredCodeModules.Contains(vtMod.Name)) continue;

                if (_process.ReadPointer(vtPtr, out ulong firstMethod) &&
                    firstMethod >= vtMod.BaseAddress &&
                    firstMethod < vtMod.EndAddress)
                {
                    moduleName = vtMod.Name;
                    vtableRva = vtPtr - vtMod.BaseAddress;
                    vtableOffset = off;
                    return true;
                }
            }

            return false;
        }

        private static bool ArmPageGuard(nint hVmOp, ulong pageBase, out uint originalProtect)
        {
            originalProtect = 0;
            if (hVmOp == nint.Zero) return false;

            nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();
            if (VirtualQueryEx(hVmOp, (nuint)pageBase, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize) == 0)
                return false;
            if (mbi.State != MEM_COMMIT || (mbi.Protect & PAGE_NOACCESS) != 0 || (mbi.Protect & PAGE_GUARD) != 0)
                return false;

            uint baseProt = mbi.Protect & ~PAGE_GUARD;
            if (!VirtualProtectEx(hVmOp, (nuint)pageBase, 0x1000, baseProt | PAGE_GUARD, out uint oldProt))
                return false;

            originalProtect = oldProt & ~PAGE_GUARD;
            return true;
        }

        private static void ReapplyPageGuard(nint hVmOp, ulong pageBase, uint originalProtect)
        {
            if (hVmOp == nint.Zero || originalProtect == 0) return;
            VirtualProtectEx(hVmOp, (nuint)pageBase, 0x1000, originalProtect | PAGE_GUARD, out _);
        }

        private static void RestorePageGuard(nint hVmOp, ulong pageBase, uint originalProtect, ref bool guardArmed)
        {
            if (!guardArmed) return;
            guardArmed = false;
            if (hVmOp != nint.Zero && originalProtect != 0)
                VirtualProtectEx(hVmOp, (nuint)pageBase, 0x1000, originalProtect, out _);
        }

        private static bool IsNearStack(ulong address, ulong rsp)
        {
            if (rsp < 0x10000UL) return false;
            ulong diff = address >= rsp ? address - rsp : rsp - address;
            return diff < 0x20000UL;
        }

        private static void CleanupAndDetachDebugger(
            uint pid,
            bool is64,
            ulong guardedPageBase = 0UL,
            HashSet<uint>? pendingRearmTids = null)
        {
            ClearHwBpAllThreads(pid, is64, suspendFirst: true);

            byte[] drainBuf = new byte[256];
            long drainEnd = Environment.TickCount64 + 80;
            bool host64 = IntPtr.Size == 8;
            while (Environment.TickCount64 < drainEnd)
            {
                if (!WaitForDebugEvent(drainBuf, 15)) break;

                uint evtCode = BinaryPrimitives.ReadUInt32LittleEndian(drainBuf.AsSpan(0, 4));
                uint evtPid = BinaryPrimitives.ReadUInt32LittleEndian(drainBuf.AsSpan(4, 4));
                uint evtTid = BinaryPrimitives.ReadUInt32LittleEndian(drainBuf.AsSpan(8, 4));

                if (evtCode == CREATE_PROCESS_DEBUG_EVENT || evtCode == LOAD_DLL_DEBUG_EVENT)
                {
                    nint hFile = host64
                        ? (nint)BinaryPrimitives.ReadInt64LittleEndian(drainBuf.AsSpan(16, 8))
                        : (nint)BinaryPrimitives.ReadInt32LittleEndian(drainBuf.AsSpan(12, 4));
                    if (hFile != nint.Zero) CloseHandle(hFile);
                }

                uint status = DBG_CONTINUE;
                if (evtCode == EXCEPTION_DEBUG_EVENT)
                {
                    uint exCode = BinaryPrimitives.ReadUInt32LittleEndian(drainBuf.AsSpan(host64 ? 16 : 12, 4));
                    if (exCode == STATUS_GUARD_PAGE_VIOLATION)
                    {
                        ulong faultAddr = host64
                            ? BinaryPrimitives.ReadUInt64LittleEndian(drainBuf.AsSpan(56, 8))
                            : BinaryPrimitives.ReadUInt32LittleEndian(drainBuf.AsSpan(36, 4));
                        status = (guardedPageBase != 0 && (faultAddr & ~0xFFFUL) == guardedPageBase)
                            ? DBG_CONTINUE
                            : DBG_EXCEPTION_NOT_HANDLED;
                    }
                    else if (exCode == EXCEPTION_SINGLE_STEP || exCode == STATUS_WX86_SINGLE_STEP)
                    {
                        bool ours = (pendingRearmTids is not null && pendingRearmTids.Remove(evtTid)) ||
                                    IsDr6Bit0Set(evtTid, is64);
                        if (ours)
                        {
                            ClearThreadHwBp(evtTid, is64, suspendFirst: false);
                            SetTrapFlag(evtTid, enable: false, is64, suspendFirst: false);
                            SetResumeFlag(evtTid, is64);
                            status = DBG_CONTINUE;
                        }
                        else
                        {
                            status = DBG_EXCEPTION_NOT_HANDLED;
                        }
                    }
                    else
                    {
                        status = DBG_EXCEPTION_NOT_HANDLED;
                    }
                }

                ContinueDebugEvent(evtPid, evtTid, status);
            }

            DebugActiveProcessStop(pid);
        }

        private static bool IsDr6Bit0Set(uint threadId, bool is64)
        {
            nint hThread = OpenThread(THREAD_GET_CONTEXT, false, threadId);
            if (hThread == nint.Zero) return false;
            int ctxSize = is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE;
            nint rawBuf = Marshal.AllocHGlobal(ctxSize + 16);
            try
            {
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, ctxSize);
                if (is64)
                {
                    Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_DEBUG_ONLY));
                    return GetThreadContext(hThread, ctx) && (unchecked((ulong)Marshal.ReadInt64(ctx, OFF_DR6)) & 1UL) != 0;
                }
                else
                {
                    Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_DEBUG_ONLY));
                    return Wow64GetThreadContext(hThread, ctx) && (unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_DR6)) & 1U) != 0;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private static int ArmHwBpAllThreads(uint pid, ulong address, bool isExecute, CodeWatchMode mode, int byteSize, bool is64, uint breakThreadId)
        {
            int count = 0;
            foreach (uint tid in EnumerateProcessThreads(pid))
            {
                if (tid == breakThreadId) continue;
                if (SetThreadHwBp(tid, address, isExecute, mode, byteSize, is64, suspendFirst: false))
                    count++;
            }
            return count;
        }

        private static void ClearHwBpAllThreads(uint pid, bool is64, bool suspendFirst = false)
        {
            foreach (uint tid in EnumerateProcessThreads(pid))
                ClearThreadHwBp(tid, is64, suspendFirst);
        }

        private static bool SetThreadHwBp(uint threadId, ulong address, bool isExecute, CodeWatchMode mode, int byteSize, bool is64, bool suspendFirst)
        {
            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return false;

            int ctxSize = is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE;
            nint rawBuf = Marshal.AllocHGlobal(ctxSize + 16);
            bool suspended = false;
            try
            {
                if (suspendFirst && SuspendThread(hThread) != uint.MaxValue) suspended = true;

                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, ctxSize);

                ulong rwBits = isExecute ? 0UL : (mode == CodeWatchMode.WritesOnly ? 1UL : 3UL);
                ulong lenBits = isExecute ? 0UL : byteSize switch
                {
                    2 => 1UL,
                    4 => 3UL,
                    8 => is64 ? 2UL : 3UL,
                    _ => 0UL
                };

                if (is64)
                {
                    Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_DEBUG_ONLY));
                    if (!GetThreadContext(hThread, ctx)) return false;

                    ulong dr7 = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_DR7));
                    dr7 &= ~(0x3UL | (0xFUL << 16));
                    dr7 |= 1UL | (rwBits << 16) | (lenBits << 18);

                    Marshal.WriteInt64(ctx, OFF_DR0, unchecked((long)address));
                    Marshal.WriteInt64(ctx, OFF_DR6, 0L);
                    Marshal.WriteInt64(ctx, OFF_DR7, unchecked((long)dr7));
                    return SetThreadContext(hThread, ctx);
                }
                else
                {
                    Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_DEBUG_ONLY));
                    if (!Wow64GetThreadContext(hThread, ctx)) return false;

                    uint dr7 = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_DR7));
                    dr7 &= ~(0x3U | (0xFU << 16));
                    dr7 |= 1U | ((uint)rwBits << 16) | ((uint)lenBits << 18);

                    Marshal.WriteInt32(ctx, OFF_W64_DR0, unchecked((int)(uint)address));
                    Marshal.WriteInt32(ctx, OFF_W64_DR6, 0);
                    Marshal.WriteInt32(ctx, OFF_W64_DR7, unchecked((int)dr7));
                    return Wow64SetThreadContext(hThread, ctx);
                }
            }
            finally
            {
                if (suspended) ResumeThread(hThread);
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private static void ClearThreadHwBp(uint threadId, bool is64, bool suspendFirst = false)
        {
            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return;

            int ctxSize = is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE;
            nint rawBuf = Marshal.AllocHGlobal(ctxSize + 16);
            bool suspended = false;
            try
            {
                if (suspendFirst && SuspendThread(hThread) != uint.MaxValue) suspended = true;
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, ctxSize);

                if (is64)
                {
                    Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_DEBUG_ONLY));
                    if (GetThreadContext(hThread, ctx))
                    {
                        ulong dr7 = unchecked((ulong)Marshal.ReadInt64(ctx, OFF_DR7));
                        dr7 &= ~(0x3UL | (0xFUL << 16));
                        Marshal.WriteInt64(ctx, OFF_DR0, 0L);
                        Marshal.WriteInt64(ctx, OFF_DR6, 0L);
                        Marshal.WriteInt64(ctx, OFF_DR7, unchecked((long)dr7));
                        SetThreadContext(hThread, ctx);
                    }
                }
                else
                {
                    Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_DEBUG_ONLY));
                    if (Wow64GetThreadContext(hThread, ctx))
                    {
                        uint dr7 = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_DR7));
                        dr7 &= ~(0x3U | (0xFU << 16));
                        Marshal.WriteInt32(ctx, OFF_W64_DR0, 0);
                        Marshal.WriteInt32(ctx, OFF_W64_DR6, 0);
                        Marshal.WriteInt32(ctx, OFF_W64_DR7, unchecked((int)dr7));
                        Wow64SetThreadContext(hThread, ctx);
                    }
                }
            }
            finally
            {
                if (suspended) ResumeThread(hThread);
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private static void SetResumeFlag(uint threadId, bool is64)
        {
            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return;

            int ctxSize = is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE;
            nint rawBuf = Marshal.AllocHGlobal(ctxSize + 16);
            try
            {
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, ctxSize);

                if (is64)
                {
                    Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_CONTROL_DEBUG));
                    if (GetThreadContext(hThread, ctx))
                    {
                        uint eflags = unchecked((uint)Marshal.ReadInt32(ctx, OFF_EFLAGS)) | EFLAGS_RF;
                        Marshal.WriteInt32(ctx, OFF_EFLAGS, unchecked((int)eflags));
                        Marshal.WriteInt64(ctx, OFF_DR6, 0L);
                        SetThreadContext(hThread, ctx);
                    }
                }
                else
                {
                    Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_CONTROL_DEBUG));
                    if (Wow64GetThreadContext(hThread, ctx))
                    {
                        uint eflags = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_EFLAGS)) | EFLAGS_RF;
                        Marshal.WriteInt32(ctx, OFF_W64_EFLAGS, unchecked((int)eflags));
                        Marshal.WriteInt32(ctx, OFF_W64_DR6, 0);
                        Wow64SetThreadContext(hThread, ctx);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private static void SetTrapFlag(uint threadId, bool enable, bool is64, bool suspendFirst = false)
        {
            nint hThread = OpenThread(THREAD_ACCESS, false, threadId);
            if (hThread == nint.Zero) return;

            int ctxSize = is64 ? CONTEXT64_SIZE : WOW64_CONTEXT_SIZE;
            nint rawBuf = Marshal.AllocHGlobal(ctxSize + 16);
            bool suspended = false;
            try
            {
                if (suspendFirst && SuspendThread(hThread) != uint.MaxValue) suspended = true;
                nint ctx = Align16(rawBuf);
                ZeroMemory(ctx, ctxSize);

                if (is64)
                {
                    Marshal.WriteInt32(ctx, OFF_CONTEXT_FLAGS, unchecked((int)CONTEXT_CONTROL_DEBUG));
                    if (GetThreadContext(hThread, ctx))
                    {
                        uint eflags = unchecked((uint)Marshal.ReadInt32(ctx, OFF_EFLAGS));
                        eflags = enable ? (eflags | EFLAGS_TF) : (eflags & ~EFLAGS_TF);
                        Marshal.WriteInt32(ctx, OFF_EFLAGS, unchecked((int)eflags));
                        Marshal.WriteInt64(ctx, OFF_DR6, 0L);
                        SetThreadContext(hThread, ctx);
                    }
                }
                else
                {
                    Marshal.WriteInt32(ctx, OFF_W64_FLAGS, unchecked((int)WOW64_CONTEXT_CONTROL_DEBUG));
                    if (Wow64GetThreadContext(hThread, ctx))
                    {
                        uint eflags = unchecked((uint)Marshal.ReadInt32(ctx, OFF_W64_EFLAGS));
                        eflags = enable ? (eflags | EFLAGS_TF) : (eflags & ~EFLAGS_TF);
                        Marshal.WriteInt32(ctx, OFF_W64_EFLAGS, unchecked((int)eflags));
                        Marshal.WriteInt32(ctx, OFF_W64_DR6, 0);
                        Wow64SetThreadContext(hThread, ctx);
                    }
                }
            }
            finally
            {
                if (suspended) ResumeThread(hThread);
                Marshal.FreeHGlobal(rawBuf);
                CloseHandle(hThread);
            }
        }

        private static List<uint> EnumerateProcessThreads(uint pid)
        {
            var tids = new List<uint>(64);
            nint snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
            if (snap == nint.Zero || snap == new nint(-1)) return tids;

            try
            {
                THREADENTRY32 te = new() { dwSize = (uint)Marshal.SizeOf<THREADENTRY32>() };
                if (Thread32First(snap, ref te))
                {
                    do
                    {
                        if (te.th32OwnerProcessID == pid)
                            tids.Add(te.th32ThreadID);
                    }
                    while (Thread32Next(snap, ref te));
                }
            }
            finally
            {
                CloseHandle(snap);
            }

            return tids;
        }

        private static bool TryResolveRegisterOffset64(string name, out int offset)
        {
            for (int i = 0; i < GpRegisters64.Length; i++)
            {
                if (GpRegisters64[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    offset = GpRegisters64[i].Offset;
                    return true;
                }
            }
            offset = 0;
            return false;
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

        private static nint Align16(nint ptr) => new((ptr.ToInt64() + 15L) & ~15L);

        private static void ZeroMemory(nint ptr, int byteCount)
        {
            int i = 0;
            for (; i + 8 <= byteCount; i += 8) Marshal.WriteInt64(ptr, i, 0L);
            for (; i < byteCount; i++) Marshal.WriteByte(ptr, i, 0);
        }
    }
}