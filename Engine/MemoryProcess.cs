#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class MemoryProcess : IDisposable
    {
        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;
        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint PROCESS_ALL_MEM = PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_PRIVATE = 0x20000;
        private const uint MEM_MAPPED = 0x40000;
        private const uint MEM_IMAGE = 0x1000000;
        private const uint PAGE_READONLY = 0x02;
        private const uint PAGE_READWRITE = 0x04;
        private const uint PAGE_WRITECOPY = 0x08;
        private const uint PAGE_EXECUTE = 0x10;
        private const uint PAGE_EXECUTE_READ = 0x20;
        private const uint PAGE_EXECUTE_READWRITE = 0x40;
        private const uint PAGE_EXECUTE_WRITECOPY = 0x80;
        private const uint PAGE_GUARD = 0x100;
        private const uint PAGE_NOACCESS = 0x01;
        private const uint TH32CS_SNAPMODULE = 0x00000008;
        private const uint TH32CS_SNAPMODULE32 = 0x00000010;
        private const uint STILL_ACTIVE = 259;
        private const int ERROR_BAD_LENGTH = 24;

        private static readonly string[] KnownAntiCheatProcesses =
        {
            "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BEDaisy",
            "vgc", "vgtray", "FACEITService", "faceitclient",
            "GameMon", "GameMon64", "PnkBstrA", "PnkBstrB",
            "equ8_anticheat", "xhunter1", "HoYoKProtect"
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
        private struct PSAPI_WORKING_SET_EX_INFORMATION
        {
            public nuint VirtualAddress;
            public nuint VirtualAttributes;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MODULEENTRY32W
        {
            public uint dwSize;
            public uint th32ModuleID;
            public uint th32ProcessID;
            public uint GlblcntUsage;
            public uint ProccntUsage;
            public nint modBaseAddr;
            public uint modBaseSize;
            public nint hModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExePath;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(nint hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(nint hProcess, nuint lpBaseAddress, [Out] byte[] lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(nint hProcess, nuint lpBaseAddress, byte[] lpBuffer, nuint nSize, out nuint lpNumberOfBytesWritten);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(nint hProcess, nuint lpBaseAddress, out ulong lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(nint hProcess, nuint lpBaseAddress, out uint lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtectEx(nint hProcess, nuint lpAddress, nuint dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushInstructionCache(nint hProcess, nuint lpBaseAddress, nuint dwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nuint VirtualQueryEx(nint hProcess, nuint lpAddress, out MEMORY_BASIC_INFORMATION64 lpBuffer, nuint dwLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool K32QueryWorkingSetEx(nint hProcess, [In, Out] PSAPI_WORKING_SET_EX_INFORMATION[] pv, uint cb);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern nint CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool Module32FirstW(nint hSnapshot, ref MODULEENTRY32W lpme);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool Module32NextW(nint hSnapshot, ref MODULEENTRY32W lpme);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsWow64Process(nint hProcess, out bool wow64Process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(nint hProcess, out uint lpExitCode);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageNameW(nint hProcess, uint dwFlags, [Out] char[] lpExeName, ref uint lpdwSize);

        private readonly ReaderWriterLockSlim _handleLock = new(LockRecursionPolicy.NoRecursion);
        private nint _handle;
        private volatile ModuleEntry[] _modules = Array.Empty<ModuleEntry>();
        private volatile (ulong Start, ulong End)[] _guardRanges = Array.Empty<(ulong, ulong)>();
        private readonly object _guardLock = new();
        private readonly List<(ulong Start, ulong End)> _explicitGuards = new();
        private volatile (ulong Start, ulong End)[] _explicitGuardSnap = Array.Empty<(ulong, ulong)>();
        private ulong _minModuleAddr = ulong.MaxValue;
        private ulong _maxModuleAddr;
        private bool _disposed;

        public int Pid { get; private set; }
        public string ProcessName { get; private set; } = string.Empty;
        public string WindowTitle { get; private set; } = string.Empty;
        public string MainModulePath { get; private set; } = string.Empty;
        public string ExecutableHash { get; private set; } = string.Empty;
        public bool Is64Bit { get; private set; } = true;
        public int PointerSize => Is64Bit ? 8 : 4;
        public IReadOnlyList<ModuleEntry> Modules => _modules;
        public Func<string, ulong>? AnchorResolver { get; set; }
        public Func<ulong, byte[], bool>? SafeCodePatcher { get; set; }

        public bool HasHandle => !_disposed && Volatile.Read(ref _handle) != nint.Zero;

        public bool IsAttached
        {
            get
            {
                if (_disposed) return false;
                _handleLock.EnterReadLock();
                try
                {
                    return _handle != nint.Zero && GetExitCodeProcess(_handle, out uint code) && code == STILL_ACTIVE;
                }
                finally
                {
                    _handleLock.ExitReadLock();
                }
            }
        }

        public bool IsValidUserAddress(ulong addr)
        {
            ulong maxAddr = Is64Bit ? 0x00007FFFFFFFFFFFUL : 0x7FFFFFFFUL;
            return addr >= 0x10000UL && addr < maxAddr;
        }

        public static List<ProcessEntry> EnumerateProcesses()
        {
            int selfPid = Environment.ProcessId;
            var results = new List<ProcessEntry>();

            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == selfPid || p.Id <= 4) continue;

                    string title = string.Empty;
                    try { title = p.MainWindowTitle ?? string.Empty; } catch { }

                    string path = string.Empty;
                    bool is64 = true;
                    nint h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                    if (h != nint.Zero)
                    {
                        try
                        {
                            if (IsWow64Process(h, out bool isWow64))
                                is64 = Environment.Is64BitOperatingSystem && !isWow64;
                            path = QueryImagePath(h);
                        }
                        finally
                        {
                            CloseHandle(h);
                        }
                    }

                    results.Add(new ProcessEntry
                    {
                        Pid = p.Id,
                        ProcessName = p.ProcessName,
                        WindowTitle = title.Trim(),
                        MainModulePath = path,
                        Is64Bit = is64
                    });
                }
                catch { }
                finally { p.Dispose(); }
            }

            return results
                .OrderByDescending(x => !string.IsNullOrWhiteSpace(x.WindowTitle))
                .ThenByDescending(x => x.ProcessName.Contains("-Shipping", StringComparison.OrdinalIgnoreCase))
                .ThenBy(x => x.ProcessName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static bool TryDetectAntiCheat(out string detectedName)
        {
            detectedName = string.Empty;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
                    for (int i = 0; i < KnownAntiCheatProcesses.Length; i++)
                    {
                        if (name.Equals(KnownAntiCheatProcesses[i], StringComparison.OrdinalIgnoreCase))
                        {
                            detectedName = name;
                            return true;
                        }
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
            return false;
        }

        public static int? FindShippingSiblingPid(int pid)
        {
            int resolved = ResolveShippingSiblingPid(pid);
            return resolved != pid ? resolved : null;
        }

        public void RegisterGuardPage(ulong pageBase, ulong size = 0x1000UL)
        {
            if (pageBase < 0x10000UL || size == 0) return;
            lock (_guardLock)
            {
                _explicitGuards.RemoveAll(g => g.Start == pageBase);
                _explicitGuards.Add((pageBase, pageBase + size));
                _explicitGuardSnap = _explicitGuards.ToArray();
            }
        }

        public void UnregisterGuardPage(ulong pageBase)
        {
            lock (_guardLock)
            {
                if (_explicitGuards.RemoveAll(g => g.Start == pageBase) > 0)
                    _explicitGuardSnap = _explicitGuards.ToArray();
            }
        }

        public bool IsExecutableAddress(ulong address)
        {
            if (_disposed || address < 0x10000UL) return false;
            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;
                nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();
                if (VirtualQueryEx(_handle, (nuint)address, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize) == 0)
                    return false;
                uint baseProt = mbi.Protect & 0xFF;
                return baseProt is PAGE_EXECUTE or PAGE_EXECUTE_READ or PAGE_EXECUTE_READWRITE or PAGE_EXECUTE_WRITECOPY;
            }
            finally
            {
                _handleLock.ExitReadLock();
            }
        }

        public bool Attach(int pid, out string error, bool allowShippingRedirect = false)
        {
            Detach();
            error = string.Empty;

            if (TryDetectAntiCheat(out string acName))
            {
                error = $"Anti-cheat detected ({acName}). ByteTools is for offline single-player games only - close the anti-cheat service/game before attaching.";
                return false;
            }

            try
            {
                int targetPid = allowShippingRedirect ? ResolveShippingSiblingPid(pid) : pid;
                using Process proc = Process.GetProcessById(targetPid);
                nint h = OpenProcess(PROCESS_ALL_MEM, false, targetPid);
                if (h == nint.Zero)
                {
                    int winErr = Marshal.GetLastWin32Error();
                    error = $"OpenProcess failed (Win32 {winErr}). Run ByteTools as Administrator if needed.";
                    return false;
                }

                bool is64 = Environment.Is64BitOperatingSystem;
                if (IsWow64Process(h, out bool isWow64))
                    is64 = Environment.Is64BitOperatingSystem && !isWow64;

                string queriedPath = QueryImagePath(h);

                _handleLock.EnterWriteLock();
                try
                {
                    _handle = h;
                    Pid = targetPid;
                    ProcessName = proc.ProcessName;
                    WindowTitle = proc.MainWindowTitle ?? string.Empty;
                    Is64Bit = is64;
                }
                finally
                {
                    _handleLock.ExitWriteLock();
                }

                RefreshModules();
                RefreshGuardPages();
                ModuleEntry[] mods = _modules;
                ModuleEntry? mainMod = mods.FirstOrDefault(m =>
                    m.Name.Equals(ProcessName + ".exe", StringComparison.OrdinalIgnoreCase)) ?? mods.FirstOrDefault();

                MainModulePath = !string.IsNullOrWhiteSpace(mainMod?.FilePath) ? mainMod.FilePath : queriedPath;
                ExecutableHash = ComputeExecutableHash(MainModulePath);
                return true;
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                error = ex.Message;
                Detach();
                return false;
            }
        }

        public void Detach()
        {
            if (_disposed) return;

            _handleLock.EnterWriteLock();
            try
            {
                if (_handle != nint.Zero)
                {
                    CloseHandle(_handle);
                    _handle = nint.Zero;
                }
                Pid = 0;
                ProcessName = string.Empty;
                WindowTitle = string.Empty;
                MainModulePath = string.Empty;
                ExecutableHash = string.Empty;
                _modules = Array.Empty<ModuleEntry>();
                _guardRanges = Array.Empty<(ulong, ulong)>();
                lock (_guardLock)
                {
                    _explicitGuards.Clear();
                    _explicitGuardSnap = Array.Empty<(ulong, ulong)>();
                }
                Volatile.Write(ref _minModuleAddr, ulong.MaxValue);
                Volatile.Write(ref _maxModuleAddr, 0UL);
            }
            finally
            {
                _handleLock.ExitWriteLock();
            }
        }

        public bool IsAlive() => IsAttached;

        public void RefreshModules()
        {
            int pid = Pid;
            bool is64 = Is64Bit;
            if (pid <= 0) return;

            var list = new List<ModuleEntry>();
            uint flags = is64 ? TH32CS_SNAPMODULE : (TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32);
            nint snap = nint.Zero;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                snap = CreateToolhelp32Snapshot(flags, (uint)pid);
                if (snap != nint.Zero && snap != new nint(-1)) break;
                if (Marshal.GetLastWin32Error() != ERROR_BAD_LENGTH) break;
                Thread.Sleep(15);
            }

            if (snap == nint.Zero || snap == new nint(-1)) return;

            ulong minAddr = ulong.MaxValue;
            ulong maxAddr = 0;

            try
            {
                MODULEENTRY32W entry = new() { dwSize = (uint)Marshal.SizeOf<MODULEENTRY32W>() };
                if (Module32FirstW(snap, ref entry))
                {
                    do
                    {
                        ulong baseAddr = (ulong)entry.modBaseAddr.ToInt64();
                        ulong endAddr = baseAddr + entry.modBaseSize;
                        if (baseAddr < minAddr) minAddr = baseAddr;
                        if (endAddr > maxAddr) maxAddr = endAddr;

                        list.Add(new ModuleEntry
                        {
                            Name = entry.szModule ?? string.Empty,
                            BaseAddress = baseAddr,
                            Size = entry.modBaseSize,
                            FilePath = entry.szExePath ?? string.Empty
                        });
                    }
                    while (Module32NextW(snap, ref entry));
                }
            }
            finally
            {
                CloseHandle(snap);
            }

            if (list.Count > 0)
            {
                _modules = list.ToArray();
                Volatile.Write(ref _minModuleAddr, minAddr);
                Volatile.Write(ref _maxModuleAddr, maxAddr);
            }
        }

        public ModuleEntry? GetModule(string name)
        {
            ModuleEntry[] mods = _modules;
            for (int i = 0; i < mods.Length; i++)
            {
                if (mods[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return mods[i];
            }
            return null;
        }

        public ModuleEntry? FindModuleContaining(ulong address)
        {
            if (address < Volatile.Read(ref _minModuleAddr) || address >= Volatile.Read(ref _maxModuleAddr))
                return null;

            ModuleEntry[] mods = _modules;
            for (int i = 0; i < mods.Length; i++)
            {
                ModuleEntry m = mods[i];
                if (address >= m.BaseAddress && address < m.EndAddress)
                    return m;
            }
            return null;
        }

        public List<MemoryRegion> QueryRegions(
            bool writableOnly,
            bool includeImages = true,
            bool includeMapped = false,
            bool skipUnpaged = false)
        {
            var regions = new List<MemoryRegion>(256);
            if (_disposed) return regions;

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return regions;

                ulong maxAddr = Is64Bit ? 0x00007FFFFFFFFFFFUL : 0x7FFFFFFFUL;
                ulong addr = 0x10000UL;
                nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();
                var guards = new List<(ulong Start, ulong End)>(32);
                bool walkedToEnd = false;

                while (addr < maxAddr)
                {
                    nuint res = VirtualQueryEx(_handle, (nuint)addr, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize);
                    if (res == 0 || mbi.RegionSize == 0) { walkedToEnd = true; break; }

                    bool committed = mbi.State == MEM_COMMIT;
                    if (committed && (mbi.Protect & PAGE_GUARD) != 0)
                        guards.Add((mbi.BaseAddress, mbi.BaseAddress + mbi.RegionSize));
                    bool guarded = (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS)) != 0;
                    uint baseProt = mbi.Protect & 0xFF;

                    bool readable = baseProt == PAGE_READONLY || baseProt == PAGE_READWRITE ||
                                    baseProt == PAGE_WRITECOPY || baseProt == PAGE_EXECUTE_READ ||
                                    baseProt == PAGE_EXECUTE_READWRITE || baseProt == PAGE_EXECUTE_WRITECOPY;

                    bool writable = baseProt == PAGE_READWRITE || baseProt == PAGE_WRITECOPY ||
                                    baseProt == PAGE_EXECUTE_READWRITE || baseProt == PAGE_EXECUTE_WRITECOPY;

                    bool typeOk = mbi.Type == MEM_PRIVATE ||
                                  (includeMapped && mbi.Type == MEM_MAPPED) ||
                                  (includeImages && mbi.Type == MEM_IMAGE);

                    if (committed && !guarded && typeOk && (writableOnly ? writable : readable))
                    {
                        var region = new MemoryRegion
                        {
                            BaseAddress = mbi.BaseAddress,
                            RegionSize = mbi.RegionSize,
                            Protect = mbi.Protect,
                            Type = mbi.Type,
                            State = mbi.State
                        };

                        if (skipUnpaged)
                            AppendResidentSubRegions(_handle, region, regions);
                        else
                            regions.Add(region);
                    }

                    ulong next = mbi.BaseAddress + mbi.RegionSize;
                    if (next <= addr) break;
                    addr = next;
                }

                if (addr >= maxAddr || walkedToEnd)
                    _guardRanges = guards.ToArray();
            }
            finally
            {
                _handleLock.ExitReadLock();
            }

            return regions;
        }

        public void RefreshGuardPages()
        {
            if (_disposed) return;
            var guards = new List<(ulong Start, ulong End)>(32);

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return;
                ulong maxAddr = Is64Bit ? 0x00007FFFFFFFFFFFUL : 0x7FFFFFFFUL;
                ulong addr = 0x10000UL;
                nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();

                while (addr < maxAddr)
                {
                    nuint res = VirtualQueryEx(_handle, (nuint)addr, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize);
                    if (res == 0 || mbi.RegionSize == 0) break;

                    if (mbi.State == MEM_COMMIT && (mbi.Protect & PAGE_GUARD) != 0)
                        guards.Add((mbi.BaseAddress, mbi.BaseAddress + mbi.RegionSize));

                    ulong next = mbi.BaseAddress + mbi.RegionSize;
                    if (next <= addr) break;
                    addr = next;
                }
            }
            finally
            {
                _handleLock.ExitReadLock();
            }

            _guardRanges = guards.ToArray();
        }

        private ulong ClampLengthBeforeGuard(ulong address, ulong length)
        {
            if (length == 0) return 0;
            ulong safeLen = length;
            ulong end = unchecked(address + length);
            if (end < address) end = ulong.MaxValue;

            var guards = _guardRanges;
            if (guards.Length > 0)
            {
                int lo = 0, hi = guards.Length - 1, first = guards.Length;
                while (lo <= hi)
                {
                    int mid = lo + ((hi - lo) >> 1);
                    if (guards[mid].End > address) { first = mid; hi = mid - 1; }
                    else lo = mid + 1;
                }

                if (first < guards.Length && guards[first].Start < end)
                {
                    if (guards[first].Start <= address) return 0;
                    safeLen = Math.Min(safeLen, guards[first].Start - address);
                    end = address + safeLen;
                }
            }

            var explicitGuards = _explicitGuardSnap;
            for (int i = 0; i < explicitGuards.Length; i++)
            {
                var (gStart, gEnd) = explicitGuards[i];
                if (gEnd <= address || gStart >= end) continue;
                if (gStart <= address) return 0;
                safeLen = Math.Min(safeLen, gStart - address);
                end = address + safeLen;
            }

            return safeLen;
        }

        private static void AppendResidentSubRegions(nint hProcess, MemoryRegion region, List<MemoryRegion> output)
        {
            const ulong pageSize = 0x1000UL;
            const int batchPages = 4096;
            ulong totalPages = (region.RegionSize + pageSize - 1UL) / pageSize;
            if (totalPages == 0) return;

            var batch = new PSAPI_WORKING_SET_EX_INFORMATION[(int)Math.Min(totalPages, (ulong)batchPages)];
            int entryBytes = Marshal.SizeOf<PSAPI_WORKING_SET_EX_INFORMATION>();

            ulong runStart = 0;
            ulong runLen = 0;
            ulong pageIndex = 0;

            while (pageIndex < totalPages)
            {
                int count = (int)Math.Min((ulong)batch.Length, totalPages - pageIndex);
                for (int i = 0; i < count; i++)
                {
                    batch[i].VirtualAddress = (nuint)(region.BaseAddress + ((pageIndex + (ulong)i) * pageSize));
                    batch[i].VirtualAttributes = 0;
                }

                if (!K32QueryWorkingSetEx(hProcess, batch, (uint)(count * entryBytes)))
                {
                    output.Add(region);
                    return;
                }

                for (int i = 0; i < count; i++)
                {
                    bool isResident = (batch[i].VirtualAttributes & 1) != 0;
                    ulong pageAddr = region.BaseAddress + ((pageIndex + (ulong)i) * pageSize);
                    ulong thisPageLen = Math.Min(pageSize, (region.BaseAddress + region.RegionSize) - pageAddr);

                    if (isResident)
                    {
                        if (runLen == 0)
                        {
                            runStart = pageAddr;
                            runLen = thisPageLen;
                        }
                        else
                        {
                            runLen += thisPageLen;
                        }
                    }
                    else if (runLen > 0)
                    {
                        output.Add(new MemoryRegion
                        {
                            BaseAddress = runStart,
                            RegionSize = runLen,
                            Protect = region.Protect,
                            Type = region.Type,
                            State = region.State
                        });
                        runLen = 0;
                    }
                }

                pageIndex += (ulong)count;
            }

            if (runLen > 0)
            {
                output.Add(new MemoryRegion
                {
                    BaseAddress = runStart,
                    RegionSize = runLen,
                    Protect = region.Protect,
                    Type = region.Type,
                    State = region.State
                });
            }
        }

        private bool IsSafeReadableRange(ulong address, int length)
        {
            ulong cur = address;
            ulong end = address + (ulong)length;
            nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();

            while (cur < end)
            {
                nuint res = VirtualQueryEx(_handle, (nuint)cur, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize);
                if (res == 0 || mbi.RegionSize == 0) return false;
                if (mbi.State != MEM_COMMIT) return false;
                if ((mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS)) != 0) return false;

                uint baseProt = mbi.Protect & 0xFF;
                bool readable = baseProt == PAGE_READONLY || baseProt == PAGE_READWRITE ||
                                baseProt == PAGE_WRITECOPY || baseProt == PAGE_EXECUTE_READ ||
                                baseProt == PAGE_EXECUTE_READWRITE || baseProt == PAGE_EXECUTE_WRITECOPY;
                if (!readable) return false;

                ulong regionEnd = mbi.BaseAddress + mbi.RegionSize;
                if (regionEnd <= cur) return false;
                cur = regionEnd;
            }

            return true;
        }

        public bool ReadBytes(ulong address, byte[] buffer, int length, out int bytesRead)
        {
            bytesRead = 0;
            if (_disposed || address < 0x10000UL || length <= 0 || length > buffer.Length) return false;

            ulong safeLen = ClampLengthBeforeGuard(address, (ulong)length);
            if (safeLen == 0) return false;
            int toRead = (int)safeLen;

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;
                ReadProcessMemory(_handle, (nuint)address, buffer, (nuint)toRead, out nuint read);
                bytesRead = (int)read;
                return bytesRead > 0;
            }
            finally
            {
                _handleLock.ExitReadLock();
            }
        }

        public bool ReadBytesUnchecked(ulong address, byte[] buffer, int length, out int bytesRead)
        {
            bytesRead = 0;
            if (_disposed || address < 0x10000UL || length <= 0 || length > buffer.Length) return false;

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;
                ReadProcessMemory(_handle, (nuint)address, buffer, (nuint)length, out nuint read);
                bytesRead = (int)read;
                return bytesRead > 0;
            }
            finally
            {
                _handleLock.ExitReadLock();
            }
        }

        public byte[]? ReadBytesExact(ulong address, int length)
        {
            byte[] buf = new byte[length];
            if (!ReadBytes(address, buf, length, out int read) || read < length) return null;
            return buf;
        }

        public bool WriteBytes(ulong address, byte[] data)
        {
            if (_disposed || address < 0x10000UL || data.Length == 0) return false;

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;
                return WriteProcessMemory(_handle, (nuint)address, data, (nuint)data.Length, out nuint written) &&
                       (int)written == data.Length;
            }
            finally
            {
                _handleLock.ExitReadLock();
            }
        }

        public bool WriteProtectedBytes(ulong address, byte[] data)
        {
            if (_disposed || address < 0x10000UL || data.Length == 0) return false;
            if (unchecked(address + (ulong)data.Length) < address) return false;

            var segments = new List<(ulong Base, ulong Size, uint OldProt)>(2);
            bool anyExecutable = false;

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;

                ulong cur = address;
                ulong end = address + (ulong)data.Length;
                nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION64>();

                while (cur < end)
                {
                    if (VirtualQueryEx(_handle, (nuint)cur, out MEMORY_BASIC_INFORMATION64 mbi, mbiSize) == 0 || mbi.RegionSize == 0)
                        return false;
                    uint baseProt = mbi.Protect & 0xFF;
                    if (baseProt is PAGE_EXECUTE or PAGE_EXECUTE_READ or PAGE_EXECUTE_READWRITE or PAGE_EXECUTE_WRITECOPY)
                        anyExecutable = true;
                    ulong segEnd = Math.Min(end, mbi.BaseAddress + mbi.RegionSize);
                    segments.Add((cur, segEnd - cur, mbi.Protect));
                    cur = segEnd;
                }
            }
            finally
            {
                _handleLock.ExitReadLock();
            }

            if (anyExecutable && SafeCodePatcher is not null)
                return SafeCodePatcher(address, data);

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;

                uint tempProt = anyExecutable ? PAGE_EXECUTE_READWRITE : PAGE_READWRITE;
                var changed = new List<(ulong Base, ulong Size, uint OldProt)>(segments.Count);

                try
                {
                    for (int i = 0; i < segments.Count; i++)
                    {
                        var seg = segments[i];
                        if (!VirtualProtectEx(_handle, (nuint)seg.Base, (nuint)seg.Size, tempProt, out uint oldProt))
                            return false;
                        changed.Add((seg.Base, seg.Size, oldProt));
                    }

                    bool ok = WriteProcessMemory(_handle, (nuint)address, data, (nuint)data.Length, out nuint written) &&
                              (int)written == data.Length;
                    if (ok && anyExecutable)
                        FlushInstructionCache(_handle, (nuint)address, (nuint)data.Length);
                    return ok;
                }
                finally
                {
                    for (int i = changed.Count - 1; i >= 0; i--)
                        VirtualProtectEx(_handle, (nuint)changed[i].Base, (nuint)changed[i].Size, changed[i].OldProt, out _);
                }
            }
            finally
            {
                _handleLock.ExitReadLock();
            }
        }

        public bool ReadPointer(ulong address, out ulong pointer)
        {
            pointer = 0;
            int sz = PointerSize;
            if (_disposed || address < 0x10000UL || ClampLengthBeforeGuard(address, (ulong)sz) < (ulong)sz)
                return false;

            _handleLock.EnterReadLock();
            try
            {
                if (_handle == nint.Zero) return false;

                if (Is64Bit)
                {
                    return ReadProcessMemory(_handle, (nuint)address, out pointer, 8, out nuint read) && read == 8;
                }

                if (ReadProcessMemory(_handle, (nuint)address, out uint ptr32, 4, out nuint read32) && read32 == 4)
                {
                    pointer = ptr32;
                    return true;
                }
                return false;
            }
            finally
            {
                _handleLock.ExitReadLock();
            }
        }

        public bool ReadValue(ulong address, ScanValueType type, out double value, out byte[] raw)
        {
            value = 0;
            raw = Array.Empty<byte>();
            int sz = ValueCodec.GetByteSize(type);
            byte[]? data = ReadBytesExact(address, sz);
            if (data is null) return false;
            raw = data;
            return ValueCodec.TryDecodeToDouble(type, data, out value);
        }

        public bool WriteValue(ulong address, ScanValueType type, string textValue)
        {
            if (!ValueCodec.TryEncode(type, textValue, out byte[] bytes)) return false;
            return WriteBytes(address, bytes);
        }

        public bool WriteNumber(ulong address, ScanValueType type, double numValue)
        {
            if (!ValueCodec.TryEncodeNumber(type, numValue, out byte[] bytes)) return false;
            return WriteBytes(address, bytes);
        }

        public bool ReadBit(ulong address, byte bitMask, out bool value)
        {
            value = false;
            if (bitMask == 0 || address < 0x10000UL) return false;

            byte[]? raw = ReadBytesExact(address, 1);
            if (raw is null) return false;

            value = (raw[0] & bitMask) != 0;
            return true;
        }

        public bool WriteBit(ulong address, byte bitMask, bool value)
        {
            if (bitMask == 0 || address < 0x10000UL) return false;

            byte[]? raw = ReadBytesExact(address, 1);
            if (raw is null) return false;

            byte updated = value
                ? (byte)(raw[0] | bitMask)
                : (byte)(raw[0] & ~bitMask);

            return WriteBytes(address, new[] { updated });
        }

        public bool ResolvePointerChain(PointerChain chain, out ulong resolved)
        {
            resolved = 0;
            if (!HasHandle) return false;

            ulong current;
            if (!string.IsNullOrWhiteSpace(chain.AnchorKey))
            {
                ulong anchorBase = AnchorResolver?.Invoke(chain.AnchorKey) ?? 0UL;
                if (anchorBase < 0x10000UL) return false;
                current = unchecked(anchorBase + chain.BaseOffset);
            }
            else
            {
                ModuleEntry? mod = GetModule(chain.ModuleName);
                if (mod is null)
                {
                    RefreshModules();
                    mod = GetModule(chain.ModuleName);
                    if (mod is null) return false;
                }
                current = mod.BaseAddress + chain.BaseOffset;
            }

            for (int i = 0; i < chain.Offsets.Length; i++)
            {
                if (!ReadPointer(current, out ulong nextPtr) || !IsValidUserAddress(nextPtr))
                    return false;

                long shifted = unchecked((long)nextPtr + chain.Offsets[i]);
                if (shifted <= 0x10000L) return false;
                current = (ulong)shifted;
            }

            resolved = current;
            chain.ResolvedAddress = current;
            return true;
        }

        private static int ResolveShippingSiblingPid(int pid)
        {
            try
            {
                using Process selected = Process.GetProcessById(pid);
                string name = selected.ProcessName;
                if (name.Contains("-Shipping", StringComparison.OrdinalIgnoreCase)) return pid;

                string[] shippingNames = { name + "-Win64-Shipping", name + "-WinGDK-Shipping" };
                foreach (Process p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id == pid) continue;
                        for (int i = 0; i < shippingNames.Length; i++)
                        {
                            if (p.ProcessName.Equals(shippingNames[i], StringComparison.OrdinalIgnoreCase))
                                return p.Id;
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }

            return pid;
        }

        private static string QueryImagePath(nint hProcess)
        {
            char[] buf = new char[1024];
            uint len = (uint)buf.Length;
            return QueryFullProcessImageNameW(hProcess, 0, buf, ref len) && len > 0
                ? new string(buf, 0, (int)len)
                : string.Empty;
        }

        private static string ComputeExecutableHash(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return string.Empty;
            try
            {
                using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                byte[] sample = new byte[(int)Math.Min(fs.Length, 1024 * 1024)];
                int read = fs.Read(sample, 0, sample.Length);
                byte[] hash = SHA256.HashData(sample.AsSpan(0, read));
                return Convert.ToHexString(hash)[..16];
            }
            catch
            {
                return string.Empty;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            Detach();
            _disposed = true;
            _handleLock.Dispose();
        }
    }
}