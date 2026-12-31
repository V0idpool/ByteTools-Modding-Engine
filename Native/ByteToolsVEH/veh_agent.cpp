// Opt-in Vectored Exception Handler agent for ByteTools.
// Registers a temporary in-process VEH handler, sets DR0 watchpoints on target threads,
// streams hit packets over \\.\pipe\ByteToolsVeh_<pid>, and unloads cleanly on stop.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <tlhelp32.h>
#include <algorithm>
#include <atomic>
#include <cstdint>
#include <cstdio>
#include <vector>

#pragma pack(push, 1)
struct VehCommandPacket {
    uint32_t Cmd;           // 1 = StartWatch, 2 = StopAndUnload
    uint32_t WatchSize;     // 1, 2, 4, 8
    uint32_t WatchMode;     // 0 = WritesOnly, 1 = ReadsAndWrites
    uint32_t Reserved;
    uint64_t TargetAddress;
};

struct VehHitPacket {
    uint32_t Magic;         // 0x48455642 ("BVEH")
    uint32_t Is64Bit;       // 1 = x64, 0 = x86
    uint64_t Rip;
    uint64_t Rsp;
    uint64_t Regs[16];      // RAX,RCX,RDX,RBX,RSP,RBP,RSI,RDI,R8..R15
};
#pragma pack(pop)

struct RingSlot {
    std::atomic<uint32_t> Seq;
    VehHitPacket Packet;
};

static constexpr uint32_t VEH_MAGIC = 0x48455642u;
static constexpr uint32_t RING_SIZE = 256;
static constexpr uint32_t RING_MASK = RING_SIZE - 1;
static constexpr DWORD PIPE_IO_TIMEOUT_MS = 1500;

static HMODULE g_hModule = nullptr;
static DWORD g_workerTid = 0;
static PVOID g_vehHandle = nullptr;
static std::atomic<bool> g_watching{ false };
static std::atomic<int> g_inFlight{ 0 };

static RingSlot g_ring[RING_SIZE];
static std::atomic<uint32_t> g_enqueuePos{ 0 };
static uint32_t g_dequeuePos = 0;

static void InitRing() {
    for (uint32_t i = 0; i < RING_SIZE; ++i)
        g_ring[i].Seq.store(i, std::memory_order_relaxed);
    g_enqueuePos.store(0, std::memory_order_relaxed);
    g_dequeuePos = 0;
}

static void TryEnqueue(const VehHitPacket& pkt) {
    uint32_t pos = g_enqueuePos.load(std::memory_order_relaxed);
    for (int tries = 0; tries < 4; ++tries) {
        RingSlot& slot = g_ring[pos & RING_MASK];
        uint32_t seq = slot.Seq.load(std::memory_order_acquire);
        int32_t diff = static_cast<int32_t>(seq - pos);
        if (diff == 0) {
            if (g_enqueuePos.compare_exchange_weak(pos, pos + 1, std::memory_order_relaxed)) {
                slot.Packet = pkt;
                slot.Seq.store(pos + 1, std::memory_order_release);
                return;
            }
        } else if (diff < 0) {
            return;
        } else {
            pos = g_enqueuePos.load(std::memory_order_relaxed);
        }
    }
}

static bool TryDequeue(VehHitPacket& out) {
    RingSlot& slot = g_ring[g_dequeuePos & RING_MASK];
    uint32_t seq = slot.Seq.load(std::memory_order_acquire);
    int32_t diff = static_cast<int32_t>(seq - (g_dequeuePos + 1));
    if (diff == 0) {
        out = slot.Packet;
        slot.Seq.store(g_dequeuePos + RING_SIZE, std::memory_order_release);
        ++g_dequeuePos;
        return true;
    }
    return false;
}

struct InFlightGuard {
    InFlightGuard() { g_inFlight.fetch_add(1, std::memory_order_acq_rel); }
    ~InFlightGuard() { g_inFlight.fetch_sub(1, std::memory_order_release); }
};

