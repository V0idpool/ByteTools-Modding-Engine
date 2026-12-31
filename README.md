# ByteTools | Modding Engine

![Version](https://img.shields.io/badge/version-2.0.0.0-E03646) ![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20x86-lightgrey) ![License](https://img.shields.io/badge/License-GPLv3-blue)

<p align="center">
   <img width="2500" height="620" alt="bytetools bannerv3" src="https://github.com/user-attachments/assets/d89d94dc-bf55-4c00-b97d-0147c2a0e6af" />
</p>

**ByteTools | Modding Engine** is a free, open-source Windows modding and reverse-engineering tool for inspecting, debugging, and editing single-player games and local applications for personal use.

It runs externally with zero DLL injection by default, combining native C# Unreal Engine 4/5 and Unity (Mono / IL2CPP) reflection browsers, a live struct dissector, a pop-out live memory and disassembly viewer, external SDK / `.usmap` / JSON / PE dumpers, an `Iced` x86/x64 code inspector and Auto Assembler studio, pointer/AOB tools, and a guided memory scanner with `.btt` and `.ct` table support. Heavy scans and memory reads run on low-priority background threads with guard-page-safe reads so the target stays stable while you work.

**Full documentation and walkthroughs:** [https://v0idpool.github.io/ByteTools-Modding-Engine/](https://v0idpool.github.io/ByteTools-Modding-Engine/)

---

## Table of Contents

- [Full Feature List](#full-feature-list)
- [Quick Start](#quick-start)
- [Building From Source](#building-from-source)
- [Easy Mode vs. Pro Mode](#easy-mode-vs-pro-mode)
- [In-Game Overlay & Global Scan Hotkeys](#in-game-overlay--global-scan-hotkeys)
- [Easy Finder](#easy-finder)
- [Cheat Table](#cheat-table)
- [Shareable .btt Tables & Cheat Engine .ct Support](#shareable-btt-tables--cheat-engine-ct-support)
- [Dissector (Raw Struct Spy, UE Tree & Unity Tree)](#dissector-raw-struct-spy-ue-tree--unity-tree)
- [Code Lab](#code-lab)
- [Live Memory & Disassembly Viewer](#live-memory--disassembly-viewer)
- [Pointers & AOB](#pointers--aob)
- [Dumper](#dumper)
- [Settings & Profile Vault](#settings--profile-vault)
- [Common Workflows](#common-workflows)
- [Data Folders & Files](#data-folders--files)
- [Troubleshooting](#troubleshooting)
- [Disclaimer](#disclaimer)
- [Links & Support](#links--support)

---

## Full Feature List

### Process Attach, Safety & Engine Detection
- Supports both **64-bit (`x64`)** and **32-bit (`x86` WOW64)** Windows targets from a single build.
- Automatic engine detection for **Unreal Engine 4/5**, **Unity (Mono / IL2CPP)**, **Godot**, and **Native C++ / Custom** binaries.
- **Anti-cheat attach block:** Refuses to attach if common anti-cheat processes (EAC, BattlEye, Vanguard, FACEIT, GameMon/nProtect, PunkBuster, EQU8, XIGNCODE, or HoYoKProtect) are running.
- **Unreal launcher stub prompt:** Detects sibling `-Win64-Shipping` / `-WinGDK-Shipping` processes and asks before switching PIDs.
- Optional auto-anchor on attach for UE4/UE5 (`GWorld`, `GEngine`, `LocalPlayer`, `GNames`, `GObjects`) and Unity (Mono / IL2CPP singletons).
- Guard-page-safe reads: refreshes guard-page ranges during region walks, tracks explicit guard pages, and clamps reads before guard boundaries instead of failing whole chunks.
- Auto-loads and heals saved per-game profiles on attach, always zeroing stale runtime addresses and unfreezing non-portable dynamic entries so old ASLR/heap addresses are never written to.
- Flat dark UI with a locked window size (non-resizable/non-maximizable by default), built-in update checker (64 KB response cap), and an **About** dialog in the title bar.

### Dissector (Raw Struct Spy, UE4/UE5 & Unity Object Trees)
- **Raw Struct Spy:** Live 4-byte stride memory view (`0x200` to `0x1000` bytes) with hex, Int32, Float, Double, pointer/string, compare, diff, and hint columns, amber change highlighting, `-0x40`/`+0x40` shifting, pointer following with **Back** history, and quick add as Float, Int32, or Double.
- **2nd Struct Compare:** Compare two struct instances (like Player vs. Enemy) with green matching and amber diff highlights plus a **Diffs only** toggle.
- **C++ / C# Struct Export:** **Copy C++** (`uint8_t pad_...`) and **Copy C#** (`[StructLayout(LayoutKind.Explicit)] unsafe struct`) generate padded structs and auto-merge named Cheat Table entries inside the inspected range.
- **UE Object Tree (Zero-Injection):** Native C# UE4/UE5 `FNamePool` / `GObjects` / `UStruct` reflection browser with quick roots (`[GEngine]`, `[GWorld]`, `[UE:Pawn]`), live `GObjects` search, **Find / Next** property filter, live value and packed bitfield editing, persistent **Add Chain** export with self-healing `[UE:...]` reflection paths, and single-class **Dump .h** export.
- **Unity Object Tree (Zero-Injection, Mono & IL2CPP):** Probes runtime metadata and scans the live GC heap across 5 scopes (**Live Objects**, **Live Fields**, **Singletons**, **Scene GOM**, and **Classes (Static)**). Expands classes, structs, arrays, `List<T>`, and `Dictionary<K, V>`, flags `[DESTROYED]` objects, formats auto-property backing fields (`<Name>k__BackingField`), supports double-click bool flips and live editing, exports self-healing `[UNITY:...]` reflection paths, and dumps single classes to `.cs` or `.h`.
- **Find Owning Object:** Right-click any scan hit or Cheat Table row and pick **Find Owning Unity Object** to jump straight to the owning managed object and highlight the field (also resolves owning UE objects on Unreal targets).

### Code Lab & Auto Assembler
- Live **Writes Only** and **Reads & Writes** instruction inspector (`x64` and `x86` WOW64) powered by `Iced`.
- **Disassembly Context** panel showing 8 instructions before and 6 after the hit (`>>`) plus a full CPU register snapshot.
- Restorable **NOP Instruction** and **Override Cave** (near-2GB x64 cave with `Iced` `BlockEncoder` relocation), plus **Restore Patches (N)**.
- Direct jumps to **Inspect Base** (Dissector), **Send to Anchor** (Pointers & AOB), and **Show in Live Disassembler / Hex** (Memory Viewer).
- **Auto Assembler Script:** Native x86/x64 `[ENABLE]`/`[DISABLE]` engine with **AOB Template**, `.ct`/`.cea`/`.txt` loading, and automatic byte restore + cave cleanup on disable. Scripts with `{$lua}` blocks are blocked with a clear message.
- **Shared patch-safety layer:** `CodeCaveManager`, `LiveMemoryPatcher`, and `AutoAssemblerRunner` share one `[Start, End)` overlap registry. Suspended thread `RIP`/`EIP` is checked before patching or freeing caves (busy caves are quarantined instead of freed after a blind sleep), capture caves split into RX code + RW data pages (`0x2000`), override caves are RX-only, and detour stealing stops before crossing unconditional/indirect branches when short of the minimum length.
- **Optional Opt-In VEH Debugger:** Off by default (zero DLL injection). Uses a lock-free MPSC ring buffer, atomic in-flight handler tracking, image-bounds `RIP`/`EIP` checks on unload, overlapped pipe I/O with timeouts, `CurrentUserOnly` pipe ACL + client PID verification, and periodic arming of newly spawned threads.

### Live Memory & Disassembly Viewer
- Pop-out split window opened from **Browse Memory Region** (Easy Finder / Cheat Table) or **Show in Live Disassembler / Hex** (Code Lab).
- Top pane: live `Iced` x86/x64 disassembler with **Back** history, **Follow JMP/CALL**, **Up**/**Down** stepping, module+offset or anchor navigation, **View in Hex**, and inline patching (raw hex or assembly with auto-NOP padding), **NOP**, **Revert Line**, and **Revert All** (in reverse order).
- Bottom pane: live 16-byte-per-row hex editor with ASCII column, amber change highlights, direct hex editing with `Ctrl+Z` undo, `Ctrl+C` address copy, and a bottom data inspector (`U8`, `I16`, `I32`, `F32`, `F64`, `PTR`).
- Single-byte hex writes are blocked on executable pages so threads cannot hit a half-written instruction; use the inline disassembler patcher instead.

### Pointers & AOB
- Multi-level static pointer climber (`1-8 LVL`, `256-32768 B` max offset).
- **`.btptr` Pointermaps:** Save Run 1 chains and compare against a restarted process (or intersect two `.btptr` files offline) to isolate real static paths. Map loading validates timestamps, stream-bounded capacities, and a 4 KB string cap.
- **Root Anchor Caves:** Hook a tick instruction via AOB + base register to expose `[CAVE:name]` anchors to the Pointer Climber and Dissector.
- **AOB Signature Scanner:** Wildcard (`??`) module or full-memory scanner with 16-byte signature capture from any Cheat Table stat.

### Dumper
- **PE Module Dumper:** Page-by-page dump of the main `.exe` or any loaded `.dll` (zero-filling guard/unreadable pages) with optional PE section layout fixing (for Ghidra / x64dbg / IDA) and runtime `ImageBase` rebasing.
- **External UE SDK Dumper (`.h`):** Exports `SDK_Globals.h`, `SDK_Structs.h`, and `SDK_Classes.h` externally from live RAM.
- **External `.usmap` Dumper:** Exports Unreal Engine `.usmap` mapping files directly from live memory for FModel and UAssetGUI.
- **External Unity SDK Dumper (`.cs`) & Unity JSON:** Exports `.cs`/`.h` class dumps or saves game script offsets and discovered singletons to `_unity_mappings.json`.
- **Engine Report, Strings & Raw `.bin`:** Exports executable hash, detected engine, UE `GNames`/`GObjects` RVAs, live anchors, and module table; extracts ASCII and UTF-16LE (`FString`) strings with keyword/length filters; dumps raw `.bin` slices (`4-65536 KB`).

### Easy Finder
- **Auto type (Easy):** Scans `Int32`, `ScaledInt32x100`, `ScaledInt32x1000`, `Float`, and `Double` at once, or switch to manual types (`Int32`, `Float`, `Double`, `Int16`, `Int64`, `Byte`, `ScaledInt32x100`, `ScaledInt32x1000`).
- **One-Click Presets:** **Exact Number**, **Unknown Value**, **Currency / Ammo (Int32)**, **Float / Timer (Float)**, and **Quick Decreased**.
- **Formula Bar:** `None (Standard)`, `Scaled x10/x100/x1000 (I32)`, `Big-Endian I32`, `Big-Endian F32`, `Linear (A*v + B)`, and `XOR Constant (Hex)`.
- **Uncapped Disk Snapshots:** Streams full Unknown Initial RAM snapshots to disk (`.bvsnap`) for bars with no numbers or XOR-encoded values, with optional **Skip unpaged memory** and **Scan Mapped Memory**.
- **3. Smart Verify:** Jitter detection (`JITTER HUD`), UE5 `BaseValue`/`CurrentValue` pair detection, and causal mirror clustering that separates the real source from linked HUD copies so you can clear fakes with **Hide Fakes**.
- **4. Smart Bisect:** Interactive binary search across 2 to 500 deduplicated, non-overlapping candidates with compare-before-restore, undo, and cancel.
- **Symbol Find:** Searches loaded UE and Unity runtime metadata by name.

### Cheat Table, Watchdog & Persistence
- Live value editing and background freeze watchdog (`15-1000 ms`) with **Safe Freeze Watchdog** bounds checks on both live and frozen target values.
- Masked read-modify-write bitfield freezing and undo/restore for packed Unreal bools (preserves neighboring flags).
- Session **Undo** and **Restore All** memory edit history, plus group organization and filtering.
- Per-stat global hotkeys with `Toggle Freeze`, `Set Value`, and `Add Step (+N)` actions.
- **Auto Persist:** Climbs active UE, Unity, or cave anchors first (zero debugger attach), or falls back to a hardware write breakpoint (`DR0` / `PAGE_GUARD`) + `Iced` inline code cave.
- **Heal All** and batch **Make Portable** with live progress and ETA, plus self-healing `[UE:...]` and `[UNITY:...]` reflection paths.
- Shareable **`.btt`** tables and **Cheat Engine `.ct` (v45 XML)** import/export with manual approval prompts for imported scripts and code hooks, 50 MB size caps, and XML DTD/resolver hardening.

### Borderless In-Game Overlay & Global Hotkeys
- Press `Insert` (customizable) while attached to a Borderless Windowed game to pop ByteTools on top with a collapsible floating **Opacity Bar** (`30%` to `100%`, auto-flips above the window near the bottom edge).
- Automatically turns off and restores `100%` opacity when you alt-tab to another app or detach.
- Global in-game scan hotkeys (`Unknown Init`, `Increased`, `Decreased`, `Changed Value`, `Unchanged`, `Reset Scan`) with optional start/finish audio cues.

---

## Quick Start

1. Grab the latest build from the [Releases page](https://github.com/V0idpool/ByteTools-Modding-Engine/releases).
2. Extract it to a normal folder (like `Desktop\ByteTools` or `Documents\ByteTools`).
3. Run `ByteTools.exe`.

> **Tip:** Run ByteTools as **Administrator** if your game runs elevated, or when using **Code Lab** (`Find Writes / Accesses`), **Auto Persist** code hooks, or global hotkeys over elevated windows.

---

## Building From Source

### Requirements
- Windows 10/11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (Windows Desktop)
- Visual Studio 2022 (17.14+) or newer if building from an IDE (NuGet restores `Iced 1.22.0` automatically)

### Option 1: Command Line (.NET CLI)

Standard Release build:
```powershell
git clone https://github.com/V0idpool/ByteTools-Modding-Engine.git
cd ByteTools-Modding-Engine
dotnet build "ByteTools Modding Engine.csproj" -c Release -r win-x64
```
Output binary: `bin\Release\net10.0-windows\win-x64\ByteTools.exe`

Single-file publish to a custom folder:
```powershell
dotnet publish "ByteTools Modding Engine.csproj" -c Release -r win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "C:\YourFolder"
```

### Option 2: Visual Studio
1. Clone or download the repo and open `ByteTools Modding Engine.slnx`.
2. Restore NuGet packages (`Iced 1.22.0`).
3. Set the configuration to `Release` / `x64` and build (`Ctrl+Shift+B`). The single `x64` build handles both 64-bit and 32-bit WOW64 games.

### Optional: Build the Opt-In VEH Debugger DLLs
> By default, ByteTools **never injects DLLs**. If a single-player game crashes or blocks Win32 `DebugActiveProcess` when using **Code Lab**, you can enable VEH debugging in **Settings -> Debugger (VEH)**:
> 1. Install Visual Studio's **Desktop development with C++** workload.
> 2. Run `Native\ByteToolsVEH\build_veh.bat` to compile `ByteToolsVeh64.dll` and `ByteToolsVeh32.dll`.
> 3. Place both DLLs next to `ByteTools.exe` (or inside a `Native\` subfolder beside it).
>
> *Upgrading from v1.0? Rebuild both DLLs because `veh_agent.cpp` was updated in v2.0.*

---

## Easy Mode vs. Pro Mode

At the bottom of the left sidebar is the **Pro Mode** toggle:

- **Easy Mode (Off):** Shows only **Easy Finder**, **Cheat Table**, and **Settings**. Good if you just want to scan stats, freeze values, or load a `.btt` / `.ct` table.
- **Pro Mode (On):** Unlocks **Dissector**, **Code Lab**, **Pointers & AOB**, and **Dumper**.

---

## In-Game Overlay & Global Scan Hotkeys

If you play in **Borderless Windowed** mode, you can scan and tweak values without alt-tabbing.

### Borderless Overlay Mode
1. Attach to your running game first (overlay mode only activates while attached).
2. Press your **Overlay toggle** hotkey (default: `Insert`).
3. ByteTools pops `TopMost` at your saved opacity with a floating **Opacity Bar** below the window (flips above if near the bottom edge).
4. Drag the slider (`30%` to `100%`), or click **Hide opacity** / **Show opacity** to collapse it.
5. Press `Insert` again to tuck ByteTools behind your game. Alt-tabbing to another app or detaching turns overlay mode off and restores `100%` opacity.

### Default Global Scan Hotkeys
All customizable in **Settings -> Hotkeys**:

| Action | Default Hotkey | What It Does |
| :--- | :--- | :--- |
| **Overlay toggle** | `Insert` | Pops ByteTools over your borderless game with the floating opacity bar |
| **Unknown init** | `Ctrl+Num0` | Takes a full uncapped RAM snapshot to disk |
| **Increased** | `Ctrl+Num+` | Filters for values that went up since the last pass |
| **Decreased** | `Ctrl+Num-` | Filters for values that went down since the last pass |
| **Changed value** | `Ctrl+Num*` | Filters for any value that changed (best for XOR-encoded stats) |
| **Unchanged** | `Ctrl+Num/` | Filters out constantly ticking junk while your stat sits still |
| **Reset scan** | `Ctrl+Delete` | Clears the current scan to start fresh |

With **Play subtle audio cue when a hotkey triggers** enabled, a low beep plays on scan start and a higher beep when it finishes.

---

## Easy Finder

### 1. Attach to Your Game
1. Launch your single-player game and load into gameplay.
2. Pick it from the top process dropdown (click **Refresh** if needed) and click **Attach Game**.
   - If the process looks like an Unreal launcher stub, ByteTools prompts before switching to the sibling `-Win64-Shipping` / `-WinGDK-Shipping` process.
   - If enabled, UE4/UE5 or Unity reflection/anchors initialize automatically on attach.
   - Saved profiles auto-load and heal on attach.

### Scan Presets & Formula Bar
- **Presets:** **Exact Number**, **Unknown Value**, **Currency / Ammo (Int32)**, **Float / Timer (Float)**, and **Quick Decreased**.
- **Formula bar:** Pick `Scaled x10/x100/x1000 (I32)`, `Big-Endian I32`, `Big-Endian F32`, `Linear (A*v + B)`, or `XOR Constant (Hex)` before clicking **1. Find Value**.

### Scanning, Smart Verify & Smart Bisect
1. (Optional) Type a name in **Stat label / symbol** (like `Health` or `Gold`).
2. Enter the on-screen number in **Current value** and click **1. Find Value** (or press `Enter`).
3. Change the stat in-game, enter the new value (or switch **Scan filter** to `Changed`, `Decreased`, `Increased`, or `Unchanged`), and click **2. Next Filter**.
4. **3. Smart Verify:** Once under ~80 hits (or automatically at 15 or fewer), flags animated `JITTER HUD` timers, ranks adjacent UE5 `BaseValue`/`CurrentValue` pairs, and clusters causal mirrors to float the real source to the top. Click **Hide Fakes** to remove flagged rows.
5. **4. Smart Bisect:** Interactive binary search across 2 to 500 deduplicated, non-overlapping candidates. Click **Yes, Changed** or **No Change** (with **Undo** and **Cancel**). Uses compare-before-restore so it does not overwrite values the game already changed.

### Context Menu & Extra Actions
Right-click any row (multi-select supported) or use the action bar above the grid:
- **Add to Table** (or double-click) / **Add & Change Value...**
- **Test Nudge (-1):** Quick nudge-and-restore test on selected row(s).
- **Find Writer:** Opens **Code Lab** to watch what code writes to that address.
- **Inspect Struct:** Opens **Dissector** 64 bytes before the selected address.
- **Find Owning Unity Object:** Resolves and opens the owning managed Unity object (or UE object on Unreal targets).
- **Browse Memory Region:** Opens the address in the pop-out **Live Memory & Disassembly Viewer**.
- **Symbol Find:** Searches loaded UE/Unity runtime metadata by name.

---

## Cheat Table

Every saved stat, UE bitfield, or imported `.ct` script lives in **Cheat Table** and auto-saves per executable.

### Editing, Freezing & Undo
- **Set Value:** Writes **New value** to selected rows and records an undo snapshot first.
- **Toggle Freeze** (or double-click): Locks a stat on the background watchdog loop. **Safe Freeze Watchdog** checks both live and target frozen values against sanity bounds.
- **Undo / Restore All:** Reverts the last write or all edits from the current session. Bitfield undo uses a masked bit write instead of overwriting all 8 bits.
- **Group / Stat name:** Organize rows into groups and filter them from the dropdown above the grid.

### Per-Stat Global Hotkeys
1. Select a stat or `.ct` script row.
2. Click the hotkey box (right-click, `Delete`, or `Backspace` to clear) and press your key combo.
3. Pick **Hotkey action** (`Toggle Freeze`, `Set Value`, or `Add Step (+N)`) and click **Save Info**.

### Persistence Actions
- **Auto Persist:** Climbs active UE, Unity, or cave anchors first (no debugger attach), or falls back to a `DR0` / `PAGE_GUARD` write breakpoint + `Iced` inline code cave.
- **Heal All:** Re-resolves pointers, reflection paths, and caves after a reload or restart.
- **Make Portable:** Batch-climbs pointers for dynamic rows with live progress and ETA.

---

## Shareable .btt Tables & Cheat Engine .ct Support

### Exporting (`.btt` / `.ct`)
- Make stats persistent first via **Auto Persist**, **Make Portable**, **Add Chain** (UE/Unity Object Tree), or **Pointers & AOB** pointermaps.
- **Export .btt** scrubs volatile runtime addresses and active freezes automatically (and can export portable-only entries).
- **Export .ct** writes standard Cheat Engine v45 XML.

### Importing (`.btt` / `.ct` / `.json`)
1. Click **Import .btt / .ct** (in **Cheat Table** or **Settings**).
2. Tables are capped at **50 MB** and `.ct` XML is parsed with **DTD processing and external resolvers disabled**.
3. Imported entries have saved runtime addresses and freeze states cleared, and hotkeys on imported scripts are stripped until approved.
4. If the table contains code hooks or root anchors, ByteTools prompts for approval before installing them. Vault saving is deferred until you confirm the import.
5. Imported Auto Assembler scripts show a preview and require manual approval before running. (Scripts with `{$lua}` blocks are blocked with a clear message.)
6. Supports recursive CE groups, static module addresses, multi-level `<Offsets>` pointer chains (automatically converting CE bottom-to-top order), value types (`Byte` through `Double`), and warns on executable hash mismatch.

---

## Dissector (Raw Struct Spy, UE Tree & Unity Tree)

**Dissector** has three mode tabs across the top: **Raw Struct Spy**, **UE Object Tree**, and **Unity Object Tree**.

### Raw Struct Spy
1. Jump in from **Easy Finder**, **Cheat Table**, or **Code Lab**, or enter any hex address / anchor (`[GEngine]`, `[UE:Pawn]`, `[UNITY:Singleton:...]`, `[CAVE:base]`) and click **Inspect**.
2. Changing offsets highlight in amber while **Live watch** is on. Shift base addresses with `-0x40` / `+0x40`, double-click pointer rows (or click **Follow Pointer**) to drill down, and click **Back** to return.
3. Select a row and click **Add as Float**, **Add as Int32**, or **Add as Double**.
4. **2nd struct compare:** Paste a second instance into **Compare 2nd**, click **Compare**, and toggle **Diffs only** to isolate fields like `TeamID` or `IsPlayer`. Click **Clear** when done.
5. **Struct export:** Click **Copy C++** or **Copy C#** for a padded struct that merges your named Cheat Table fields inside the range.

### UE Object Tree (UE4 / UE5)
1. Click **Probe UE** if reflection is on standby, then click **`[GEngine]`**, **`[GWorld]`**, or **`[UE:Pawn]`** (or enter an expression and click **Open Tree**).
2. Always edit your live spawned instance (usually ending in `_C_2147...`), not the `Default__...` Class Default Object (CDO).
3. Use **Find / Next** to filter loaded properties, or **Find UObject** -> dropdown -> **Open UObject** to search `GObjects`.
4. Edit values and packed bool bitfields with **Set / Flip** (or double-click a bool bit).
5. Click **Add Chain** to save the bitmask, pointer chain, and self-healing `[UE:...]` reflection path to **Cheat Table**, **Dump .h** for a single-class C++ header, or **Raw Spy** for the raw memory view.

### Unity Object Tree (Mono & IL2CPP)
1. Click **Probe Unity** if reflection is on standby, then click **Singletons**, **Live Objects**, or enter an anchor (`[UNITY:Singleton:Class.Field]`, `[UNITY:GO:Object.Component]`, `[UNITY:Heap:Class]`, `[UNITY:Static:Class]`) and click **Open Tree**.
2. Search across 5 scopes: **Live Objects**, **Live Fields**, **Singletons**, **Scene GOM**, and **Classes (Static)**.
3. Expand classes, structs, arrays, `List<T>`, and `Dictionary<K, V>`. Double-click bools to flip them or use **Set / Flip** (with undo history).
4. Click **Add Chain** to save with a pointer chain and self-healing `[UNITY:...]` reflection path, **Dump .cs** to copy/save as `.cs` or `.h`, or **Raw Spy** for the raw memory view.

---

## Code Lab

Live x86/x64 debugger and script workbench powered by `Iced`.

### Live Code Inspector
1. Paste an address (or click **Find Writer** from **Easy Finder** / **Cheat Table**).
2. Pick **Writes Only** or **Reads & Writes**, set the duration (`3-120 SEC`), and click **Find Writes / Accesses** (**Stop** anytime to finish early).
3. Click any hit to inspect **Disassembly Context** (8 instructions before and 6 after `>>`) and the CPU register snapshot.
4. Double-click or right-click a hit and pick **Show in Live Disassembler / Hex** to open it in the Memory Viewer.

### Restorable Patching
- **NOP Instruction:** Replaces the selected instruction with `0x90` NOPs (x86 and x64).
- **Override Cave:** Injects a near-2GB RX-only x64 cave that relocates stolen bytes via `Iced` `BlockEncoder` and forces `[BaseReg+Offset]` to your value.
- **Inspect Base:** Opens the captured base pointer in **Dissector**.
- **Send to Anchor:** Sends a 16-byte AOB signature + base register to **Pointers & AOB**.
- **Restore Patches (N):** Restores exact original bytes and frees caves (keeping busy caves quarantined until no thread `RIP`/`EIP` is inside them).

### Auto Assembler Script
- **AOB Template:** Generates a ready-to-edit skeleton from the selected hit.
- **Load Selected .ct:** Loads a script from your Cheat Table or opens a `.cea`, `.txt`, or `.ct` file.
- **Enable Script / Disable Script:** Allocates near-2GB caves, reserves patch ranges against overlaps, assembles with `Iced`, and restores original bytes + frees caves on disable.
- **Supported directives & instructions:** `aobscanmodule`, `aobscan`, `alloc`, `globalalloc`, `dealloc`, `label`, `define`, `registersymbol`, `unregistersymbol`, `assert`, `readmem`, `db`/`dw`/`dd`/`dq`, `nop`, `(float)`/`(double)`/`(int)`/`#` immediates, `mov`, `cmp`, `add`, `sub`, `xor`, `and`, `or`, `inc`, `dec`, `push`, `pop`, `jmp`, `je`/`jz`/`jne`/`jnz`/`jg`/`jge`/`jl`/`jle`/`ja`/`jae`/`jb`/`jbe`, `call`, `ret`, `movss`/`movsd`, `addss`/`subss`/`mulss`/`divss`, and `addsd`/`subsd`/`mulsd`/`divsd`.

---

## Live Memory & Disassembly Viewer

Pop-out split window accessible via **Browse Memory Region** (Easy Finder / Cheat Table) or **Show in Live Disassembler / Hex** (Code Lab).

- **Top pane (Disassembler):** Jump to hex, `module+offset`, or anchor expressions. Use **Back**, **Follow JMP/CALL** (or double-click / `Enter`), mouse wheel, and **Up**/**Down**. Patch inline with raw hex or assembly (auto-NOP padded), **NOP** (`Delete`), **Revert Line**, or **Revert All** (reverse order). Click **View in Hex** to sync the bottom pane.
- **Bottom pane (Hex Editor):** Live 16-byte-per-row hex view with ASCII column and amber change highlights (`??` for unreadable/guarded bytes). Type hex nibbles directly to edit (`Ctrl+Z` undo, `Ctrl+C` copy address). Bottom inspector decodes `U8`, `I16`, `I32`, `F32`, `F64`, and `PTR`.
- **Safety:** Single-byte hex edits are blocked on executable pages; use the top-pane inline patcher so writes are thread-safe and padded to instruction boundaries.

---

## Pointers & AOB

- **Pointer Climber & `.btptr` Pointermaps:** Set depth (`1-8 LVL`) and max offset (`256-32768 B`), click **Climb Pointers**, and click **Save .btptr** on Run 1. Restart the game, paste the new address, and click **Compare .btptr** to keep only surviving chains (when detached, compares two `.btptr` files offline). Click **Bind to Stat** to attach to the selected Cheat Table row.
- **Root Anchor Caves:** Name an anchor (e.g. `base`), paste an AOB pattern (or use **Send to Anchor** from **Code Lab**), pick the base register, and click **Install Anchor** to expose `[CAVE:base]`. Click **Clear Caves** to restore and free all custom caves.
- **AOB Signature Scanner:** Pick a module or `[ALL MEMORY]`, enter a wildcard (`??`) pattern, and click **Scan AOB**. Use **Capture Stat** for a 16-byte signature or **Add to Table** to send matches to your table.

---

## Dumper

- **Dump PE Module:** Dumps the main `.exe` or any loaded `.dll` page-by-page (zero-filling guard/unreadable pages) with **Fix PE section layout** (Ghidra / x64dbg / IDA) and **Rebase ImageBase to runtime base**.
- **Dump UE SDK (.h):** Exports `SDK_Globals.h`, `SDK_Structs.h`, and `SDK_Classes.h` externally from live RAM.
- **Dump .usmap:** Exports Unreal `.usmap` mappings straight from live memory for FModel and UAssetGUI.
- **Dump Unity SDK (.cs) & Dump Unity JSON:** Exports `.cs`/`.h` class dumps or saves game script offsets and discovered singletons to `_unity_mappings.json`.
- **Engine Report:** Exports a `.txt` summary with SHA-256 prefix, engine, UE RVAs, live anchors, and the module table.
- **Dump Strings & Dump Raw .bin:** Extracts ASCII and optional **Include UTF-16LE** strings (`3-32 CHR` + filter), or dumps raw `.bin` slices (`4-65536 KB`). Click **Open Folder** to open the dumps directory.

---

## Settings & Profile Vault

Settings are split across 4 tabs (**General**, **Scan & Perf**, **Hotkeys**, **Debugger (VEH)**) with **Save Settings** and **Check Updates** pinned on the right.

- **General:** 6 toggles (Safe Freeze Watchdog, Auto-Verify under 15 hits, Auto-Climb static pointers, Auto-Load & heal profiles, Auto-Anchor Unreal Engine, and **Auto-Anchor Unity Engine**) plus **Table author**.
- **Scan & Perf:** **Skip unpaged memory**, **Scan Mapped Memory**, **Freeze loop interval** (`15-1000 ms`), and **Scan read buffer** (`2-16 MB`).
- **Hotkeys:** Global hotkeys toggle, audio cue toggle, and all 7 global hotkey capture boxes (`Delete` or `Escape` while capturing to clear).
- **Debugger (VEH):** Opt-in VEH debugger toggle (off by default) with live detection status for `ByteToolsVeh64.dll` and `ByteToolsVeh32.dll`.
- **Saved Profiles & Tables Vault:** Lists locally saved profiles below the tabs with double-click loading, **Refresh**, **Import .btt / .ct**, **Export .btt / .ct**, and **Delete**. Unreadable profile JSONs are backed up to `.corrupt.<timestamp>.bak` instead of being overwritten.

---

## Common Workflows

Full step-by-step walkthroughs (including code examples) are on the [Docs page](https://v0idpool.github.io/ByteTools-Modding-Engine/#tutorials):

- **UE4/UE5 Live Modding & SDK / `.usmap` Export:** Open **Dissector -> UE Object Tree**, jump to `[UE:Pawn]`, filter with **Find / Next**, edit live spawned instances (not `Default__...`), save with **Add Chain**, and export via **Dumper**.
- **Unity (Mono / IL2CPP) Modding & SDK Export:** Open **Dissector -> Unity Object Tree**, scan **Singletons** or **Live Objects** / **Live Fields**, or right-click any raw scan hit -> **Find Owning Unity Object**.
- **Conditional Player vs. Enemy ASM Mod:** Trace the shared write in **Code Lab**, **Inspect Base** in **Dissector**, diff against an enemy with **Compare 2nd** + **Diffs only**, then build a check using **AOB Template**.
- **HUD Fakes, Scaled & XOR Values:** Try the **Formula** bar first, or run **Unknown Initial** -> **Changed** / **Unchanged** -> **3. Smart Verify** / **4. Smart Bisect** -> **Find Writer** to inspect instructions above the write.
- **Surviving Restarts:** Run two-pass **Save .btptr** / **Compare .btptr** in **Pointers & AOB**, or drop a `[CAVE:name]` anchor with **Install Anchor**.
- **Structs & Ghidra PE Prep:** Export padded structs with **Copy C++** / **Copy C#**, then run **Dump PE Module** with section fix + rebase enabled.
- **No-Alt-Tab Scanning:** Switch the game to Borderless Windowed, press `Insert` for the overlay, and filter with global `Ctrl+Num*` hotkeys.

---

## Data Folders & Files

All configs, tables, pointermaps, dumps, and logs live under `%LocalAppData%\ByteTools\`:

| Path | Purpose |
| :--- | :--- |
| `settings.json` | Saved engine, watchdog, overlay opacity, global hotkeys, VEH, and UI settings |
| `Profiles\` | Per-game auto-saved profiles (`<executable>.json`) and `.corrupt.*.bak` backups |
| `Tables\` | Default folder for exported/imported `.btt` and `.ct` cheat tables |
| `Pointermaps\` | Saved `.btptr` multi-restart pointermaps for Run 1 vs. Run 2 comparison |
| `Dumps\` | PE dumps, UE SDK `.h` folders, `.usmap` mappings, Unity SDK `.cs` folders, Unity JSON mappings, string dumps, raw `.bin` slices, and engine reports |
| `Logs\` | Error and info logs (`log_file.txt`, rotates to `log_file.prev.txt` at 5 MB) |
| `%TEMP%\ByteToolsScans\` | Temporary `.bvsnap` disk snapshots during Unknown Initial scans (auto-cleaned) |

---

## Troubleshooting

- **"Anti-cheat detected" blocks attaching:** Close the online game and its anti-cheat tray/service completely before attaching to your offline game.
- **"OpenProcess failed (Win32 5)" or "DEBUG ATTACH FAILED":** Right-click `ByteTools.exe` and choose **Run as administrator**. If a local single-player game blocks `DebugActiveProcess`, build the optional VEH DLLs and enable VEH in **Settings -> Debugger (VEH)**.
- **All exact matches snap back when edited:** You found HUD display mirrors. Run **3. Smart Verify**, try **4. Smart Bisect**, or click **Find Writer** to trace the code writing to it.
- **Hex viewer says "Executable page" and blocks typing:** Intentional so you cannot leave a half-written instruction behind. Use the inline disassembler patcher in the top pane of the **Live Memory & Disassembly Viewer** instead.
- **Imported script or code hook refuses to run without confirmation:** Scripts and hooks imported from external tables require manual approval in v2.0. Toggle the script in **Cheat Table** to view the preview and approve it, or confirm the hook prompt on import.
- **Scanning a huge 20+ GB game feels slow:** Turn on **Skip unpaged memory during scans** in **Settings -> Scan & Perf** and click **Save Settings**.
- **Overlay hotkey does nothing:** Make sure you are attached first and the game is running in **Borderless Windowed** mode, not Exclusive Fullscreen.
- **Loaded `.btt` or `.ct` table shows `LOST` / `Unresolved`:** Click **Heal All** once loaded into gameplay (not the main menu). If a game update broke a raw pointer chain, run **Auto Persist** or a fresh `.btptr` compare.
- **Hotkeys not firing in-game:** Confirm **Enable Global In-Game Hotkeys** is on in **Settings -> Hotkeys**, click **Save Settings** (or **Save Info** for per-stat hotkeys), and run ByteTools as Administrator if the game runs elevated.

---

## Disclaimer

ByteTools | Modding Engine is a free, open-source project built for single-player game modification, memory analysis, and educational reverse-engineering research. Do not use ByteTools in online multiplayer games or to attempt to bypass anti-cheat systems.

This software is provided "as is" under the GNU GPLv3 license with no warranty of any kind. The developer is not responsible for corrupted saves, game crashes, account bans, or any misuse of this software. Use at your own risk.

---

## Links & Support

- **Documentation and Tutorials:** https://v0idpool.github.io/ByteTools-Modding-Engine/
- **GitHub:** https://github.com/V0idpool/ByteTools-Modding-Engine
- **Buy Me a Coffee:** https://buymeacoffee.com/bytetoolsmodengine

If ByteTools saves you time or helps you mod your favorite single-player games, starring the repo or donating on Buy Me a Coffee helps keep development moving.
