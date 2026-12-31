#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class VehDebugClient
    {
        private const uint PROCESS_INJECT_ACCESS = 0x0002 | 0x0008 | 0x0010 | 0x0020 | 0x0400;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint PAGE_READWRITE = 0x04;
        private const uint WAIT_OBJECT_0 = 0x00000000;

        private const uint VEH_MAGIC = 0x48455642;
        private const int HIT_PACKET_BYTES = 152;
        private const int CMD_PACKET_BYTES = 24;

        private static readonly string[] RegNames64 =
        {
            "RAX", "RCX", "RDX", "RBX", "RSP", "RBP", "RSI", "RDI",
            "R8", "R9", "R10", "R11", "R12", "R13", "R14", "R15"
        };

        private static readonly string[] RegNames32 =
        {
            "EAX", "ECX", "EDX", "EBX", "ESP", "EBP", "ESI", "EDI"
        };

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(nint hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nuint VirtualAllocEx(nint hProcess, nuint lpAddress, nuint dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFreeEx(nint hProcess, nuint lpAddress, nuint dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(nint hProcess, nuint lpBaseAddress, byte[] lpBuffer, nuint nSize, out nuint lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint CreateRemoteThread(nint hProcess, nint lpThreadAttributes, nuint dwStackSize, nuint lpStartAddress, nuint lpParameter, uint dwCreationFlags, out uint lpThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern nint GetModuleHandleW(string lpModuleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern nint GetProcAddress(nint hModule, string procName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(SafePipeHandle Pipe, out uint ClientProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeThread(nint hThread, out uint lpExitCode);

        private readonly MemoryProcess _process;

        public VehDebugClient(MemoryProcess process)
        {
            _process = process;
        }

        public static string? FindVehDllPath(bool is64Bit)
        {
            string fileName = is64Bit ? "ByteToolsVeh64.dll" : "ByteToolsVeh32.dll";
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, fileName),
                Path.Combine(baseDir, "Native", fileName),
                Path.Combine(baseDir, "Native", "ByteToolsVeh", fileName)
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        public async Task<(List<CodeInspectorHit> Hits, string Message)> InspectAccessesViaVehAsync(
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
                return (new List<CodeInspectorHit>(), "ATTACH TO A GAME FIRST");

            bool is64 = _process.Is64Bit;
            string? dllPath = FindVehDllPath(is64);
            if (string.IsNullOrEmpty(dllPath))
            {
                string needed = is64 ? "ByteToolsVeh64.dll" : "ByteToolsVeh32.dll";
                return (new List<CodeInspectorHit>(),
                    $"VEH AGENT '{needed}' NOT FOUND IN APP FOLDER (BUILD Native\\ByteToolsVeh\\build_veh.bat OR DISABLE VEH IN SETTINGS)");
            }

            string pipeName = $"ByteToolsVeh_{_process.Pid}";
            int watchSize = ValueCodec.GetByteSize(valueType);
            if (!is64 && watchSize > 4) watchSize = 4;
            if ((targetAddress & (ulong)(watchSize - 1)) != 0) watchSize = 1;

            try
            {
                using var pipe = new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                progress?.Report((5, $"Injecting opt-in VEH agent ({Path.GetFileName(dllPath)})..."));
                using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var linkedConn = CancellationTokenSource.CreateLinkedTokenSource(ct, connectTimeout.Token);
                Task waitConnTask = pipe.WaitForConnectionAsync(linkedConn.Token);

                if (!InjectDll(dllPath, is64, out string injectErr))
                    return (new List<CodeInspectorHit>(), injectErr);

                try
                {
                    await waitConnTask;
                }
                catch (OperationCanceledException)
                {
                    return (new List<CodeInspectorHit>(), "VEH agent timed out connecting to pipe.");
                }

                if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out uint clientPid) ||
                    clientPid != (uint)_process.Pid)
                {
                    pipe.Disconnect();
                    return (new List<CodeInspectorHit>(),
                        $"Rejected unexpected VEH pipe client PID {clientPid} (expected {_process.Pid}).");
                }

                byte[] startCmd = BuildCommandPacket(1U, (uint)watchSize, watchMode == CodeWatchMode.WritesOnly ? 0U : 1U, targetAddress);
                await pipe.WriteAsync(startCmd, ct);
                await pipe.FlushAsync(ct);

                long startTick = Environment.TickCount64;
                long deadline = startTick + (Math.Clamp(durationSeconds, 3, 120) * 1000L);
                long lastUiPush = 0;
                int totalEvents = 0;

                byte[] packetBuf = new byte[HIT_PACKET_BYTES];
                int buffered = 0;
                string modeTag = watchMode == CodeWatchMode.WritesOnly ? "writes" : "accesses";

                using var loopCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                Task<int>? pendingRead = null;

                try
                {
                    while (!ct.IsCancellationRequested && pipe.IsConnected && Environment.TickCount64 < deadline)
                    {
                        pendingRead ??= pipe.ReadAsync(packetBuf, buffered, HIT_PACKET_BYTES - buffered, loopCts.Token);

                        int remainingMs = (int)Math.Max(50, Math.Min(250, deadline - Environment.TickCount64));
                        Task tickTask = Task.Delay(remainingMs, loopCts.Token);
                        Task completed = await Task.WhenAny(pendingRead, tickTask);

                        if (completed == pendingRead)
                        {
                            int n;
                            try
                            {
                                n = await pendingRead;
                            }
                            catch (OperationCanceledException)
                            {
                                pendingRead = null;
                                break;
                            }

                            pendingRead = null;
                            if (n <= 0) break;
                            buffered += n;

                            if (buffered == HIT_PACKET_BYTES)
                            {
                                buffered = 0;
                                if (BinaryPrimitives.ReadUInt32LittleEndian(packetBuf.AsSpan(0, 4)) == VEH_MAGIC)
                                {
                                    bool pkt64 = BinaryPrimitives.ReadUInt32LittleEndian(packetBuf.AsSpan(4, 4)) != 0;
                                    ulong rip = BinaryPrimitives.ReadUInt64LittleEndian(packetBuf.AsSpan(8, 8));
                                    ulong rsp = BinaryPrimitives.ReadUInt64LittleEndian(packetBuf.AsSpan(16, 8));

                                    var regs = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
                                    string[] names = pkt64 ? RegNames64 : RegNames32;
                                    for (int i = 0; i < names.Length; i++)
                                        regs[names[i]] = BinaryPrimitives.ReadUInt64LittleEndian(packetBuf.AsSpan(24 + (i * 8), 8));

                                    totalEvents++;
                                    CodeBreakpointTracker.RecordInspectorHit(
                                        _process, hitsByIp, rip, rsp, targetAddress, pkt64,
                                        watchMode == CodeWatchMode.WritesOnly, regs, isPostTrap: true);

                                    long now = Environment.TickCount64;
                                    if (onHitsUpdated is not null && now - lastUiPush >= 150)
                                    {
                                        lastUiPush = now;
                                        onHitsUpdated(CodeBreakpointTracker.SortInspectorHits(hitsByIp));
                                    }
                                }
                            }
                        }

                        long curTick = Environment.TickCount64;
                        int remSec = Math.Max(0, (int)((deadline - curTick) / 1000L));
                        int pct = (int)Math.Clamp(((curTick - startTick) * 100L) / Math.Max(1, deadline - startTick), 10, 99);
                        progress?.Report((pct, $"VEH {modeTag} - {hitsByIp.Count} instruction(s), {totalEvents} hit(s) ({remSec}s left)"));
                    }
                }
                finally
                {
                    loopCts.Cancel();
                    if (pendingRead is not null)
                    {
                        try { await pendingRead; } catch { }
                    }
                }

                if (pipe.IsConnected)
                {
                    try
                    {
                        using var stopCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                        byte[] stopCmd = BuildCommandPacket(2U, 0, 0, 0);
                        await pipe.WriteAsync(stopCmd, stopCts.Token);
                        await pipe.FlushAsync(stopCts.Token);
                    }
                    catch { }
                }

                List<CodeInspectorHit> finalList = CodeBreakpointTracker.SortInspectorHits(hitsByIp);
                onHitsUpdated?.Invoke(finalList);
                string msg = $"VEH inspector done - {finalList.Count} instruction(s), {totalEvents} hit(s).";
                progress?.Report((100, msg));
                return (finalList, msg);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                return (CodeBreakpointTracker.SortInspectorHits(hitsByIp), $"VEH ERROR: {ex.Message}");
            }
        }

        private bool InjectDll(string fullDllPath, bool targetIs64Bit, out string error)
        {
            error = string.Empty;
            string dllName = Path.GetFileName(fullDllPath);

            _process.RefreshModules();
            if (_process.GetModule(dllName) is not null)
            {
                error = $"VEH agent '{dllName}' is already loaded in the target process.";
                return false;
            }

            ulong loadLibraryAddr = ResolveRemoteLoadLibraryW(targetIs64Bit);
            if (loadLibraryAddr < 0x10000UL)
            {
                error = "Could not resolve remote LoadLibraryW address.";
                return false;
            }

            nint hProc = OpenProcess(PROCESS_INJECT_ACCESS, false, _process.Pid);
            if (hProc == nint.Zero)
            {
                error = $"OpenProcess failed for VEH (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            nuint remoteMem = 0;
            try
            {
                byte[] pathBytes = Encoding.Unicode.GetBytes(fullDllPath + "\0");
                remoteMem = VirtualAllocEx(hProc, nuint.Zero, (nuint)pathBytes.Length, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                if (remoteMem == 0)
                {
                    error = "VirtualAllocEx failed for VEH DLL path.";
                    return false;
                }

                if (!WriteProcessMemory(hProc, remoteMem, pathBytes, (nuint)pathBytes.Length, out _))
                {
                    error = "WriteProcessMemory failed for VEH DLL path.";
                    return false;
                }

                nint hThread = CreateRemoteThread(hProc, nint.Zero, 0, (nuint)loadLibraryAddr, remoteMem, 0, out _);
                if (hThread == nint.Zero)
                {
                    error = $"CreateRemoteThread failed for VEH (Win32 {Marshal.GetLastWin32Error()}).";
                    return false;
                }

                uint waitRes;
                bool loadedOk = false;
                try
                {
                    waitRes = WaitForSingleObject(hThread, 4000);
                    if (waitRes == WAIT_OBJECT_0)
                    {
                        if (GetExitCodeThread(hThread, out uint exitCode) && exitCode != 0)
                        {
                            loadedOk = true;
                        }
                        else
                        {
                            _process.RefreshModules();
                            loadedOk = _process.GetModule(dllName) is not null;
                        }
                    }
                }
                finally
                {
                    CloseHandle(hThread);
                }

                if (waitRes != WAIT_OBJECT_0)
                {
                    remoteMem = 0;
                    error = "LoadLibraryW timed out in the target process (remote path buffer left allocated).";
                    return false;
                }

                if (!loadedOk)
                {
                    error = $"LoadLibraryW failed to load '{dllName}' in the target process.";
                    return false;
                }

                return true;
            }
            finally
            {
                if (remoteMem != 0) VirtualFreeEx(hProc, remoteMem, 0, MEM_RELEASE);
                CloseHandle(hProc);
            }
        }

        private ulong ResolveRemoteLoadLibraryW(bool targetIs64Bit)
        {
            if (targetIs64Bit && Environment.Is64BitProcess)
            {
                nint k32 = GetModuleHandleW("kernel32.dll");
                if (k32 == nint.Zero) return 0;
                nint fn = GetProcAddress(k32, "LoadLibraryW");
                return fn != nint.Zero ? (ulong)fn.ToInt64() : 0;
            }

            _process.RefreshModules();
            ModuleEntry? k32Mod = _process.Modules.FirstOrDefault(m =>
                m.Name.Equals("kernel32.dll", StringComparison.OrdinalIgnoreCase) &&
                m.BaseAddress >= 0x10000UL &&
                (m.BaseAddress < 0x100000000UL ||
                 m.FilePath.Contains("SysWOW64", StringComparison.OrdinalIgnoreCase)));

            if (k32Mod is null) return 0;
            return FindPe32ExportAddress(k32Mod.BaseAddress, "LoadLibraryW");
        }

        private ulong FindPe32ExportAddress(ulong modBase, string exportName)
        {
            byte[]? dos = _process.ReadBytesExact(modBase, 0x40);
            if (dos is null || BinaryPrimitives.ReadUInt16LittleEndian(dos) != 0x5A4D) return 0;

            int eLfanew = BinaryPrimitives.ReadInt32LittleEndian(dos.AsSpan(0x3C, 4));
            if (eLfanew < 0x40 || eLfanew > 0x100000) return 0;

            byte[]? nt = _process.ReadBytesExact(modBase + (ulong)eLfanew, 0x80);
            if (nt is null || BinaryPrimitives.ReadUInt32LittleEndian(nt) != 0x00004550) return 0;

            ushort optMagic = BinaryPrimitives.ReadUInt16LittleEndian(nt.AsSpan(0x18, 2));
            if (optMagic != 0x010B) return 0;

            uint exportRva = BinaryPrimitives.ReadUInt32LittleEndian(nt.AsSpan(0x78, 4));
            uint exportSize = BinaryPrimitives.ReadUInt32LittleEndian(nt.AsSpan(0x7C, 4));
            if (exportRva == 0 || exportSize < 40) return 0;

            byte[]? expDir = _process.ReadBytesExact(modBase + exportRva, 40);
            if (expDir is null) return 0;

            uint numFuncs = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(20, 4));
            uint numNames = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(24, 4));
            uint addrFuncsRva = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(28, 4));
            uint addrNamesRva = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(32, 4));
            uint addrOrdsRva = BinaryPrimitives.ReadUInt32LittleEndian(expDir.AsSpan(36, 4));

            if (numNames == 0 || numNames > 16384 || numFuncs == 0) return 0;

            byte[]? namesBuf = _process.ReadBytesExact(modBase + addrNamesRva, (int)(numNames * 4));
            byte[]? ordsBuf = _process.ReadBytesExact(modBase + addrOrdsRva, (int)(numNames * 2));
            if (namesBuf is null || ordsBuf is null) return 0;

            int lo = 0;
            int hi = (int)numNames - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) / 2);
                uint nameRva = BinaryPrimitives.ReadUInt32LittleEndian(namesBuf.AsSpan(mid * 4, 4));
                byte[]? nameBytes = _process.ReadBytesExact(modBase + nameRva, exportName.Length + 1);
                if (nameBytes is null) return 0;

                int zeroIdx = Array.IndexOf(nameBytes, (byte)0);
                int cmpLen = zeroIdx >= 0 ? zeroIdx : nameBytes.Length;
                string candidate = Encoding.ASCII.GetString(nameBytes, 0, cmpLen);
                int cmp = string.CompareOrdinal(candidate, exportName);

                if (cmp == 0 && zeroIdx == exportName.Length)
                {
                    ushort ordinal = BinaryPrimitives.ReadUInt16LittleEndian(ordsBuf.AsSpan(mid * 2, 2));
                    if (ordinal >= numFuncs) return 0;

                    byte[]? fnRvaBytes = _process.ReadBytesExact(modBase + addrFuncsRva + (ulong)(ordinal * 4), 4);
                    if (fnRvaBytes is null) return 0;

                    uint fnRva = BinaryPrimitives.ReadUInt32LittleEndian(fnRvaBytes);
                    if (fnRva == 0 || (fnRva >= exportRva && fnRva < exportRva + exportSize))
                        return 0;

                    return modBase + fnRva;
                }

                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }

            return 0;
        }

        private static byte[] BuildCommandPacket(uint cmd, uint watchSize, uint watchMode, ulong targetAddress)
        {
            byte[] buf = new byte[CMD_PACKET_BYTES];
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), cmd);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), watchSize);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8, 4), watchMode);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(12, 4), 0U);
            BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(16, 8), targetAddress);
            return buf;
        }

    }
}