static LONG CALLBACK ByteToolsVehHandler(PEXCEPTION_POINTERS ep) {
    InFlightGuard guard;

    if (!g_watching.load(std::memory_order_acquire) || !ep || !ep->ExceptionRecord || !ep->ContextRecord)
        return EXCEPTION_CONTINUE_SEARCH;

    if (ep->ExceptionRecord->ExceptionCode != EXCEPTION_SINGLE_STEP)
        return EXCEPTION_CONTINUE_SEARCH;

    PCONTEXT ctx = ep->ContextRecord;
    if ((ctx->Dr6 & static_cast<DWORD_PTR>(1)) == 0)
        return EXCEPTION_CONTINUE_SEARCH;

    VehHitPacket pkt{};
    pkt.Magic = VEH_MAGIC;

#ifdef _WIN64
    pkt.Is64Bit = 1;
    pkt.Rip = ctx->Rip;
    pkt.Rsp = ctx->Rsp;
    pkt.Regs[0] = ctx->Rax; pkt.Regs[1] = ctx->Rcx; pkt.Regs[2] = ctx->Rdx; pkt.Regs[3] = ctx->Rbx;
    pkt.Regs[4] = ctx->Rsp; pkt.Regs[5] = ctx->Rbp; pkt.Regs[6] = ctx->Rsi; pkt.Regs[7] = ctx->Rdi;
    pkt.Regs[8] = ctx->R8;  pkt.Regs[9] = ctx->R9;  pkt.Regs[10] = ctx->R10; pkt.Regs[11] = ctx->R11;
    pkt.Regs[12] = ctx->R12; pkt.Regs[13] = ctx->R13; pkt.Regs[14] = ctx->R14; pkt.Regs[15] = ctx->R15;
#else
    pkt.Is64Bit = 0;
    pkt.Rip = ctx->Eip;
    pkt.Rsp = ctx->Esp;
    pkt.Regs[0] = ctx->Eax; pkt.Regs[1] = ctx->Ecx; pkt.Regs[2] = ctx->Edx; pkt.Regs[3] = ctx->Ebx;
    pkt.Regs[4] = ctx->Esp; pkt.Regs[5] = ctx->Ebp; pkt.Regs[6] = ctx->Esi; pkt.Regs[7] = ctx->Edi;
#endif

    TryEnqueue(pkt);

    ctx->Dr6 &= ~static_cast<DWORD_PTR>(1);
    ctx->EFlags |= 0x00010000u;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static bool ApplyDr0ToThread(DWORD tid, bool enable, uint64_t address, uint32_t size, uint32_t mode) {
    HANDLE hThread = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT, FALSE, tid);
    if (!hThread) return false;

    bool ok = false;
    if (SuspendThread(hThread) != (DWORD)-1) {
        CONTEXT ctx{};
        ctx.ContextFlags = CONTEXT_DEBUG_REGISTERS;
        if (GetThreadContext(hThread, &ctx)) {
            ctx.Dr7 &= ~(static_cast<DWORD_PTR>(0x3) | (static_cast<DWORD_PTR>(0xF) << 16));
            ctx.Dr6 &= ~static_cast<DWORD_PTR>(1);
            if (enable) {
                DWORD_PTR rwBits = (mode == 0) ? 1 : 3;
                DWORD_PTR lenBits = 0;
                if (size == 2) lenBits = 1;
                else if (size == 4) lenBits = 3;
#ifdef _WIN64
                else if (size == 8) lenBits = 2;
#else
                else if (size == 8) lenBits = 3;
#endif
                ctx.Dr0 = static_cast<DWORD_PTR>(address);
                ctx.Dr7 |= static_cast<DWORD_PTR>(1) | (rwBits << 16) | (lenBits << 18);
            } else {
                ctx.Dr0 = 0;
            }
            ok = SetThreadContext(hThread, &ctx) != FALSE;
        }
        ResumeThread(hThread);
    }
    CloseHandle(hThread);
    return ok;
}

static void SetDr0OnAllThreads(bool enable, uint64_t address, uint32_t size, uint32_t mode, std::vector<DWORD>* armedTids) {
    DWORD pid = GetCurrentProcessId();
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (snap == INVALID_HANDLE_VALUE) return;

    std::vector<DWORD> liveTids;
    THREADENTRY32 te{};
    te.dwSize = sizeof(te);
    if (Thread32First(snap, &te)) {
        do {
            if (te.th32OwnerProcessID != pid || te.th32ThreadID == g_workerTid)
                continue;

            DWORD tid = te.th32ThreadID;
            liveTids.push_back(tid);

            if (enable && armedTids && std::find(armedTids->begin(), armedTids->end(), tid) != armedTids->end())
                continue;

            if (ApplyDr0ToThread(tid, enable, address, size, mode) && enable && armedTids)
                armedTids->push_back(tid);
        } while (Thread32Next(snap, &te));
    }
    CloseHandle(snap);

    if (enable && armedTids) {
        armedTids->erase(
            std::remove_if(armedTids->begin(), armedTids->end(),
                [&liveTids](DWORD id) {
                    return std::find(liveTids.begin(), liveTids.end(), id) == liveTids.end();
                }),
            armedTids->end());
    }
}

