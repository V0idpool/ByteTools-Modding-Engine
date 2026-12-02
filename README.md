# ByteTools | Modding Engine
![Version](https://img.shields.io/badge/version-1.0.0.0-darkred) ![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20x86-lightgrey) ![License](https://img.shields.io/badge/License-GPLv3-blue)

<p align="center">
   <img width="2500" height="620" alt="bytetools bannerv3" src="https://github.com/user-attachments/assets/d89d94dc-bf55-4c00-b97d-0147c2a0e6af" />
</p>

**ByteTools | Modding Engine** is a free, open-source Windows modding and reverse-engineering environment built for inspecting, debugging, and modifying single-player games and local applications for personal use.

It runs externally with zero DLL injection by default, combining a native C# UE4/UE5 reflection browser, live struct dissector, external SDK/`.usmap`/PE dumper, Iced x86/x64 code inspector and Auto Assembler studio, pointer/AOB tools, and a memory scanner with `.btt` and `.CT` table support. Scanning and memory reads run on low-priority background threads with guard-page protection so the target process stays stable while you work.

**For full documentation and tutorials, check out the Docs page here:** [https://v0idpool.github.io/ByteTools-Modding-Engine/](https://v0idpool.github.io/ByteTools-Modding-Engine/)

---

## Table of Contents

- [Full Feature List](#full-feature-list)
- [Quick Start](#quick-start)
- [Building From Source](#building-from-source)
- [Game Modding & Reverse-Engineering Workflows](#game-modding--reverse-engineering-workflows)
- [03 Dissector (Raw Struct Spy, C++/C# Export & UE Object Tree)](#03-dissector-raw-struct-spy-cc-export--ue-object-tree)
- [04 Code Lab (What Writes/Accesses, NOP/Caves & Auto Assembler Studio)](#04-code-lab-what-writesaccesses-nopcaves--auto-assembler-studio)
- [05 Pointer Climber, .BTPTR Pointermaps, Root Anchors & AOB](#05-pointer-climber-btptr-pointermaps-root-anchors--aob)
- [06 Game & Memory Dumper (PE, Strings, UE SDK .H & .USMAP)](#06-game--memory-dumper-pe-strings-ue-sdk-h--usmap)
- [Easy Mode vs. Pro Mode](#easy-mode-vs-pro-mode)
- [In-Game Overlay & Global Scan Hotkeys](#in-game-overlay--global-scan-hotkeys)
- [01 Easy Finder (Scanning, Formulas, Smart Verify & Smart Bisect)](#01-easy-finder-scanning-formulas-smart-verify--smart-bisect)
- [02 Cheat Table (Editing, Freezing, Hotkeys & Persistence)](#02-cheat-table-editing-freezing-hotkeys--persistence)
- [Shareable .BTT Tables & Cheat Engine .CT Support](#shareable-btt-tables--cheat-engine-ct-support)
- [Basic Modding Guides (UE5, HUD Fakes & Encrypted Games)](#basic-modding-guides-ue5-hud-fakes--encrypted-games)
- [07 Settings & Saved Profile Vault](#07-settings--saved-profile-vault)
- [Data Folders & Files](#data-folders--files)
- [Troubleshooting](#troubleshooting)
- [Disclaimer](#disclaimer)
- [Links & Support](#links--support)

---

## Full Feature List

### Process Attach & Engine Detection
- Supports both **64-bit (`x64`)** and **32-bit (`x86` WOW64)** Windows games from a single build.
- Automatic game engine detection for **Unreal Engine 4/5**, **Unity (Mono / IL2CPP)**, **Godot**, and **Native C++ / Custom** games.
- Automatic Unreal launcher stub resolution (finds and attaches to the real `-Win64-Shipping` / `-WinGDK-Shipping` process).
- Auto-resolves UE4/UE5 globals (`GWorld`, `GEngine`, `LocalPlayer`, `GNames`, `GObjects`) and reflection on attach when enabled.
- Auto-loads and heals saved per-game profiles on attach.
- Built-in update checker and **About ByteTools** info dialog in the title bar.

### Struct Dissector & UE4/UE5 Reflection Browser (`03 DISSECTOR`)
- **Raw Struct Spy:** Live 4-byte stride memory viewer (`0x200` to `0x1000` bytes) with hex/Int32/Float/Double/pointer/string columns, change highlighting, `-0x40`/`+0x40` base shifting, pointer following with history stack (`BACK`), and 1-click add to Cheat Table as Float, Int32, or Double.
- **Side-by-Side 2nd Struct Compare:** Compare two struct instances (like Player vs. Enemy) with green `SAME` / amber `DIFF` highlighting and a **DIFF ONLY** toggle.
- **1-Click C++ / C# Struct Export:** `COPY C++` and `COPY C#` generate padded struct definitions (`uint8_t pad_...` or `[StructLayout(LayoutKind.Explicit)]`) and auto-merge your named Cheat Table fields inside the range.
- **UE Object Tree (Zero-Injection):** Native C# UE4/UE5 `FNamePool` / `GObjects` / `UStruct` reflection browser with quick roots (`[GEngine]`, `[GWorld]`, `[UE:Pawn]`), live `GObjects` search, property filter (`FIND / NEXT`), live value and packed bitfield editing, persistent `ADD POINTER CHAIN` export to Cheat Table, and single-class **`DUMP CLASS .H`** C++ header export.

### Live Code Lab & Auto Assembler (`04 CODE LAB`)
- Live `Writes Only` and `Reads & Writes` instruction inspector (`x64` and `x86` WOW64) powered by `Iced`.
- Disassembly context panel showing 8 instructions before and 6 after the hit (`>>`) plus a full CPU register snapshot.
- 1-click restorable **NOP Instruction** and **Force Override Cave** (near-2GB x64 cave with `Iced` `BlockEncoder` relocation), plus `RESTORE PATCHES (N)`.
- Direct jumps to **Inspect Base Struct** (`03 DISSECTOR`) and **Send to Root Anchor** (`05 PTR & AOB`).
- **Auto Assembler Script Studio:** Native x86/x64 `[ENABLE]`/`[DISABLE]` script engine with 1-click `AOB TEMPLATE`, `.CT`/`.cea`/`.txt` loading, and automatic byte restore + cave cleanup on disable.
- **Optional Opt-In VEH Debugger:** Off by default (zero DLL injection). Can be enabled in Settings for single-player games that crash or block Win32 `DebugActiveProcess`.

### Pointer Climber, Pointermaps, Root Anchors & AOB (`05 PTR & AOB`)
- Multi-level static pointer climber (`1-8 LVL`, `256-32768 B` max offset).
- **`.btptr` Pointermaps:** Save candidate chains on Run 1 and compare against a restarted game (or intersect two `.btptr` files offline) to isolate real static pointer paths.
- **Custom Root Anchor Caves:** Hook a tick instruction via AOB + base register to expose `[CAVE:name]` anchors to the Pointer Climber and Dissector.
- **AOB Signature Scanner:** Wildcard (`??`) module or full-memory scanner with 16-byte signature capture from any Cheat Table stat.

### Game & Memory Dumper (`06 DUMPER`)
- **PE Module Dumper:** Page-by-page dump of the main `.exe` or any loaded `.dll` with optional PE section layout fixing (for Ghidra / x64dbg / IDA) and runtime `ImageBase` rebasing.
- **External UE SDK Dumper (`.h`):** Exports `SDK_Globals.h`, `SDK_Structs.h`, and `SDK_Classes.h` externally from live RAM with zero DLL injection.
- **External `.usmap` Dumper:** Exports Unreal Engine `.usmap` mapping files directly from live memory for tools like FModel and UAssetGUI.
- **Engine Report Dumper:** Exports executable hash, detected engine, UE `GNames`/`GObjects` RVAs, live anchors, memory totals, and the loaded module table.
- **String Dumper & Raw Region Dumper:** Extracts ASCII and UTF-16LE (`FString`) strings with keyword/length filters, or dumps raw `.bin` memory slices from any hex address.

### Memory Scanning & Smart Verification (`01 EASY FINDER`)
- **Multi-Type Easy Mode:** Scans `Int32`, `ScaledInt32x100`, `ScaledInt32x1000`, `Float`, and `Double` at once, or switch to manual types (`Int32`, `Float`, `Double`, `Int16`, `Int64`, `Byte`, `ScaledInt32x100`, `ScaledInt32x1000`).
- **One-Click Scan Presets:** `EXACT NUMBER`, `GAME VALUE (UNKNOWN)`, `CURRENCY / AMMO (I32)`, `FLOAT / TIMER (F32)`, and `QUICK DECREASED`.
- **Custom Formula / Transform Scanner:** `Scaled x10/x100/x1000 (I32)`, `Big-Endian I32`, `Big-Endian F32`, `Linear (A*v + B)`, and `XOR Constant (Hex)`.
- **Uncapped Disk Snapshots:** Streams full Unknown Initial RAM snapshots to disk (`.bvsnap`) for bars with no visible numbers or XOR-encrypted values, with optional **Skip unpaged memory** for huge UE5 games and **Scan Mapped Memory** for older native C++ titles.
- **3. Smart Verify:** Jitter detection (`JITTER HUD`), UE5 `BaseValue`/`CurrentValue` attribute pair detection (`UE5 ATTR PAIR`), and causal mirror clustering that identifies the `REAL SOURCE` driving linked HUD copies and lets you hide fakes in one click.
- **4. Smart Bisect:** Interactive binary search across 2 to 500 candidates with live backup/restore, undo, and cancel.
- **Engine Symbol Find:** Searches loaded runtime metadata (`UProperty`, `MonoField`, `Il2CppField`) by stat name and optionally pairs symbols with live values.

### Cheat Table, Watchdog & Persistence (`02 CHEAT TABLE`)
- Live value editing and background freeze watchdog with configurable loop interval (`15-1000 ms`) and **Safe Freeze Watchdog** out-of-bounds protection.
- Exact read-modify-write bitfield support for packed Unreal bools (preserves neighboring flags).
- Session **Undo Write** and **Restore All** memory edit history.
- Per-stat global hotkeys with `Toggle Freeze`, `Set Value`, and `Add Step (+N)` actions.
- Group organization, group filtering, multi-select actions, and right-click context menus.
- **Auto Persist:** Climbs to active UE4/UE5 or custom root anchors first (zero debugger attach), or falls back to hardware write breakpoint (`DR0` / `PAGE_GUARD`) + `Iced` inline code cave hook.
- **Heal All** and batch **Make All Portable** with live progress and ETA.
- Shareable **`.btt`** tables (scrubs volatile runtime addresses and freezes on export) plus **Cheat Engine `.CT` (v45 XML)** import/export with native pure-ASM `<AssemblerScript>` execution.

### Borderless In-Game Overlay & Global Hotkeys
- Press `Insert` (customizable) while attached to a Borderless Windowed game to pop ByteTools on top with a floating **Opacity Bar** (`30%` to `100%`, collapsible, auto-flips above window near bottom of screen).
- Automatically turns off and restores `100%` opacity if you alt-tab to another app or detach.
- Global in-game scan hotkeys (`Unknown Initial`, `Increased`, `Decreased`, `Changed`, `Unchanged`, `Reset Scan`) with optional start/finish audio beeps.

---

## Quick Start

### Option 1: Download a Release
1. Grab the latest build from the [Releases page](https://github.com/V0idpool/ByteTools-Modding-Engine/releases).
2. Extract it to a normal folder (like `Desktop\ByteTools` or `Documents\ByteTools`).
3. Run `ByteTools Modding Engine.exe`.

> **Tip:** Run ByteTools as **Administrator** if your game runs elevated, or if you plan to use **04 CODE LAB** (`Find Writes / Accesses`), `AUTO PERSIST` code hooks, or global hotkeys over elevated games.

---

## Building From Source

### Requirements
- Windows 10/11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (Windows Desktop)
- Visual Studio 2022 (17.14+) or newer if building from an IDE (NuGet restores `Iced` `1.22.0` automatically)

### Option 1: Command Line
```powershell
git clone https://github.com/V0idpool/ByteTools-Modding-Engine.git
cd ByteTools-Modding-Engine
dotnet build "ByteTools Modding Engine.csproj" -c Release -r win-x64 /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true --output "C:\Yourfolder"
```

> The compiled binary outputs to bin\Release\net10.0-windows\win-x64\ByteTools Modding Engine.exe

### Option 2: Visual Studio

1. Clone or download the repo and open ByteTools Modding Engine.slnx.
2. Restore NuGet packages (Iced 1.22.0).
3. Set the configuration to Release / x64 and build (Ctrl+Shift+B). The x64 build handles both 64-bit and 32-bit WOW64 games.

### Optional: Build the Opt-In VEH Debugger DLLs
> By default, ByteTools **never injects DLLs** into your game. If you hit a single-player game that crashes or blocks Windows `DebugActiveProcess` when using **04 CODE LAB**, you can opt into VEH debugging in **07 SETTINGS -> DEBUGGER (VEH)**:
> 1. Make sure Visual Studio's **Desktop development with C++** workload is installed.
> 2. Run `Native\ByteToolsVEH\build_veh.bat` to compile `ByteToolsVeh64.dll` and `ByteToolsVeh32.dll` in the same directory as the bat file.
> 3. Place both DLLs next to `ByteTools.exe`.

---

## Game Modding & Reverse-Engineering Workflows

Common workflows you can run straight out of ByteTools without injecting a mod loader:

### 1. Live Unreal Engine 4/5 Modding & SDK / .USMAP Dumping (No DLL Injection)
Most UE4/UE5 modders start by dropping a proxy DLL into the game folder just to inspect objects or dump mappings. ByteTools lets you browse, edit, and dump Unreal metadata externally:
1. Attach to your UE4/UE5 game and open **03 DISSECTOR -> UE OBJECT TREE** (click **INIT / PROBE UE** if it did not auto-initialize on attach).
2. Click **`[UE:Pawn]`**, **`[GWorld]`**, or **`[GEngine]`** to open the live hierarchy.
3. Expand components on your active character (such as `CharacterMovement`, `CameraComponent`, `AbilitySystemComponent`, or custom gameplay components).
   - Always edit your live spawned instance (usually ending in `_C_2147...`), not the `Default__...` Class Default Object (CDO).
4. Use **FIND / NEXT** to jump to gameplay properties like movement speed, jump velocity, gravity scale, FOV, or packed bool flags (`bCanBeDamaged`, `bHidden`, etc.).
5. Select any property and click **ADD POINTER CHAIN** to save it as a portable entry in **02 CHEAT TABLE**, or click **DUMP CLASS .H** to export its C++ class header.
6. Need full SDK headers or mappings for FModel / UAssetGUI? Open **06 DUMPER** and click **DUMP UE SDK (.H)** or **DUMP .USMAP**.

### 2. Writing Conditional Gameplay Mods (Player vs. Enemy)
When a single game function updates both your character and enemies (like a shared damage or speed function), a plain NOP breaks enemies too. Here is how to build a clean conditional mod in ByteTools:
1. In **04 CODE LAB**, run **FIND WRITES / ACCESSES** on your player's stat to capture the shared instruction and its base register (for example, `rcx`).
2. Click **INSPECT BASE STRUCT** to open your player's struct in **03 DISSECTOR**.
3. Find an enemy's instance address (via a quick scan or `GObjects` search), paste it into **COMPARE 2ND**, and click **COMPARE**.
4. Turn on **DIFF ONLY** to hide identical fields and spot an identifying offset like `TeamID`, `Faction`, or `IsPlayer` (for example, `+0x10` is `1` on Player and `0` on Enemy).
5. Go back to **04 CODE LAB**, select the captured instruction, and click **AOB TEMPLATE**.
6. Add a compare check inside `newmem:` (like `cmp dword ptr [rcx+0x10], 1` / `jne code`) followed by your custom behavior, then click **ENABLE SCRIPT** to test it live.
7. Save it into a shareable `.btt` or `.CT` table so anyone can toggle your mod with one click or a hotkey.

### 3. Changing Game Mechanics with 1-Click Code Patches
If you want to remove a mechanic completely (disable stamina drain, remove weapon sway, stop a timer, or force a fixed value):
1. Trace the address in **04 CODE LAB** using **FIND WRITES / ACCESSES**.
2. Inspect **DISASSEMBLY CONTEXT** on the bottom-left (8 instructions before and 6 after `>>`) to confirm what the instruction actually does.
3. Click **NOP INSTRUCTION** to wipe the instruction out, or enter a value and click **FORCE OVERRIDE CAVE** to inject a near-2GB x64 code cave that forces `[BaseReg+Offset]` to your value.
4. Click **RESTORE PATCHES** anytime to put the exact original bytes back and free the cave.

### 4. Extracting Structs, Offsets & Signatures for External / C++ / C# Mods
If you are building your own mod, trainer, or external tool and need clean types, offsets, and signatures:
- **Padded Struct Export:** Inspect any struct in **03 DISSECTOR** and click **COPY C++** or **COPY C#** to copy a padded struct definition that automatically merges your named Cheat Table fields.
- **AOB Signatures:** Select any instruction in **04 CODE LAB** and click **SEND TO ROOT ANCHOR** (or click **CAPTURE STAT** in **05 PTR & AOB**) to generate a ready-to-use wildcard byte signature.
- **Multi-Restart Pointer Chains:** Use **05 PTR & AOB** to climb pointers on Run 1, click **SAVE .BTPTR MAP**, restart the game, and click **COMPARE .BTPTR MAP** to filter out dead paths until only true static chains remain.
- **Root Anchor Caves:** If no static pointer chain exists, hook a player tick instruction once via **INSTALL ROOT ANCHOR** to capture the live base pointer into `[CAVE:name]`.

### 5. Preparing a Game Binary for Ghidra, IDA, or x64dbg
Many modern games are packed, encrypted on disk, or use ASLR rebasing that makes static analysis annoying. Use **06 DUMPER** to grab a clean snapshot from live RAM:
1. Select the main game `.exe` or a target `.dll` from **LOADED MODULES** (double-click any row).
2. Leave **Fix PE section layout** and **Rebase ImageBase to runtime base** turned on, then click **DUMP PE MODULE**. ByteTools reads page-by-page (zero-filling guard/unreadable pages safely) and rebuilds the PE headers so Ghidra, IDA, and x64dbg load it with matching runtime addresses.
3. Click **DUMP ENGINE REPORT** to export a `.txt` sheet containing the executable SHA-256 prefix, detected engine, UE `GNames` / `GObjects` RVAs, live anchor addresses, and the full module map.
4. Use **DUMP STRINGS** (with **Include UTF-16LE** enabled for Unreal `FString`s) and a keyword filter to quickly locate debug strings, class names, or asset paths with their exact memory addresses.

---

## 03 Dissector (Raw Struct Spy, C++/C# Export & UE Object Tree)

**03 DISSECTOR** has two modes at the top bar: **RAW STRUCT SPY** and **UE OBJECT TREE**.

### Mode 1: Raw Struct Spy, Side-by-Side Compare & C++/C# Export
Games usually store related stats right next to each other in the same struct (Health, Max Health, Stamina, Level, TeamID, Gold). Once you find one real stat, you can map the rest here in seconds:
1. Click **INSPECT STRUCT** from **01 EASY FINDER**, **DISSECTOR** from **02 CHEAT TABLE**, **INSPECT BASE STRUCT** from **04 CODE LAB**, or type any hex address / anchor (`[GEngine]`, `[UE:Pawn]`, `[CAVE:base]`) and click **INSPECT**.
2. Leave **LIVE WATCH** on. The grid refreshes live with `OFFSET`, `ADDRESS`, `HEX BYTES`, `INT32`, `FLOAT`, `DOUBLE`, `POINTER / STRING`, `2ND STRUCT (I32 / F32)`, `CMP`, and `HINT` (`VTABLE`, `OBJECT PTR`, `UE5 ATTR PAIR`, `ASCII`).
3. Do something in-game (sprint, take a hit, spend money). Any offset that changes highlights in **amber**.
4. Use `-0x40` / `+0x40` to shift the base address, double-click any pointer row (or click **FOLLOW POINTER**) to drill into child objects, and click **BACK** to return.
5. Select any row and click **ADD ROW AS FLOAT**, **ADD ROW AS INT32**, or **ADD ROW AS DOUBLE** to send it to your Cheat Table.
6. **1-Click C++ / C# Struct Export:** Click **COPY C++** or **COPY C#** to copy a padded, ready-to-compile struct (`uint8_t pad_...` for C++, `[StructLayout(LayoutKind.Explicit)]` for C#). Any named Cheat Table entries inside the inspected address range get pulled in automatically with their exact names, types, and offsets.

**Side-by-Side 2nd Struct Compare (Player vs. Enemy):**
1. Inspect your Player struct base address in the primary box.
2. Paste an Enemy struct base address (or 2nd item slot) into **COMPARE 2ND** and click **COMPARE**.
3. Matching offsets highlight **green (`SAME`)** and different offsets highlight **amber (`DIFF`)**.
4. Turn on **DIFF ONLY** to hide identical fields and spot `TeamID`, `Faction`, or `IsPlayer` flags right away. Click **CLEAR CMP** when done.

### Mode 2: UE Object Tree (Native C# UE4/UE5 Reflection)
For Unreal Engine 4 and 5 games, you don't even have to memory-scan to find flags, components, or attributes:
1. Switch to **UE OBJECT TREE** (if it wasn't initialized on attach, click **INIT / PROBE UE**).
2. Click one of the quick root buttons: **`[GEngine]`**, **`[GWorld]`**, or **`[UE:Pawn]`** (or type a custom hex address/expression and click **OPEN TREE**).
3. Expand objects, pointers, arrays, and structs in the live hierarchy tree.
4. Use **FIND / NEXT** (top-left filter box) to jump straight to any loaded property name (like `bCanBeDamaged`, `bHidden`, `Health`, `AbilitySystemComponent`).
5. **Searching `GObjects`:** Type a class or object name (like `Character`, `Ability`, `PlayerController`) into the bottom search box, click **FIND UOBJECT**, pick an instance from the dropdown, and click **OPEN UOBJECT**.
6. **Editing Values & Bitfields:** Select any editable node, type the new value (`0` / `1` for bools, or a number) into the edit box, and click **SET / FLIP** (writes are guard-page-safe and recorded in Undo History).
7. **Saving to Your Profile Permanently:** Select any property or bool bitfield (when opened from `[UE:Pawn]`, `[GWorld]`, or `[GEngine]`) and click **ADD POINTER CHAIN**. ByteTools saves the exact `BitIndex`, `BitMask`, `ReflectionPath`, and anchored pointer chain straight into **02 CHEAT TABLE**. From there, you can freeze it or bind a hotkey, click **SAVE GAME TABLE**, and it will auto-heal and apply every time you restart the game. No need to run Auto Persist or Make All Portable on it.
8. **Single-Class Header Export:** Select any `UObject` or `UStruct` node and click **DUMP CLASS .H** to copy and save its C++ struct/class header with inheritance, offsets, bitfield notes, and padding.
9. Click **OPEN RAW SPY** anytime to jump from a selected UE object into the Raw Struct Spy view.

---

## 04 Code Lab (What Writes/Accesses, NOP/Caves & Auto Assembler Studio)

**04 CODE LAB** is the live x86/x64 debugger and script workbench powered by `Iced`. Supports both **64-bit (`x64`) and 32-bit (`x86` WOW64)** games.

### Live Code Inspector (Find What Writes / Accesses)
1. Paste an address into **Target Hex** (or click **FIND WRITER / TRACE** from **01 EASY FINDER** or **02 CHEAT TABLE**).
2. Pick **Writes Only** or **Reads & Writes**, set the watch duration (`3-120 SEC`), and click **FIND WRITES / ACCESSES** (click **STOP** anytime to finish early).
3. Trigger the stat in-game (take damage, spend gold, fire a weapon).
4. Captured instructions appear live with hit counts, `Module+RVA`, Intel disassembly, raw bytes, and detected base register + offset.
5. Click any captured instruction to view **DISASSEMBLY CONTEXT** on the bottom-left:
   - Shows **8 instructions before and 6 after** the triggering line (`>>`) so you can spot math or decryption instructions (like `xor eax, edx` or `subss xmm0, xmm1`) right above the write.
   - Displays a full **CPU Register Snapshot** (`RAX..R15` or `EAX..EDI`) from the last hit.

### 1-Click Code Patching (All Restorable)
Select any captured instruction in **CAPTURED GAME INSTRUCTIONS**:
- **NOP INSTRUCTION:** Replaces the instruction with `0x90` NOPs (instant "no decrease" / infinite ammo / god mode on single-owner writers) on both x86 and x64.
- **FORCE OVERRIDE CAVE:** Type a number next to the button and click it to inject a near-2GB x64 cave that relocates the stolen bytes via `Iced` `BlockEncoder` and forces `[BaseReg+Offset]` to your value.
- **INSPECT BASE STRUCT:** Opens the instruction's captured base pointer straight in **03 DISSECTOR**.
- **SEND TO ROOT ANCHOR:** Creates a 16-byte AOB signature at the instruction and sends it + the base register straight to **05 PTR & AOB**.
- **RESTORE PATCHES (N):** Patches back the exact original bytes and frees every override cave.

### Auto Assembler Script Studio (Native `.CT` Scripts)
Write, load, and run Cheat Engine-style `[ENABLE]` / `[DISABLE]` scripts natively on x86 and x64:
- **AOB TEMPLATE:** Auto-generates a ready-to-edit AOB injection skeleton from whichever instruction you selected above.
- **LOAD SELECTED .CT:** Pulls a script from your Cheat Table or opens a `.cea`, `.txt`, or `.CT` file.
- **ENABLE SCRIPT / DISABLE SCRIPT:** Resolves AOBs, allocates near-2GB caves, assembles instructions with `Iced`, and restores exact original bytes + frees caves on disable.
- **Supported directives & instructions:** `aobscanmodule`, `aobscan`, `alloc`, `globalalloc`, `dealloc`, `label`, `define`, `registersymbol`, `unregistersymbol`, `assert`, `readmem`, `db`/`dw`/`dd`/`dq`, `nop`, `(float)`/`(double)`/`(int)`/`#` immediates, `mov`, `cmp`, `add`, `sub`, `xor`, `and`, `or`, `inc`, `dec`, `push`, `pop`, `jmp`, `je`/`jz`/`jne`/`jnz`/`jg`/`jge`/`jl`/`jle`/`ja`/`jae`/`jb`/`jbe`, `call`, `ret`, `movss`/`movsd`, `addss`/`subss`/`mulss`/`divss`, and `addsd`/`subsd`/`mulsd`/`divsd`.

---

## 05 Pointer Climber, .BTPTR Pointermaps, Root Anchors & AOB

### Automatic Pointer Climber & Multi-Restart `.btptr` Pointermaps
For non-Unreal games where a single pointer climb returns hundreds or thousands of candidate chains:
1. Find your stat on Run 1, enter its address (auto-filled when selected in **02 CHEAT TABLE**), set depth (`1-8 LVL`) and max offset (`256-32768 B`), and click **CLIMB POINTERS**.
2. Click **SAVE .BTPTR MAP** to save Run 1's candidate chains to `%LocalAppData%\ByteTools\Pointermaps\`.
3. Restart the game, find the same stat's new address, paste it into the target box, and click **COMPARE .BTPTR MAP** (pick your Run 1 `.btptr` file).
4. ByteTools tests every saved chain against the restarted process and keeps only the chains that still resolve to the new address. Two runs usually cut thousands of chains down to 3-10 solid static paths.
   - *(If you are detached, clicking **COMPARE .BTPTR MAP** lets you select two `.btptr` files to intersect them offline.)*
5. Click **BIND TO STAT** to attach the surviving chains to your selected Cheat Table entry.

### Custom Root Anchor Caves
If a game has no static pointer path to a player object, hook a player tick instruction once:
1. Give it a name (like `base` or `player`), paste its hex AOB pattern (or click **SEND TO ROOT ANCHOR** from **04 CODE LAB**), and pick which register holds the base pointer.
2. Click **INSTALL ROOT ANCHOR**. ByteTools allocates a near-2GB cave, relocates the stolen bytes with `Iced`, captures the live base pointer, and exposes `[CAVE:base]` to the Pointer Climber.
3. Click **CLEAR CAVES** to patch back original bytes and free all custom root caves.

### AOB Signature Scanner
- Pick a module (or `[ALL MEMORY]`), enter a hex pattern with `??` wildcards (`48 8B 05 ?? ?? ?? ?? F3 0F 10`), and click **SCAN AOB**.
- Click **CAPTURE STAT** to grab a 16-byte signature from the selected Cheat Table stat, or **ADD TO STATS** to add matched addresses to your table.

---

## 06 Game & Memory Dumper (PE, Strings, UE SDK .H & .USMAP)

Built for inspecting a running game in Ghidra, x64dbg, IDA, FModel, UAssetGUI, or a C++ IDE, all externally with zero DLL injection.

- **DUMP PE MODULE:** Pick the main `.exe` or any loaded `.dll` from the dropdown (or double-click a row in **LOADED MODULES**) and click **DUMP PE MODULE**.
  - Reads page-by-page so unreadable/guard pages get zero-filled instead of aborting the dump.
  - **Fix PE section layout (Ghidra / x64dbg / IDA):** Aligns `PointerToRawData` and `SizeOfRawData` to the virtual memory layout so disassemblers load it cleanly.
  - **Rebase ImageBase to runtime base:** Updates the PE header `ImageBase` to match the live runtime address.
- **DUMP ENGINE REPORT:** Exports a `.txt` report with executable path, SHA-256 prefix, detected engine, UE4/UE5 `GNames` / `GObjects` RVAs, live `UE:*` anchor addresses, memory totals, and the full module base/size table.
- **DUMP UE SDK (.H):** Walks `GObjects` externally and exports `SDK_Globals.h` (module-relative `GNames`, `GObjects`, `GWorld`, and `GEngine` offsets), `SDK_Structs.h`, and `SDK_Classes.h` with offsets, inheritance, and padding.
- **DUMP .USMAP:** Exports an Unreal Engine `.usmap` mapping file straight from live RAM for asset tools like **FModel** and **UAssetGUI**.
- **DUMP STRINGS:** Extracts printable ASCII and (optionally) **Include UTF-16LE (Unreal FString)** strings with exact addresses and module labels. Add a keyword filter and minimum length (`3-32 CHR`) to keep output clean.
- **DUMP RAW .BIN:** Enter any hex base address and size (`4-65536 KB`) to dump a raw memory slice to `.bin`.
- **OPEN DUMPS DIR:** Opens your local dumps folder in Windows Explorer.

---

## Easy Mode vs. Pro Mode

At the bottom of the left navigation rail is the **PRO MODE** toggle:

- **Easy Mode (PRO MODE Off):** Shows only `01 EASY FINDER`, `02 CHEAT TABLE`, and `07 SETTINGS`. Good if you just want to find health/gold/ammo, freeze it, or load someone's `.btt` / `.CT` table without extra reverse-engineering tabs in the way.
- **Pro Mode (PRO MODE On):** Unlocks `03 DISSECTOR`, `04 CODE LAB`, `05 PTR & AOB`, and `06 DUMPER` for UE4/UE5 object tree browsing, raw struct inspection, side-by-side struct compare, C++/C# struct export, live disassembly, NOP/cave patching, `.CT` Auto Assembler scripts, `.btptr` pointermaps, AOB scanning, PE/string dumping, and external UE SDK / `.usmap` dumping.

---

## In-Game Overlay & Global Scan Hotkeys

If you play in **Borderless Windowed** mode, you do not have to alt-tab back and forth just to scan or tweak values.

### Borderless Overlay Mode
1. Attach to your running game first (overlay mode only activates while attached to a game).
2. While in-game, press your **Overlay Toggle** hotkey (default: `Insert`).
3. ByteTools pops to `TopMost` at your saved opacity and spawns a compact floating **Opacity Bar** right below the window (if you drag ByteTools near the bottom of your monitor, the bar automatically flips above the window so it never goes off-screen).
4. Drag the slider to adjust transparency (`30%` to `100%`), or click **HIDE OPACITY SETTINGS** / **SHOW OPACITY SETTINGS** to collapse the bar down to a thin strip.
5. Press `Insert` again to send ByteTools back behind your game. If you alt-tab to another app (like Chrome or Discord) or detach from the game, overlay mode turns off automatically and restores `100%` opacity.

### In-Game Scan Hotkeys (No Alt-Tabbing)
You can run Unknown Initial and relative filter scans right from your keyboard while playing. Default bindings (all customizable in **07 SETTINGS -> HOTKEYS**):

| Action | Default Hotkey | What It Does |
| :--- | :--- | :--- |
| **Overlay Toggle** | `Insert` | Pops ByteTools over your borderless game with the floating opacity bar |
| **Unknown Initial Scan** | `Ctrl+Num0` | Takes a full uncapped RAM snapshot to disk |
| **Increased Value** | `Ctrl+Num+` | Filters for values that went up since the last pass |
| **Decreased Value** | `Ctrl+Num-` | Filters for values that went down since the last pass |
| **Changed Value** | `Ctrl+Num*` | Filters for any value that changed (best for XOR-encrypted stats) |
| **Unchanged Value** | `Ctrl+Num/` | Filters out constantly ticking junk while your stat sits still |
| **Reset Scan** | `Ctrl+Delete` | Clears the current scan so you can start a fresh one |

If **Play subtle audio cue when a hotkey triggers** is enabled in **07 SETTINGS -> HOTKEYS**, you get a short beep when a scan starts and a higher beep when it finishes, so you know when to move again in-game.

---

## 01 Easy Finder (Scanning, Formulas, Smart Verify & Smart Bisect)

### Step 1: Attach to Your Game
1. Launch your single-player game and load into actual gameplay.
2. Pick the game from the top process dropdown (click **REFRESH** if you just opened it) and click **ATTACH GAME**.
   - For Unreal Engine games with a launcher stub, ByteTools automatically finds and attaches to the real `-Win64-Shipping` / `-WinGDK-Shipping` process.
   - If the game is UE4/UE5 and **Auto-Anchor Unreal Engine** is enabled, ByteTools resolves `GWorld`, `GEngine`, `LocalPlayer`, and UE reflection automatically on attach.
   - If you already have a saved profile for that game, ByteTools auto-loads and heals your saved stats right away.

### Quick Scan Presets
Click a preset chip at the top of **GUIDED STAT FINDER** to configure the scanner in one click:
- **EXACT NUMBER:** Turns on `AUTO TYPE (EASY)` and scans `Int32`, `ScaledInt32x100`, `ScaledInt32x1000`, `Float`, and `Double` at the same time. Works on ~95% of games.
- **GAME VALUE (UNKNOWN):** Sets `AUTO TYPE (EASY)` + `Unknown Initial` and streams a full uncapped disk snapshot across `I32`, `F32`, and `F64` (best for health/stamina bars with no visible numbers or encrypted stats).
- **CURRENCY / AMMO (I32):** Sets `Int32` + `Exact Value` for whole-number counters.
- **FLOAT / TIMER (F32):** Sets `Float` + `Exact Value` for UE4/UE5 attributes, stamina, cooldowns, and decimals.
- **QUICK DECREASED:** Switches **SCAN FILTER** to `Decreased` between passes.

### Custom Formula / Transform Bar
Some games store stats scaled (`gold * 10`), byte-swapped (Big-Endian on console ports/emulators), linearly shifted (`value * 2 + 1`), or XOR'd with a constant key. Pick a mode in **FORMULA** before clicking **1. FIND VALUE**:
- `None (Standard)`: Normal scanning.
- `Scaled x10 (I32)` / `Scaled x100 (I32)` / `Scaled x1000 (I32)`: Decodes integers stored multiplied by 10, 100, or 1000.
- `Big-Endian I32` / `Big-Endian F32`: Reads byte-swapped 4-byte integers or floats.
- `Linear (A*v + B)`: Fill in **FACTOR A** and **B** to scan for `(value * A) + B`.
- `XOR Constant (Hex)`: Enter the hex key in **XOR KEY HEX** (like `0x5A3F1200`) to decode `raw ^ key`.

### Basic 2-Step Scan
1. (Optional) Type a name in **STAT LABEL / SYMBOL** (like `Health` or `Gold`).
2. Type the number you see on screen into **CURRENT VALUE** and click **1. FIND VALUE** (or press `Enter`).
3. Go back into the game and change that stat (take a hit, spend gold, fire a shot).
4. Enter the new value (or switch **SCAN FILTER** to `Changed`, `Decreased`, `Increased`, or `Unchanged`) and click **2. NEXT FILTER**. Repeat until you have a small list.

### 3. Smart Verify (Killing Fake HUD Copies)
Modern games (especially UE5) often keep 5 to 20 copies of the same stat in RAM: one real source and a bunch of UI/HUD mirrors that snap back when you edit them. When you are down to 80 or fewer hits (or automatically at 15 or fewer if Auto-Verify is on), click **3. SMART VERIFY**:
- **Jitter check:** Rapidly samples candidates to flag animated HUD timers as `JITTER HUD`.
- **UE5 Attribute Pair check:** Detects adjacent `BaseValue` / `CurrentValue` float pairs (`UE5 ATTR PAIR`) and ranks them higher.
- **Causal Mirror Clustering:** Safely nudges each candidate by 1, checks if it snaps back (`HUD FAKE`), and watches if changing it causes other candidates in the list to move with it. If Address A drives 4 other copies, ByteTools marks Address A as **`REAL SOURCE`**, flags the copies as **`MIRROR`**, restores every byte cleanly, and floats the real source to the top.

Click **HIDE FAKES** to clear flagged fakes, mirrors, and jitter rows out of the grid.

### 4. Smart Bisect (When 20 to 500 Addresses Still Look Real)
If you still have a pile of writable candidates and don't know which one is real:
1. Click **4. SMART BISECT**.
2. ByteTools backs up the first half of the candidates, writes a small visible change to them, and opens the **Bisect Bar** above the grid.
3. Check your game:
   - Did the stat change in-game? Click **YES, IT CHANGED**.
   - Nothing happened? Click **NO CHANGE**.
4. ByteTools restores the bytes immediately, cuts the list in half, and repeats. 500 candidates drop to 1 exact address in about 9 clicks.
5. Misclicked? Click **UNDO** to step back, or **CANCEL** anytime to restore everything.

### Right-Click Menu & Extra Easy Finder Actions
Right-click any row (multi-select works too) or use the action bar above the grid:
- **ADD TO TABLE + AUTO PTR** (or double-click): Sends selected row(s) to **02 CHEAT TABLE**.
- **Add & Change Value...**: Sends selected row(s) to **02 CHEAT TABLE** and focuses the value editor right away.
- **TEST NUDGE (-1)**: Runs a quick nudge-and-restore test on just the row(s) you selected.
- **FIND WRITER / TRACE**: Jumps straight to **04 CODE LAB** and watches what game code writes to that address (great for tracing HUD fakes back to the real or encrypted source).
- **INSPECT STRUCT**: Opens **03 DISSECTOR** 64 bytes before the selected address so you can grab neighboring stats.
- **ENGINE SYMBOL FIND**: Searches loaded runtime metadata (UE4/UE5 `UProperty`, Unity Mono/IL2CPP fields) for your stat label. Fill in **CURRENT VALUE** too if you want ByteTools to pair it with live memory.

---

## 02 Cheat Table (Editing, Freezing, Hotkeys & Persistence)

Every stat, UE bitfield, or imported `.CT` script lives in **02 CHEAT TABLE** and auto-saves per game executable.

### Editing, Freezing & Undo Safety
- **SET VALUE:** Writes **NEW VALUE** to the selected stat(s) and records an undo snapshot first. Works on normal numbers and UE bitfields (`0` / `1` or `false` / `true`).
- **TOGGLE FREEZE** (or double-click a row): Locks a stat on the background watchdog loop. For UE bitfields, the watchdog uses read-modify-write on the exact bitmask so neighboring flags never get corrupted. With **Safe Freeze Watchdog** enabled in Settings, ByteTools pauses freeze writes automatically if a value goes out of sanity bounds (like during loading screens or menus). Double-clicking a `.CT` script row toggles the script on/off.
- **UNDO WRITE:** Reverts your last memory write back to its exact original bytes.
- **RESTORE ALL:** Rolls back every memory edit from the current session in reverse order.
- **GROUP / STAT NAME:** Organize big tables into groups (`Player`, `Combat`, `Unreal`) and filter them with the group dropdown above the grid.

### Per-Stat Global Hotkeys
1. Select any stat or `.CT` script row.
2. Click the **HOTKEY** box (`NONE (CLICK)`). When it says `PRESS KEY...`, press your key or combo (`F1`-`F12`, `Num0`-`Num9`, `Ctrl+F1`, `Alt+1`, etc.). Right-click the box or press `Delete`/`Backspace` to clear it.
3. Pick a **HOTKEY ACTION**:
   - `Toggle Freeze`: Freezes/unfreezes the stat in-game (or toggles a `.CT` script on/off).
   - `Set Value`: Writes your saved value on press (great for a 1-key full heal).
   - `Add Step (+N)`: Adds **ADD STEP** to the current value (great for `+1000` gold or `+50` ammo).
4. Click **SAVE INFO/KEY**.

### Persistence Actions (Surviving Restarts)
- **AUTO PERSIST:** Makes a dynamic stat survive deaths, map loads, and full restarts:
  1. If a UE4/UE5 anchor (`UE:LocalPlayer`, `UE:GameInstance`, `UE:GWorld`) or custom Root Cave anchor is active, ByteTools climbs to it first with zero debugger attach.
  2. Otherwise, it attaches a hardware write breakpoint (`DR0`, with automatic `PAGE_GUARD` fallback), waits for you to change the stat once in-game, captures the writing instruction + class VTable, and installs an inline x64 code cave (using `Iced` `BlockEncoder` so RIP-relative instructions relocate cleanly).
- **HEAL ALL:** Re-resolves pointers and live caves after a reload or restart. If a stat has multiple candidate pointer chains, type its current in-game value into **NEW VALUE** and click **HEAL ALL** to keep only the chains that still match.
- **MAKE ALL PORTABLE:** Batch-climbs pointers for every `DYNAMIC` entry in your table with live per-item progress and ETA on the bottom bar. (Entries already showing a green anchor, pointer chain, or code hook are skipped automatically.)
- **FIND WRITER / DISSECTOR / TOGGLE SCRIPT / DELETE:** Quick jumps to **04 CODE LAB**, **03 DISSECTOR**, toggling an imported `.CT` ASM script, or deleting selected rows.

---

## Shareable .BTT Tables & Cheat Engine .CT Support

### Exporting a ByteTools Table (`.btt`)
1. Make your stats persistent first using **AUTO PERSIST**, **MAKE ALL PORTABLE**, **03 DISSECTOR -> UE OBJECT TREE** (**ADD POINTER CHAIN**), or **05 PTR & AOB** pointermaps. Check the **PERSIST** column: `UE ANCHOR`, `CAVE PTR`, `PTR`, `CODE HOOK`, `AOB`, and `CE SCRIPT` work across different PCs. `DYNAMIC` entries are session-only.
2. Click **EXPORT .BTT TABLE**.
3. If your table has a mix of portable and dynamic entries, ByteTools asks if you want to export **only portable entries** so nobody gets dead addresses.
4. Volatile runtime addresses are scrubbed and active freezes are turned off on export so the table resolves fresh and safely on someone else's PC.

### Importing `.btt` or Cheat Engine `.CT` Files
1. Click **IMPORT .BTT / .CT** (on **02 CHEAT TABLE** or **07 SETTINGS**).
2. Pick a `.btt`, `.CT`, or `.json` file.
3. Choose **Merge** or **Replace** if you already have entries loaded.
4. ByteTools installs saved root anchors/caves, heals pointer chains and AOBs, and warns you if the game's executable hash differs from the version the table was built on.

**What `.CT` import/export supports:**
- Recursive Cheat Engine groups and descriptions.
- Static module addresses (`"Game.exe"+1A2B3C`) and multi-level `<Offsets>` pointer chains (automatically converts between CE's bottom-to-top offset order and ByteTools' outer-to-inner order).
- Value types (`Byte`, `2 Bytes`, `4 Bytes`, `8 Bytes`, `Float`, `Double`) and basic hotkeys.
- **Native `<AssemblerScript>` execution:** Pure ASM Auto Assembler scripts can be toggled right from **02 CHEAT TABLE** or edited and run in **04 CODE LAB**. (Scripts with `{$lua}` blocks are safely blocked with a message instead of crashing.)
- Click **EXPORT .CT** anytime to save your table as standard Cheat Engine v45 XML.

---

## Basic Modding Guides (UE5, HUD Fakes & Encrypted Games)

### Modern Unreal Engine 5 Games
1. **Check the UE Object Tree First:** Open **03 DISSECTOR -> UE OBJECT TREE**, click **`[UE:Pawn]`** (or walk `GWorld -> OwningGameInstance -> LocalPlayers[0] -> PlayerController -> AcknowledgedPawn`), and expand your live character's components (`AbilitySystemComponent -> SpawnedAttributes`, `HealthComponent`, etc.). Avoid editing `Default__...` CDOs; always edit your live instance.
2. **Saving Bool Flags (God Mode, Stamina, etc.):** If a bool flag like `bCanBeDamaged` resets after a hit or dodge, click **ADD POINTER CHAIN** to send it to **02 CHEAT TABLE**, set it to `0`, and click **TOGGLE FREEZE**. Save your table and it will auto-heal on every future launch.
3. **Scanning Numeric Stats:** Run 2 normal scan passes until you are under ~80 hits, then click **3. SMART VERIFY** to separate real `UE5 ATTR PAIR` / `REAL SOURCE` addresses from HUD mirrors. If multiple rows still look writable, use **4. SMART BISECT**, then **INSPECT STRUCT** to grab neighboring stats and **AUTO PERSIST** to lock them to `UE:LocalPlayer` / `UE:GameInstance`.

### Scaled, Big-Endian, or Encrypted C++ / RTS Games
1. **Try Formulas First:** Pick `Scaled x10 (I32)` or `Big-Endian` in the **FORMULA** dropdown on **01 EASY FINDER** and scan for your exact value.
2. **Use the Uncapped Unknown Initial Snapshot:** If the value is XOR-encrypted, set **MANUAL TYPE** to `Int32` (with **AUTO TYPE** off) and **SCAN FILTER** to **Unknown Initial**, then click **1. FIND VALUE** (or hit `Ctrl+Num0` in-game).
3. Change the resource in-game, filter **Changed** (`Ctrl+Num*`) instead of Decreased (XOR values jump randomly), then let it sit still and filter **Unchanged** (`Ctrl+Num/`). Repeat until you are under ~50 hits, then run **4. SMART BISECT**.
4. **Trace the Encryption in 04 CODE LAB:** Select the encrypted address (or even the HUD fake that snapped back) and click **FIND WRITER / TRACE**. Click the captured write instruction and check **DISASSEMBLY CONTEXT** to see the `xor` encryption right above the write.
5. **Filter Player vs. Enemy & Inject:** Use **03 DISSECTOR**'s **COMPARE 2ND** box to find a Player vs. Enemy offset, then click **AOB TEMPLATE** in **04 CODE LAB**'s Auto Assembler Studio to write and enable a clean conditional script.

---

## 07 Settings & Saved Profile Vault

Settings are split into 4 tabs across the top bar (**GENERAL**, **SCAN & PERF**, **HOTKEYS**, and **DEBUGGER (VEH)**) with **SAVE SETTINGS** and **CHECK UPDATES** pinned on the right so you can save changes across all tabs at once.

### GENERAL Tab
- **Safe Freeze Watchdog:** Pauses freeze writes automatically if a stat jumps outside sanity bounds (prevents crashes on loading screens and menus).
- **Auto-Verify candidates:** Automatically runs **3. SMART VERIFY** when a scan narrows to 15 or fewer hits.
- **Auto-Climb static pointers:** Runs a background pointer climb automatically whenever you add a stat.
- **Auto-Load and heal saved game profiles:** Automatically loads your table when attaching to a game you have played before.
- **Auto-Anchor Unreal Engine:** Automatically resolves UE4/UE5 `GWorld` / `GEngine` / `LocalPlayer` and reflection on attach.
- **TABLE AUTHOR TAG:** Your handle embedded into exported `.btt` and `.CT` files.

### SCAN & PERF Tab
- **Skip unpaged memory during scans:** Queries resident RAM pages (`QueryWorkingSetEx`) so scanning huge 16-32 GB UE5 games skips swapped/unpaged memory and runs much faster.
- **Scan Mapped Memory:** Includes `MEM_MAPPED` regions during scans (slower, helpful for some older 32-bit / native C++ games).
- **FREEZE LOOP INTERVAL:** How often frozen values are re-checked (`15-1000 ms`, default `50 ms`).
- **SCAN READ BUFFER:** Chunk size per worker thread (`2-16 MB`, default `4 MB`).

### HOTKEYS Tab
- **Enable Global In-Game Hotkeys (F1-F12 / Numpad):** Turns global hotkey polling on or off.
- **Play subtle audio cue when a hotkey triggers:** Plays start/finish audio beeps on hotkey triggers.
- **Global Scan & Overlay Bindings:** Click any box (`OVERLAY TOGGLE`, `UNKNOWN INIT`, `INCREASED`, `DECREASED`, `CHANGED VALUE`, `UNCHANGED`, `RESET SCAN`), press your key combo, and click **SAVE SETTINGS** to apply. Press `Delete` or `Escape` while capturing to clear a binding.

### DEBUGGER (VEH) Tab
- **Opt-In VEH Debugger:** **OFF by default** (zero DLL injection). Only turn this on if a single-player game blocks or crashes when Win32 `DebugActiveProcess` attaches in **04 CODE LAB**. Requires `ByteToolsVeh64.dll` (and `ByteToolsVeh32.dll` for 32-bit games) next to `ByteTools.exe`; the DLL removes its VEH handler and unloads when you click **STOP**.

### Saved Game Profiles & Tables Vault
Sits below the settings tabs and lists every locally saved game profile with engine type, total vs. portable stat count, author, and last played timestamp. Double-click any profile while attached to load it, or use **REFRESH**, **IMPORT .BTT / .CT**, **EXPORT .BTT / .CT**, and **DELETE SELECTED**.

---

## Data Folders & Files

All configs, tables, pointermaps, and dumps live under `%LocalAppData%\ByteTools\`:

| Path | Purpose |
| :--- | :--- |
| `settings.json` | Saved engine, watchdog, overlay opacity, global hotkeys, VEH, and UI settings |
| `Profiles\` | Per-game auto-saved profiles (`<executable>.json`) |
| `Tables\` | Default folder for exported/imported `.btt` and `.CT` cheat tables |
| `Pointermaps\` | Saved `.btptr` multi-restart pointermaps for Run 1 vs. Run 2 comparison |
| `Dumps\` | Default folder for PE dumps, UE SDK `.h` folders, `.usmap` mappings, string dumps, raw `.bin` regions, and engine reports |
| `%TEMP%\ByteToolsScans\` | Temporary `.bvsnap` disk snapshots during Unknown Initial scans (auto-cleaned) |

---

## Troubleshooting

- **"OpenProcess failed (Win32 5)" or "DEBUG ATTACH FAILED":** Right-click `ByteTools.exe` and choose **Run as administrator**. If a single-player game actively blocks `DebugActiveProcess`, build the optional VEH DLLs and turn on **Opt-In VEH Debugger** in **07 SETTINGS -> DEBUGGER (VEH)**.
- **All exact matches snap back when edited:** You found HUD display copies. Run **3. SMART VERIFY**, try **4. SMART BISECT**, or select one and click **FIND WRITER / TRACE** to trace the code writing to it.
- **Scanning a huge 20+ GB game feels slow:** Turn on **Skip unpaged memory during scans** in **07 SETTINGS -> SCAN & PERF** and click **SAVE SETTINGS**.
- **Overlay hotkey does nothing:** Make sure you are attached to a game first (overlay mode is disabled when detached) and that your game is running in **Borderless Windowed** mode, not Exclusive Fullscreen.
- **Loaded `.btt` or `.CT` table shows `LOST` / `UNRESOLVED`:** Click **HEAL ALL** once you are loaded into actual gameplay (not the main menu). If the game patched recently, pointer offsets may have shifted and need a fresh **AUTO PERSIST** or `.btptr` compare.
- **Hotkeys not firing in-game:** Confirm **Enable Global In-Game Hotkeys** is on in **07 SETTINGS -> HOTKEYS**, click **SAVE SETTINGS** (or **SAVE INFO/KEY** for per-stat hotkeys), and run ByteTools as Administrator if the game runs elevated.

---

## Disclaimer

ByteTools | Modding Engine is a free, open-source project built for single-player game modification, memory analysis, and educational reverse-engineering research. Do not use ByteTools in online multiplayer games or to attempt to bypass anti-cheat systems.

This software is provided "as is" under the GNU GPLv3 license with no warranty of any kind. The developer is not responsible for corrupted saves, game crashes, account bans, or any misuse of this software. Use at your own risk.

---

## Links & Support

- **Documentation and Tutorials:** https://v0idpool.github.io/ByteTools-Modding-Engine/
- **GitHub:** https://github.com/V0idpool/ByteTools-Modding-Engine
- **Buy Me a Coffee:** https://buymeacoffee.com/bytetoolsmodengine

If ByteTools saves you time or helps you mod your favorite single-player games, starring the repo, or donating on Buy Me a Coffee helps keep development moving.
