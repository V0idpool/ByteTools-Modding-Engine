// Opt-in Vectored Exception Handler agent for ByteTools.
// Registers a temporary in-process VEH handler, sets DR0 watchpoints on target threads,
// streams hit packets over \\.\pipe\ByteToolsVeh_<pid>, and unloads cleanly on stop.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <tlhelp32.h>
#include <cstdint>
#include <cstdio>
#include <atomic>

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

static constexpr uint32_t VEH_MAGIC = 0x48455642u;
static constexpr uint32_t RING_SIZE = 256;
static constexpr uint32_t RING_MASK = RING_SIZE - 1;

static HMODULE g_hModule = nullptr;
static DWORD g_workerTid = 0;
static PVOID g_vehHandle = nullptr;
static std::atomic<bool> g_watching{ false };

static VehHitPacket g_ring[RING_SIZE];
static std::atomic<uint32_t> g_writeIdx{ 0 };
static std::atomic<uint32_t> g_readIdx{ 0 };

static LONG CALLBACK ByteToolsVehHandler(PEXCEPTION_POINTERS ep) {
    if (!g_watching.load(std::memory_order_acquire) || !ep || !ep->ExceptionRecord || !ep->ContextRecord)
        return EXCEPTION_CONTINUE_SEARCH;

    if (ep->ExceptionRecord->ExceptionCode != EXCEPTION_SINGLE_STEP)
        return EXCEPTION_CONTINUE_SEARCH;

    PCONTEXT ctx = ep->ContextRecord;
    if ((ctx->Dr6 & 1) == 0)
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

    uint32_t w = g_writeIdx.load(std::memory_order_relaxed);
    uint32_t r = g_readIdx.load(std::memory_order_acquire);
    if ((w - r) < RING_SIZE) {
        g_ring[w & RING_MASK] = pkt;
        g_writeIdx.store(w + 1, std::memory_order_release);
    }

    ctx->Dr6 = 0;
    ctx->EFlags |= 0x00010000u;
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void SetDr0OnAllThreads(bool enable, uint64_t address, uint32_t size, uint32_t mode) {
    DWORD pid = GetCurrentProcessId();
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (snap == INVALID_HANDLE_VALUE) return;

    THREADENTRY32 te{};
    te.dwSize = sizeof(te);
    if (Thread32First(snap, &te)) {
        do {
            if (te.th32OwnerProcessID != pid || te.th32ThreadID == g_workerTid)
                continue;

            HANDLE hThread = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT, FALSE, te.th32ThreadID);
            if (!hThread) continue;

            if (SuspendThread(hThread) != (DWORD)-1) {
                CONTEXT ctx{};
                ctx.ContextFlags = CONTEXT_DEBUG_REGISTERS;
                if (GetThreadContext(hThread, &ctx)) {
                    ctx.Dr7 &= ~(static_cast<DWORD_PTR>(0x3) | (static_cast<DWORD_PTR>(0xF) << 16));
                    ctx.Dr6 = 0;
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
                    }
                    else {
                        ctx.Dr0 = 0;
                    }
                    SetThreadContext(hThread, &ctx);
                }
                ResumeThread(hThread);
            }
            CloseHandle(hThread);
        } while (Thread32Next(snap, &te));
    }

    CloseHandle(snap);
}

static bool ReadExact(HANDLE hPipe, void* dst, DWORD len) {
    uint8_t* p = static_cast<uint8_t*>(dst);
    DWORD got = 0;
    while (got < len) {
        DWORD n = 0;
        if (!ReadFile(hPipe, p + got, len - got, &n, nullptr) || n == 0)
            return false;
        got += n;
    }
    return true;
}

static DWORD WINAPI AgentThread(LPVOID) {
    g_workerTid = GetCurrentThreadId();

    wchar_t pipeName[128];
    swprintf_s(pipeName, L"\\\\.\\pipe\\ByteToolsVeh_%lu", GetCurrentProcessId());

    HANDLE hPipe = INVALID_HANDLE_VALUE;
    for (int tries = 0; tries < 25; ++tries) {
        hPipe = CreateFileW(pipeName, GENERIC_READ | GENERIC_WRITE, 0, nullptr, OPEN_EXISTING, 0, nullptr);
        if (hPipe != INVALID_HANDLE_VALUE) break;
        Sleep(100);
    }

    if (hPipe == INVALID_HANDLE_VALUE) {
        FreeLibraryAndExitThread(g_hModule, 0);
        return 0;
    }

    VehCommandPacket cmd{};
    if (!ReadExact(hPipe, &cmd, sizeof(cmd)) || cmd.Cmd != 1) {
        CloseHandle(hPipe);
        FreeLibraryAndExitThread(g_hModule, 0);
        return 0;
    }

    g_vehHandle = AddVectoredExceptionHandler(1, ByteToolsVehHandler);
    g_watching.store(true, std::memory_order_release);
    SetDr0OnAllThreads(true, cmd.TargetAddress, cmd.WatchSize, cmd.WatchMode);

    while (true) {
        uint32_t r = g_readIdx.load(std::memory_order_relaxed);
        uint32_t w = g_writeIdx.load(std::memory_order_acquire);
        bool wroteAny = false;

        while (r != w) {
            VehHitPacket pkt = g_ring[r & RING_MASK];
            DWORD written = 0;
            if (!WriteFile(hPipe, &pkt, sizeof(pkt), &written, nullptr) || written != sizeof(pkt)) {
                goto cleanup;
            }
            ++r;
            g_readIdx.store(r, std::memory_order_release);
            wroteAny = true;
        }

        DWORD avail = 0;
        if (!PeekNamedPipe(hPipe, nullptr, 0, nullptr, &avail, nullptr)) {
            break;
        }
        if (avail >= sizeof(VehCommandPacket)) {
            VehCommandPacket nextCmd{};
            if (!ReadExact(hPipe, &nextCmd, sizeof(nextCmd)) || nextCmd.Cmd == 2)
                break;
        }

        if (!wroteAny) Sleep(8);
    }

cleanup:
    g_watching.store(false, std::memory_order_release);
    SetDr0OnAllThreads(false, 0, 0, 0);
    Sleep(20);

    if (g_vehHandle) {
        RemoveVectoredExceptionHandler(g_vehHandle);
        g_vehHandle = nullptr;
    }

    CloseHandle(hPipe);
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