static bool GetOwnImageBounds(HMODULE mod, uintptr_t& start, uintptr_t& end) {
    start = reinterpret_cast<uintptr_t>(mod);
    auto* dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(mod);
    if (!dos || dos->e_magic != IMAGE_DOS_SIGNATURE) return false;
    auto* nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(start + dos->e_lfanew);
    if (!nt || nt->Signature != IMAGE_NT_SIGNATURE) return false;
    end = start + nt->OptionalHeader.SizeOfImage;
    return end > start;
}

static bool AnyOtherThreadInImage(uintptr_t imgStart, uintptr_t imgEnd) {
    DWORD pid = GetCurrentProcessId();
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (snap == INVALID_HANDLE_VALUE) return true;

    bool inside = false;
    THREADENTRY32 te{};
    te.dwSize = sizeof(te);
    if (Thread32First(snap, &te)) {
        do {
            if (te.th32OwnerProcessID != pid || te.th32ThreadID == g_workerTid)
                continue;

            HANDLE hThread = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT, FALSE, te.th32ThreadID);
            if (!hThread) continue;

            if (SuspendThread(hThread) != (DWORD)-1) {
                CONTEXT ctx{};
                ctx.ContextFlags = CONTEXT_CONTROL;
                if (GetThreadContext(hThread, &ctx)) {
#ifdef _WIN64
                    uintptr_t ip = static_cast<uintptr_t>(ctx.Rip);
#else
                    uintptr_t ip = static_cast<uintptr_t>(ctx.Eip);
#endif
                    if (ip >= imgStart && ip < imgEnd) inside = true;
                }
                ResumeThread(hThread);
            }
            CloseHandle(hThread);
            if (inside) break;
        } while (Thread32Next(snap, &te));
    }
    CloseHandle(snap);
    return inside;
}

static bool TryReadAll(HANDLE hPipe, HANDLE hEvent, void* dst, DWORD len, DWORD timeoutMs) {
    uint8_t* p = static_cast<uint8_t*>(dst);
    DWORD got = 0;
    ULONGLONG deadline = GetTickCount64() + timeoutMs;

    while (got < len) {
        ULONGLONG now = GetTickCount64();
        if (now >= deadline) return false;

        ResetEvent(hEvent);
        OVERLAPPED ov{};
        ov.hEvent = hEvent;
        DWORD n = 0;

        if (!ReadFile(hPipe, p + got, len - got, &n, &ov)) {
            if (GetLastError() != ERROR_IO_PENDING) return false;
            DWORD wr = WaitForSingleObject(hEvent, static_cast<DWORD>(deadline - now));
            if (wr != WAIT_OBJECT_0) {
                CancelIoEx(hPipe, &ov);
                GetOverlappedResult(hPipe, &ov, &n, TRUE);
                return false;
            }
            if (!GetOverlappedResult(hPipe, &ov, &n, FALSE)) return false;
        }
        if (n == 0) return false;
        got += n;
    }
    return true;
}

static bool TryWriteAll(HANDLE hPipe, HANDLE hEvent, const void* src, DWORD len, DWORD timeoutMs) {
    const uint8_t* p = static_cast<const uint8_t*>(src);
    DWORD sent = 0;
    ULONGLONG deadline = GetTickCount64() + timeoutMs;

    while (sent < len) {
        ULONGLONG now = GetTickCount64();
        if (now >= deadline) return false;

        ResetEvent(hEvent);
        OVERLAPPED ov{};
        ov.hEvent = hEvent;
        DWORD n = 0;

        if (!WriteFile(hPipe, p + sent, len - sent, &n, &ov)) {
            if (GetLastError() != ERROR_IO_PENDING) return false;
            DWORD wr = WaitForSingleObject(hEvent, static_cast<DWORD>(deadline - now));
            if (wr != WAIT_OBJECT_0) {
                CancelIoEx(hPipe, &ov);
                GetOverlappedResult(hPipe, &ov, &n, TRUE);
                return false;
            }
            if (!GetOverlappedResult(hPipe, &ov, &n, FALSE)) return false;
        }
        if (n == 0) return false;
        sent += n;
    }
    return true;
}

static DWORD WINAPI AgentThread(LPVOID) {
    g_workerTid = GetCurrentThreadId();
    InitRing();

    wchar_t pipeName[128];
    swprintf_s(pipeName, L"\\\\.\\pipe\\ByteToolsVeh_%lu", GetCurrentProcessId());

    HANDLE hPipe = INVALID_HANDLE_VALUE;
    for (int tries = 0; tries < 25; ++tries) {
        hPipe = CreateFileW(
            pipeName,
            GENERIC_READ | GENERIC_WRITE,
            0,
            nullptr,
            OPEN_EXISTING,
            FILE_FLAG_OVERLAPPED,
            nullptr);
        if (hPipe != INVALID_HANDLE_VALUE) break;
        Sleep(100);
    }

    if (hPipe == INVALID_HANDLE_VALUE) {
        FreeLibraryAndExitThread(g_hModule, 0);
        return 0;
    }

    HANDLE hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    if (!hEvent) {
        CloseHandle(hPipe);
        FreeLibraryAndExitThread(g_hModule, 0);
        return 0;
    }

    VehCommandPacket cmd{};
    if (!TryReadAll(hPipe, hEvent, &cmd, sizeof(cmd), 3000) || cmd.Cmd != 1) {
        CloseHandle(hEvent);
        CloseHandle(hPipe);
        FreeLibraryAndExitThread(g_hModule, 0);
        return 0;
    }

    std::vector<DWORD> armedTids;
    armedTids.reserve(128);

    g_vehHandle = AddVectoredExceptionHandler(1, ByteToolsVehHandler);
    if (!g_vehHandle) {
        CloseHandle(hEvent);
        CloseHandle(hPipe);
        FreeLibraryAndExitThread(g_hModule, 0);
        return 0;
    }

    g_watching.store(true, std::memory_order_release);
    SetDr0OnAllThreads(true, cmd.TargetAddress, cmd.WatchSize, cmd.WatchMode, &armedTids);
    ULONGLONG lastRearmTick = GetTickCount64();

    while (true) {
        VehHitPacket pkt{};
        bool wroteAny = false;

        while (TryDequeue(pkt)) {
            if (!TryWriteAll(hPipe, hEvent, &pkt, sizeof(pkt), PIPE_IO_TIMEOUT_MS))
                goto cleanup;
            wroteAny = true;
        }

        DWORD avail = 0;
        if (!PeekNamedPipe(hPipe, nullptr, 0, nullptr, &avail, nullptr))
            break;

        if (avail >= sizeof(VehCommandPacket)) {
            VehCommandPacket nextCmd{};
            if (!TryReadAll(hPipe, hEvent, &nextCmd, sizeof(nextCmd), PIPE_IO_TIMEOUT_MS) || nextCmd.Cmd == 2)
                break;
        }

        ULONGLONG now = GetTickCount64();
        if (now - lastRearmTick >= 300) {
            lastRearmTick = now;
            SetDr0OnAllThreads(true, cmd.TargetAddress, cmd.WatchSize, cmd.WatchMode, &armedTids);
        }

        if (!wroteAny) Sleep(8);
    }

cleanup:
    g_watching.store(false, std::memory_order_release);
    SetDr0OnAllThreads(false, 0, 0, 0, nullptr);

    if (g_vehHandle) {
        RemoveVectoredExceptionHandler(g_vehHandle);
        g_vehHandle = nullptr;
    }

    CloseHandle(hEvent);
    CloseHandle(hPipe);

    ULONGLONG drainDeadline = GetTickCount64() + 2000;
    while (g_inFlight.load(std::memory_order_acquire) > 0 && GetTickCount64() < drainDeadline)
        Sleep(2);

    bool safeToUnload = (g_inFlight.load(std::memory_order_acquire) == 0);
    uintptr_t imgStart = 0, imgEnd = 0;
    if (safeToUnload && GetOwnImageBounds(g_hModule, imgStart, imgEnd)) {
        safeToUnload = false;
        for (int attempt = 0; attempt < 15; ++attempt) {
            if (!AnyOtherThreadInImage(imgStart, imgEnd)) {
                safeToUnload = true;
                break;
            }
            Sleep(10);
        }
    }

    if (safeToUnload)
        FreeLibraryAndExitThread(g_hModule, 0);

    return 0;
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        g_hModule = hModule;
        DisableThreadLibraryCalls(hModule);
        HANDLE hThread = CreateThread(nullptr, 0, AgentThread, nullptr, 0, nullptr);
        if (hThread) CloseHandle(hThread);
    }
    return TRUE;
}
