#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;
using Iced.Intel;
using static Iced.Intel.AssemblerRegisters;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class AutoAssemblerRunner : IDisposable
    {
        private sealed class ActiveScript
        {
            public string ScriptId { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
            public Dictionary<string, ulong> AllocatedCaves { get; } = new(StringComparer.OrdinalIgnoreCase);
            public List<(ulong Address, byte[] OriginalBytes)> PatchedSites { get; } = new();
            public HashSet<string> RegisteredSymbols { get; } = new(StringComparer.OrdinalIgnoreCase);
            public List<string> ReservedRangeKeys { get; } = new();
        }

        private sealed class ScriptBlock
        {
            public string TargetName { get; init; } = string.Empty;
            public ulong BaseAddress { get; init; }
            public bool IsCave { get; init; }
            public List<string> Lines { get; } = new();
        }

        private sealed class ByteCodeWriter : CodeWriter
        {
            public readonly List<byte> Bytes = new(128);
            public override void WriteByte(byte value) => Bytes.Add(value);
        }

        private enum MemWidth { Auto, Byte, Word, Dword, Qword }

        private static readonly Regex DirectiveRegex = new(
            @"^(?<cmd>[A-Za-z_][A-Za-z0-9_]*)\s*\((?<args>.*)\)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex ModOffsetRegex = new(
            @"^(?:""(?<mod>[^""]+)""|(?<mod>[A-Za-z0-9_\-\.\s]+?\.(?:exe|dll)))\s*(?<sign>[+-])\s*(?<off>[0-9A-Fa-fxX$]+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex SymOffsetRegex = new(
            @"^(?<sym>[A-Za-z_][A-Za-z0-9_]*)\s*(?<sign>[+-])\s*(?<off>[0-9A-Fa-fxX$]+)$",
            RegexOptions.Compiled);

        private static readonly Dictionary<string, AssemblerRegister64> Regs64 = new(StringComparer.OrdinalIgnoreCase)
        {
            ["rax"] = rax,
            ["rcx"] = rcx,
            ["rdx"] = rdx,
            ["rbx"] = rbx,
            ["rsp"] = rsp,
            ["rbp"] = rbp,
            ["rsi"] = rsi,
            ["rdi"] = rdi,
            ["r8"] = r8,
            ["r9"] = r9,
            ["r10"] = r10,
            ["r11"] = r11,
            ["r12"] = r12,
            ["r13"] = r13,
            ["r14"] = r14,
            ["r15"] = r15
        };

        private static readonly Dictionary<string, AssemblerRegister32> Regs32 = new(StringComparer.OrdinalIgnoreCase)
        {
            ["eax"] = eax,
            ["ecx"] = ecx,
            ["edx"] = edx,
            ["ebx"] = ebx,
            ["esp"] = esp,
            ["ebp"] = ebp,
            ["esi"] = esi,
            ["edi"] = edi,
            ["r8d"] = r8d,
            ["r9d"] = r9d,
            ["r10d"] = r10d,
            ["r11d"] = r11d,
            ["r12d"] = r12d,
            ["r13d"] = r13d,
            ["r14d"] = r14d,
            ["r15d"] = r15d
        };

        private static readonly Dictionary<string, AssemblerRegisterXMM> RegsXmm = new(StringComparer.OrdinalIgnoreCase)
        {
            ["xmm0"] = xmm0,
            ["xmm1"] = xmm1,
            ["xmm2"] = xmm2,
            ["xmm3"] = xmm3,
            ["xmm4"] = xmm4,
            ["xmm5"] = xmm5,
            ["xmm6"] = xmm6,
            ["xmm7"] = xmm7,
            ["xmm8"] = xmm8,
            ["xmm9"] = xmm9,
            ["xmm10"] = xmm10,
            ["xmm11"] = xmm11,
            ["xmm12"] = xmm12,
            ["xmm13"] = xmm13,
            ["xmm14"] = xmm14,
            ["xmm15"] = xmm15
        };

        private readonly MemoryProcess _process;
        private readonly AobScanner _aobScanner;
        private readonly CodeCaveManager _caveManager;
        private readonly object _sync = new();
        private readonly Dictionary<string, ActiveScript> _activeScripts = new();
        private readonly Dictionary<string, ulong> _globalSymbols = new(StringComparer.OrdinalIgnoreCase);

        public AutoAssemblerRunner(MemoryProcess process, AobScanner aobScanner, CodeCaveManager caveManager)
        {
            _process = process;
            _aobScanner = aobScanner;
            _caveManager = caveManager;
        }

        public bool IsScriptActive(string scriptId)
        {
            lock (_sync) return _activeScripts.ContainsKey(scriptId);
        }

        public int ActiveScriptCount
        {
            get { lock (_sync) return _activeScripts.Count; }
        }

        public bool ToggleScript(string scriptId, string scriptName, string scriptText, out bool nowActive, out string message)
        {
            if (IsScriptActive(scriptId))
            {
                bool ok = DisableScript(scriptId, out message);
                nowActive = !ok;
                return ok;
            }

            bool enabled = EnableScript(scriptId, scriptName, scriptText, out message);
            nowActive = enabled;
            return enabled;
        }

        public bool EnableScript(string scriptId, string scriptName, string scriptText, out string message)
        {
            message = string.Empty;
            if (!_process.IsAttached)
            {
                message = "ATTACH TO A GAME FIRST";
                return false;
            }

            if (string.IsNullOrWhiteSpace(scriptText))
            {
                message = "EMPTY AUTO ASSEMBLER SCRIPT";
                return false;
            }

            if (scriptText.Contains("{$lua}", StringComparison.OrdinalIgnoreCase))
            {
                message = "SCRIPT USES {$lua} BLOCKS (LUA RUNTIME NOT SUPPORTED | USE PURE ASM / AOB SCRIPTS)";
                return false;
            }

            DisableScript(scriptId, out _);

            int bitness = _process.Is64Bit ? 64 : 32;
            string enableSection = ExtractEnableSection(scriptText);
            List<string> cleanLines = PreprocessLines(enableSection);

            if (cleanLines.Count == 0)
            {
                message = "NO EXECUTABLE LINES FOUND IN [ENABLE] SECTION";
                return false;
            }

            var state = new ActiveScript { ScriptId = scriptId, Name = scriptName };
            var symbols = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            lock (_sync)
            {
                foreach (var kv in _globalSymbols) symbols[kv.Key] = kv.Value;
            }

            var defines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var declaredLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pendingAllocs = new List<(string Name, nuint Size, string NearExpr)>();
            var pendingAsserts = new List<(string AddrExpr, byte[] Expected)>();
            var bodyLines = new List<string>(cleanLines.Count);

            try
            {
                ulong firstResolvedHint = 0;

                for (int i = 0; i < cleanLines.Count; i++)
                {
                    string line = ApplyDefines(cleanLines[i], defines);
                    Match dm = DirectiveRegex.Match(line);

                    if (dm.Success)
                    {
                        string cmd = dm.Groups["cmd"].Value.ToLowerInvariant();
                        string[] args = SplitArgs(dm.Groups["args"].Value);

                        switch (cmd)
                        {
                            case "define":
                                if (args.Length >= 2)
                                    defines[args[0].Trim()] = string.Join(", ", args.Skip(1)).Trim();
                                continue;

                            case "label":
                                if (args.Length >= 1)
                                    declaredLabels.Add(args[0].Trim());
                                continue;

                            case "registersymbol":
                                if (args.Length >= 1)
                                    state.RegisteredSymbols.Add(args[0].Trim());
                                continue;

                            case "unregistersymbol":
                            case "dealloc":
                            case "globalalloc":
                                if (cmd == "globalalloc" && args.Length >= 2)
                                {
                                    nuint sz = (nuint)Math.Clamp(ParseHexOrDecLong(args[1], 0x1000), 0x100, 0x100000);
                                    string near = args.Length >= 3 ? args[2].Trim() : string.Empty;
                                    pendingAllocs.Add((args[0].Trim(), sz, near));
                                    state.RegisteredSymbols.Add(args[0].Trim());
                                }
                                continue;

                            case "aobscanmodule":
                                if (args.Length < 3)
                                    return FailAndCleanup(state, "INVALID aobscanmodule() SYNTAX", out message);
                                {
                                    string sym = args[0].Trim();
                                    string mod = Unquote(args[1].Trim());
                                    string pat = args[2].Trim();
                                    List<ulong> matches = _aobScanner.FindModulePatternMatches(mod, pat, 4, CancellationToken.None);
                                    if (matches.Count == 0)
                                        return FailAndCleanup(state, $"AOB NOT FOUND IN {mod} ({sym})", out message);
                                    symbols[sym] = matches[0];
                                    if (firstResolvedHint == 0) firstResolvedHint = matches[0];
                                }
                                continue;

                            case "aobscan":
                                if (args.Length < 2)
                                    return FailAndCleanup(state, "INVALID aobscan() SYNTAX", out message);
                                {
                                    string sym = args[0].Trim();
                                    string pat = args[1].Trim();
                                    List<ulong> matches = _aobScanner.ScanAllModulesAsync(pat, 4, null, CancellationToken.None).GetAwaiter().GetResult();
                                    if (matches.Count == 0)
                                        return FailAndCleanup(state, $"AOB NOT FOUND IN MEMORY ({sym})", out message);
                                    symbols[sym] = matches[0];
                                    if (firstResolvedHint == 0) firstResolvedHint = matches[0];
                                }
                                continue;

                            case "alloc":
                                if (args.Length < 2)
                                    return FailAndCleanup(state, "INVALID alloc() SYNTAX", out message);
                                {
                                    string name = args[0].Trim();
                                    nuint sz = (nuint)Math.Clamp(ParseHexOrDecLong(args[1], 0x1000), 0x100, 0x100000);
                                    string near = args.Length >= 3 ? args[2].Trim() : string.Empty;
                                    pendingAllocs.Add((name, sz, near));
                                }
                                continue;

                            case "assert":
                                if (args.Length >= 2 && TryParseByteSequence(args[1], out byte[] expectedBytes))
                                {
                                    pendingAsserts.Add((args[0].Trim(), expectedBytes));
                                }
                                continue;
                        }
                    }

                    bodyLines.Add(line);
                }

                foreach (var (allocName, allocSize, nearExpr) in pendingAllocs)
                {
                    ulong nearHint = firstResolvedHint;
                    if (!string.IsNullOrWhiteSpace(nearExpr) && TryResolveAddressExpression(nearExpr, symbols, out ulong resolvedNear))
                        nearHint = resolvedNear;

                    ulong caveBase = _caveManager.AllocateNearMemory(nearHint, allocSize);
                    if (caveBase < 0x10000UL)
                        return FailAndCleanup(state, $"FAILED TO ALLOCATE CAVE '{allocName}'", out message);

                    state.AllocatedCaves[allocName] = caveBase;
                    symbols[allocName] = caveBase;
                }

                foreach (var (addrExpr, expected) in pendingAsserts)
                {
                    if (!TryResolveAddressExpression(addrExpr, symbols, out ulong assertAddr))
                        return FailAndCleanup(state, $"ASSERT ADDRESS UNRESOLVED: {addrExpr}", out message);

                    byte[]? actual = _process.ReadBytesExact(assertAddr, expected.Length);
                    if (actual is null || !actual.SequenceEqual(expected))
                        return FailAndCleanup(state, $"ASSERT FAILED AT 0x{assertAddr:X} (GAME VERSION MAY DIFFER)", out message);
                }

                var blocks = new List<ScriptBlock>();
                ScriptBlock? currentBlock = null;

                for (int i = 0; i < bodyLines.Count; i++)
                {
                    string line = bodyLines[i];
                    if (line.EndsWith(':') && !line.Contains(' '))
                    {
                        string lblName = line[..^1].Trim();

                        if (state.AllocatedCaves.TryGetValue(lblName, out ulong caveAddr))
                        {
                            currentBlock = new ScriptBlock { TargetName = lblName, BaseAddress = caveAddr, IsCave = true };
                            blocks.Add(currentBlock);
                            continue;
                        }

                        if (!declaredLabels.Contains(lblName) && TryResolveAddressExpression(lblName, symbols, out ulong patchAddr))
                        {
                            currentBlock = new ScriptBlock { TargetName = lblName, BaseAddress = patchAddr, IsCave = false };
                            blocks.Add(currentBlock);
                            continue;
                        }

                        if (currentBlock is not null)
                        {
                            currentBlock.Lines.Add(line);
                            continue;
                        }
                    }
                    else if (line.EndsWith(':') && TryResolveAddressExpression(line[..^1].Trim(), symbols, out ulong exprAddr))
                    {
                        currentBlock = new ScriptBlock { TargetName = line[..^1].Trim(), BaseAddress = exprAddr, IsCave = false };
                        blocks.Add(currentBlock);
                        continue;
                    }

                    if (currentBlock is null)
                        return FailAndCleanup(state, $"INSTRUCTION OUTSIDE ANY ADDRESS/ALLOC BLOCK: {line}", out message);

                    currentBlock.Lines.Add(line);
                }

                if (blocks.Count == 0)
                    return FailAndCleanup(state, "NO CODE/PATCH BLOCKS FOUND IN SCRIPT", out message);

                var assembledPatches = new List<(ScriptBlock Block, byte[] Bytes)>();
                foreach (ScriptBlock blk in blocks.Where(b => !b.IsCave))
                {
                    if (!TryAssembleBlock(blk, bitness, symbols, declaredLabels, out byte[] bytes, out Dictionary<string, ulong> exportedLabels, out string asmErr))
                        return FailAndCleanup(state, $"PATCH BLOCK '{blk.TargetName}': {asmErr}", out message);

                    foreach (var kv in exportedLabels) symbols[kv.Key] = kv.Value;
                    if (bytes.Length > 0)
                        assembledPatches.Add((blk, bytes));
                }

                foreach (ScriptBlock blk in blocks.Where(b => b.IsCave))
                {
                    if (!TryAssembleBlock(blk, bitness, symbols, declaredLabels, out byte[] bytes, out Dictionary<string, ulong> exportedLabels, out string asmErr))
                        return FailAndCleanup(state, $"CAVE BLOCK '{blk.TargetName}': {asmErr}", out message);

                    foreach (var kv in exportedLabels) symbols[kv.Key] = kv.Value;
                    if (bytes.Length > 0 && !_caveManager.WriteAndFlushCave(blk.BaseAddress, bytes))
                        return FailAndCleanup(state, $"FAILED WRITING CAVE '{blk.TargetName}' AT 0x{blk.BaseAddress:X}", out message);
                }

                for (int i = 0; i < assembledPatches.Count; i++)
                {
                    var (blk, patchBytes) = assembledPatches[i];
                    string rKey = $"aa:{scriptId}:{i}";
                    if (!_caveManager.TryReservePatchRange(rKey, blk.BaseAddress, patchBytes.Length, out string conflict))
                        return FailAndCleanup(state, conflict, out message);
                    state.ReservedRangeKeys.Add(rKey);
                }

                foreach (var (blk, patchBytes) in assembledPatches)
                {
                    byte[]? orig = _process.ReadBytesExact(blk.BaseAddress, patchBytes.Length);
                    if (orig is null)
                        return FailAndCleanup(state, $"COULD NOT READ ORIGINAL BYTES AT 0x{blk.BaseAddress:X}", out message);

                    if (!_caveManager.PatchCodeSafe(blk.BaseAddress, patchBytes, out string patchErr))
                        return FailAndCleanup(state, patchErr, out message);

                    state.PatchedSites.Add((blk.BaseAddress, orig));
                }

                lock (_sync)
                {
                    _activeScripts[scriptId] = state;
                    foreach (string sym in state.RegisteredSymbols)
                    {
                        if (symbols.TryGetValue(sym, out ulong addr))
                            _globalSymbols[sym] = addr;
                    }
                }

                message = $"SCRIPT '{scriptName}' ENABLED ({state.AllocatedCaves.Count} CAVE, {state.PatchedSites.Count} PATCH)";
                return true;
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                return FailAndCleanup(state, $"SCRIPT ERROR: {ex.Message}", out message);
            }
        }

        public bool DisableScript(string scriptId, out string message)
        {
            message = string.Empty;
            ActiveScript? state;
            lock (_sync)
            {
                if (!_activeScripts.TryGetValue(scriptId, out state))
                {
                    message = "SCRIPT NOT ACTIVE";
                    return false;
                }
                _activeScripts.Remove(scriptId);
                foreach (string sym in state.RegisteredSymbols)
                    _globalSymbols.Remove(sym);
            }

            RestoreState(state);
            message = $"SCRIPT '{state.Name}' DISABLED & ORIGINAL BYTES RESTORED";
            return true;
        }

        public void DisableAll()
        {
            List<ActiveScript> all;
            lock (_sync)
            {
                all = _activeScripts.Values.ToList();
                _activeScripts.Clear();
                _globalSymbols.Clear();
            }

            for (int i = all.Count - 1; i >= 0; i--)
                RestoreState(all[i]);
        }

        private bool FailAndCleanup(ActiveScript state, string reason, out string message)
        {
            RestoreState(state);
            message = reason;
            return false;
        }

        private void RestoreState(ActiveScript state)
        {
            bool allRestored = true;
            if (_process.IsAttached)
            {
                for (int i = state.PatchedSites.Count - 1; i >= 0; i--)
                {
                    var (addr, orig) = state.PatchedSites[i];
                    if (!_caveManager.PatchCodeSafe(addr, orig, out _))
                        allRestored = false;
                }

                if (allRestored)
                {
                    foreach (ulong caveAddr in state.AllocatedCaves.Values)
                        _caveManager.FreeCaveMemory(caveAddr);
                }
            }

            if (allRestored || !_process.IsAttached)
            {
                for (int i = 0; i < state.ReservedRangeKeys.Count; i++)
                    _caveManager.ReleasePatchRange(state.ReservedRangeKeys[i]);
                state.ReservedRangeKeys.Clear();
            }

            state.PatchedSites.Clear();
            state.AllocatedCaves.Clear();
        }

        private bool TryAssembleBlock(
            ScriptBlock block,
            int bitness,
            Dictionary<string, ulong> symbols,
            HashSet<string> declaredLabels,
            out byte[] assembled,
            out Dictionary<string, ulong> exportedLabels,
            out string error)
        {
            assembled = Array.Empty<byte>();
            exportedLabels = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            error = string.Empty;

            var asm = new Assembler(bitness);
            var localLabels = new Dictionary<string, Iced.Intel.Label>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < block.Lines.Count; i++)
            {
                string ln = block.Lines[i];
                if (ln.EndsWith(':') && !ln.Contains(' '))
                {
                    string lblName = ln[..^1].Trim();
                    if (!localLabels.ContainsKey(lblName))
                        localLabels[lblName] = asm.CreateLabel(lblName);
                }
            }

            var definedLabelPositions = new List<(string Name, Iced.Intel.Label IcedLabel)>();

            for (int i = 0; i < block.Lines.Count; i++)
            {
                string line = block.Lines[i];
                if (line.EndsWith(':') && !line.Contains(' '))
                {
                    string lblName = line[..^1].Trim();
                    Iced.Intel.Label lbl = localLabels[lblName];
                    asm.Label(ref lbl);
                    localLabels[lblName] = lbl;
                    definedLabelPositions.Add((lblName, lbl));
                    continue;
                }

                if (!TryEmitLine(asm, line, bitness, symbols, localLabels, out string lineErr))
                {
                    error = $"Line '{line}': {lineErr}";
                    return false;
                }
            }

            var writer = new ByteCodeWriter();
            bool hasTrailingLabelOnly = block.Lines.Count > 0 && block.Lines[^1].EndsWith(':');
            if (hasTrailingLabelOnly)
                asm.db(Array.Empty<byte>());

            if (!asm.TryAssemble(writer, block.BaseAddress, out string? icedErr, out AssemblerResult res))
            {
                error = icedErr ?? "Iced assembly failed.";
                return false;
            }

            assembled = writer.Bytes.ToArray();

            for (int i = 0; i < definedLabelPositions.Count; i++)
            {
                var (name, lbl) = definedLabelPositions[i];
                ulong rip = res.GetLabelRIP(lbl);
                if (rip >= 0x10000UL)
                    exportedLabels[name] = rip;
            }

            if (hasTrailingLabelOnly)
            {
                string trailingName = block.Lines[^1][..^1].Trim();
                exportedLabels[trailingName] = block.BaseAddress + (ulong)assembled.Length;
            }

            return true;
        }

        private bool TryEmitLine(
            Assembler asm,
            string line,
            int bitness,
            Dictionary<string, ulong> symbols,
            Dictionary<string, Iced.Intel.Label> localLabels,
            out string error)
        {
            error = string.Empty;

            Match dir = DirectiveRegex.Match(line);
            if (dir.Success && dir.Groups["cmd"].Value.Equals("readmem", StringComparison.OrdinalIgnoreCase))
            {
                string[] args = SplitArgs(dir.Groups["args"].Value);
                if (args.Length < 2 || !TryResolveAddressExpression(args[0], symbols, out ulong srcAddr))
                {
                    error = "Could not resolve readmem address.";
                    return false;
                }

                int count = (int)Math.Clamp(ParseHexOrDecLong(args[1], 0), 1, 256);
                byte[]? mem = _process.ReadBytesExact(srcAddr, count);
                if (mem is null)
                {
                    error = $"Failed reading {count} bytes from 0x{srcAddr:X}.";
                    return false;
                }
                asm.db(mem);
                return true;
            }

            int sp = line.IndexOfAny(new[] { ' ', '\t' });
            string mnem = (sp < 0 ? line : line[..sp]).Trim().ToLowerInvariant();
            string opPart = sp < 0 ? string.Empty : line[(sp + 1)..].Trim();

            if (mnem == "db")
            {
                if (!TryParseByteSequence(opPart, out byte[] raw))
                {
                    error = "Invalid db byte list.";
                    return false;
                }
                asm.db(raw);
                return true;
            }

            if (mnem == "dw" || mnem == "dd" || mnem == "dq")
            {
                if (!TryParseDataValues(mnem, opPart, out byte[] raw))
                {
                    error = $"Invalid {mnem} value list.";
                    return false;
                }
                asm.db(raw);
                return true;
            }

            if (mnem == "nop")
            {
                int count = string.IsNullOrWhiteSpace(opPart) ? 1 : (int)Math.Clamp(ParseHexOrDecLong(opPart, 1), 1, 64);
                for (int i = 0; i < count; i++) asm.nop();
                return true;
            }

            if (mnem == "ret")
            {
                asm.ret();
                return true;
            }

            if (IsBranchMnemonic(mnem))
            {
                string target = opPart.Trim();
                if (localLabels.TryGetValue(target, out Iced.Intel.Label localLbl))
                    return EmitBranchLabel(asm, mnem, localLbl, out error);

                if (TryResolveAddressExpression(target, symbols, out ulong absTarget))
                    return EmitBranchAddress(asm, mnem, absTarget, out error);

                error = $"Unresolved jump target '{target}'.";
                return false;
            }

            if (mnem is "push" or "pop" or "inc" or "dec")
            {
                return EmitUnary(asm, mnem, opPart, bitness, symbols, out error);
            }

            string[] ops = SplitArgs(opPart);
            if (ops.Length != 2)
            {
                error = $"Unsupported instruction or operand count: '{line}'";
                return false;
            }

            string dst = ops[0].Trim();
            string src = ops[1].Trim();

            if (mnem is "movss" or "movsd" or "addss" or "subss" or "mulss" or "divss" or "addsd" or "subsd" or "mulsd" or "divsd")
                return EmitSse(asm, mnem, dst, src, bitness, symbols, out error);

            if (mnem is "mov" or "cmp" or "add" or "sub" or "xor" or "and" or "or")
                return EmitBinaryAlu(asm, mnem, dst, src, bitness, symbols, out error);

            error = $"Unsupported mnemonic '{mnem}'.";
            return false;
        }

        private static bool EmitUnary(
            Assembler asm,
            string mnem,
            string op,
            int bitness,
            Dictionary<string, ulong> symbols,
            out string error)
        {
            error = string.Empty;
            if (Regs64.TryGetValue(op, out AssemblerRegister64 r64))
            {
                switch (mnem)
                {
                    case "push": asm.push(r64); return true;
                    case "pop": asm.pop(r64); return true;
                    case "inc": asm.inc(r64); return true;
                    case "dec": asm.dec(r64); return true;
                }
            }

            if (Regs32.TryGetValue(op, out AssemblerRegister32 r32))
            {
                switch (mnem)
                {
                    case "push": asm.push(r32); return true;
                    case "pop": asm.pop(r32); return true;
                    case "inc": asm.inc(r32); return true;
                    case "dec": asm.dec(r32); return true;
                }
            }

            if (TryParseMemoryOperand(op, MemWidth.Dword, bitness, symbols, out AssemblerMemoryOperand mem, out _))
            {
                if (mnem == "inc") { asm.inc(mem); return true; }
                if (mnem == "dec") { asm.dec(mem); return true; }
                if (mnem == "push") { asm.push(mem); return true; }
                if (mnem == "pop") { asm.pop(mem); return true; }
            }

            error = $"Unsupported operand '{op}' for {mnem}.";
            return false;
        }

        private static bool EmitSse(
            Assembler asm,
            string mnem,
            string dst,
            string src,
            int bitness,
            Dictionary<string, ulong> symbols,
            out string error)
        {
            error = string.Empty;
            bool dstIsXmm = RegsXmm.TryGetValue(dst, out AssemblerRegisterXMM xDst);
            bool srcIsXmm = RegsXmm.TryGetValue(src, out AssemblerRegisterXMM xSrc);
            MemWidth defWidth = mnem.EndsWith("sd") ? MemWidth.Qword : MemWidth.Dword;

            if (dstIsXmm && srcIsXmm)
            {
                switch (mnem)
                {
                    case "movss": asm.movss(xDst, xSrc); return true;
                    case "movsd": asm.movsd(xDst, xSrc); return true;
                    case "addss": asm.addss(xDst, xSrc); return true;
                    case "subss": asm.subss(xDst, xSrc); return true;
                    case "mulss": asm.mulss(xDst, xSrc); return true;
                    case "divss": asm.divss(xDst, xSrc); return true;
                    case "addsd": asm.addsd(xDst, xSrc); return true;
                    case "subsd": asm.subsd(xDst, xSrc); return true;
                    case "mulsd": asm.mulsd(xDst, xSrc); return true;
                    case "divsd": asm.divsd(xDst, xSrc); return true;
                }
            }

            if (dstIsXmm && TryParseMemoryOperand(src, defWidth, bitness, symbols, out AssemblerMemoryOperand srcMem, out _))
            {
                switch (mnem)
                {
                    case "movss": asm.movss(xDst, srcMem); return true;
                    case "movsd": asm.movsd(xDst, srcMem); return true;
                    case "addss": asm.addss(xDst, srcMem); return true;
                    case "subss": asm.subss(xDst, srcMem); return true;
                    case "mulss": asm.mulss(xDst, srcMem); return true;
                    case "divss": asm.divss(xDst, srcMem); return true;
                    case "addsd": asm.addsd(xDst, srcMem); return true;
                    case "subsd": asm.subsd(xDst, srcMem); return true;
                    case "mulsd": asm.mulsd(xDst, srcMem); return true;
                    case "divsd": asm.divsd(xDst, srcMem); return true;
                }
            }

            if (srcIsXmm && TryParseMemoryOperand(dst, defWidth, bitness, symbols, out AssemblerMemoryOperand dstMem, out _))
            {
                if (mnem == "movss") { asm.movss(dstMem, xSrc); return true; }
                if (mnem == "movsd") { asm.movsd(dstMem, xSrc); return true; }
            }

            error = $"Unsupported SSE operands: {mnem} {dst}, {src}";
            return false;
        }

        private static bool EmitBinaryAlu(
            Assembler asm,
            string mnem,
            string dst,
            string src,
            int bitness,
            Dictionary<string, ulong> symbols,
            out string error)
        {
            error = string.Empty;

            bool dst64 = Regs64.TryGetValue(dst, out AssemblerRegister64 d64);
            bool src64 = Regs64.TryGetValue(src, out AssemblerRegister64 s64);
            bool dst32 = Regs32.TryGetValue(dst, out AssemblerRegister32 d32);
            bool src32 = Regs32.TryGetValue(src, out AssemblerRegister32 s32);

            if (dst64 && src64)
            {
                switch (mnem)
                {
                    case "mov": asm.mov(d64, s64); return true;
                    case "cmp": asm.cmp(d64, s64); return true;
                    case "add": asm.add(d64, s64); return true;
                    case "sub": asm.sub(d64, s64); return true;
                    case "xor": asm.xor(d64, s64); return true;
                    case "and": asm.and(d64, s64); return true;
                    case "or": asm.or(d64, s64); return true;
                }
            }

            if (dst32 && src32)
            {
                switch (mnem)
                {
                    case "mov": asm.mov(d32, s32); return true;
                    case "cmp": asm.cmp(d32, s32); return true;
                    case "add": asm.add(d32, s32); return true;
                    case "sub": asm.sub(d32, s32); return true;
                    case "xor": asm.xor(d32, s32); return true;
                    case "and": asm.and(d32, s32); return true;
                    case "or": asm.or(d32, s32); return true;
                }
            }

            if (dst64 && TryParseMemoryOperand(src, MemWidth.Qword, bitness, symbols, out AssemblerMemoryOperand sMem64, out _))
            {
                switch (mnem)
                {
                    case "mov": asm.mov(d64, sMem64); return true;
                    case "cmp": asm.cmp(d64, sMem64); return true;
                    case "add": asm.add(d64, sMem64); return true;
                    case "sub": asm.sub(d64, sMem64); return true;
                    case "xor": asm.xor(d64, sMem64); return true;
                    case "and": asm.and(d64, sMem64); return true;
                    case "or": asm.or(d64, sMem64); return true;
                }
            }

            if (dst32 && TryParseMemoryOperand(src, MemWidth.Dword, bitness, symbols, out AssemblerMemoryOperand sMem32, out _))
            {
                switch (mnem)
                {
                    case "mov": asm.mov(d32, sMem32); return true;
                    case "cmp": asm.cmp(d32, sMem32); return true;
                    case "add": asm.add(d32, sMem32); return true;
                    case "sub": asm.sub(d32, sMem32); return true;
                    case "xor": asm.xor(d32, sMem32); return true;
                    case "and": asm.and(d32, sMem32); return true;
                    case "or": asm.or(d32, sMem32); return true;
                }
            }

            if (src64 && TryParseMemoryOperand(dst, MemWidth.Qword, bitness, symbols, out AssemblerMemoryOperand dMem64, out _))
            {
                switch (mnem)
                {
                    case "mov": asm.mov(dMem64, s64); return true;
                    case "cmp": asm.cmp(dMem64, s64); return true;
                    case "add": asm.add(dMem64, s64); return true;
                    case "sub": asm.sub(dMem64, s64); return true;
                    case "xor": asm.xor(dMem64, s64); return true;
                    case "and": asm.and(dMem64, s64); return true;
                    case "or": asm.or(dMem64, s64); return true;
                }
            }

            if (src32 && TryParseMemoryOperand(dst, MemWidth.Dword, bitness, symbols, out AssemblerMemoryOperand dMem32, out _))
            {
                switch (mnem)
                {
                    case "mov": asm.mov(dMem32, s32); return true;
                    case "cmp": asm.cmp(dMem32, s32); return true;
                    case "add": asm.add(dMem32, s32); return true;
                    case "sub": asm.sub(dMem32, s32); return true;
                    case "xor": asm.xor(dMem32, s32); return true;
                    case "and": asm.and(dMem32, s32); return true;
                    case "or": asm.or(dMem32, s32); return true;
                }
            }

            if (TryParseImmediate(src, symbols, out ulong immVal))
            {
                if (dst64)
                {
                    if (mnem == "mov") { asm.mov(d64, immVal); return true; }
                    int imm32 = unchecked((int)immVal);
                    switch (mnem)
                    {
                        case "cmp": asm.cmp(d64, imm32); return true;
                        case "add": asm.add(d64, imm32); return true;
                        case "sub": asm.sub(d64, imm32); return true;
                        case "xor": asm.xor(d64, imm32); return true;
                        case "and": asm.and(d64, imm32); return true;
                        case "or": asm.or(d64, imm32); return true;
                    }
                }

                if (dst32)
                {
                    int imm32 = unchecked((int)immVal);
                    switch (mnem)
                    {
                        case "mov": asm.mov(d32, imm32); return true;
                        case "cmp": asm.cmp(d32, imm32); return true;
                        case "add": asm.add(d32, imm32); return true;
                        case "sub": asm.sub(d32, imm32); return true;
                        case "xor": asm.xor(d32, imm32); return true;
                        case "and": asm.and(d32, imm32); return true;
                        case "or": asm.or(d32, imm32); return true;
                    }
                }

                if (TryParseMemoryOperand(dst, MemWidth.Dword, bitness, symbols, out AssemblerMemoryOperand dMemImm, out MemWidth width))
                {
                    if (width == MemWidth.Byte)
                    {
                        byte b = unchecked((byte)immVal);
                        switch (mnem)
                        {
                            case "mov": asm.mov(dMemImm, b); return true;
                            case "cmp": asm.cmp(dMemImm, b); return true;
                            case "add": asm.add(dMemImm, b); return true;
                            case "sub": asm.sub(dMemImm, b); return true;
                            case "xor": asm.xor(dMemImm, b); return true;
                            case "and": asm.and(dMemImm, b); return true;
                            case "or": asm.or(dMemImm, b); return true;
                        }
                    }
                    else if (width == MemWidth.Word)
                    {
                        short w = unchecked((short)immVal);
                        switch (mnem)
                        {
                            case "mov": asm.mov(dMemImm, w); return true;
                            case "cmp": asm.cmp(dMemImm, w); return true;
                            case "add": asm.add(dMemImm, w); return true;
                            case "sub": asm.sub(dMemImm, w); return true;
                            case "xor": asm.xor(dMemImm, w); return true;
                            case "and": asm.and(dMemImm, w); return true;
                            case "or": asm.or(dMemImm, w); return true;
                        }
                    }
                    else
                    {
                        int d = unchecked((int)immVal);
                        switch (mnem)
                        {
                            case "mov": asm.mov(dMemImm, d); return true;
                            case "cmp": asm.cmp(dMemImm, d); return true;
                            case "add": asm.add(dMemImm, d); return true;
                            case "sub": asm.sub(dMemImm, d); return true;
                            case "xor": asm.xor(dMemImm, d); return true;
                            case "and": asm.and(dMemImm, d); return true;
                            case "or": asm.or(dMemImm, d); return true;
                        }
                    }
                }
            }

            error = $"Unsupported operands: {mnem} {dst}, {src}";
            return false;
        }

        private static bool TryParseMemoryOperand(
            string raw,
            MemWidth defaultWidth,
            int bitness,
            Dictionary<string, ulong> symbols,
            out AssemblerMemoryOperand mem,
            out MemWidth actualWidth)
        {
            mem = default;
            actualWidth = defaultWidth;

            string text = raw.Trim();
            if (text.StartsWith("byte ptr ", StringComparison.OrdinalIgnoreCase))
            {
                actualWidth = MemWidth.Byte;
                text = text[9..].Trim();
            }
            else if (text.StartsWith("word ptr ", StringComparison.OrdinalIgnoreCase))
            {
                actualWidth = MemWidth.Word;
                text = text[9..].Trim();
            }
            else if (text.StartsWith("dword ptr ", StringComparison.OrdinalIgnoreCase))
            {
                actualWidth = MemWidth.Dword;
                text = text[10..].Trim();
            }
            else if (text.StartsWith("qword ptr ", StringComparison.OrdinalIgnoreCase))
            {
                actualWidth = MemWidth.Qword;
                text = text[10..].Trim();
            }

            if (!text.StartsWith('[') || !text.EndsWith(']'))
                return false;

            string inner = text[1..^1].Trim();
            if (string.IsNullOrEmpty(inner)) return false;

            var terms = SplitMemoryTerms(inner);
            AssemblerRegister64? base64 = null;
            AssemblerRegister64? idx64 = null;
            AssemblerRegister32? base32 = null;
            AssemblerRegister32? idx32 = null;
            int scale = 1;
            long disp = 0;

            foreach (var (sign, term) in terms)
            {
                string t = term.Trim();
                int star = t.IndexOf('*');
                if (star > 0)
                {
                    string left = t[..star].Trim();
                    string right = t[(star + 1)..].Trim();
                    int s = int.TryParse(right, out int sv) ? sv : 1;
                    if (Regs64.TryGetValue(left, out AssemblerRegister64 ir64))
                    {
                        idx64 = ir64;
                        scale = s;
                        continue;
                    }
                    if (Regs32.TryGetValue(left, out AssemblerRegister32 ir32))
                    {
                        idx32 = ir32;
                        scale = s;
                        continue;
                    }
                    return false;
                }

                if (Regs64.TryGetValue(t, out AssemblerRegister64 r64))
                {
                    if (base64 is null) base64 = r64;
                    else if (idx64 is null) { idx64 = r64; scale = 1; }
                    else return false;
                    continue;
                }

                if (Regs32.TryGetValue(t, out AssemblerRegister32 r32))
                {
                    if (base32 is null) base32 = r32;
                    else if (idx32 is null) { idx32 = r32; scale = 1; }
                    else return false;
                    continue;
                }

                if (symbols.TryGetValue(t, out ulong symAddr))
                {
                    disp += sign * unchecked((long)symAddr);
                    continue;
                }

                if (TryParseCeHexOrDecimal(t, out long num))
                {
                    disp += sign * num;
                    continue;
                }

                return false;
            }

            AssemblerMemoryOperand rawMem;
            if (base64.HasValue)
            {
                rawMem = idx64.HasValue
                    ? (base64.Value + (idx64.Value * scale) + disp)
                    : (base64.Value + disp);
            }
            else if (base32.HasValue)
            {
                rawMem = idx32.HasValue
                    ? (base32.Value + (idx32.Value * scale) + (int)disp)
                    : (base32.Value + (int)disp);
            }
            else if (idx64.HasValue)
            {
                rawMem = (idx64.Value * scale) + disp;
            }
            else if (idx32.HasValue)
            {
                rawMem = (idx32.Value * scale) + (int)disp;
            }
            else
            {
                rawMem = __[(ulong)disp];
            }

            mem = actualWidth switch
            {
                MemWidth.Byte => __byte_ptr[rawMem],
                MemWidth.Word => __word_ptr[rawMem],
                MemWidth.Dword => __dword_ptr[rawMem],
                MemWidth.Qword => __qword_ptr[rawMem],
                _ => __[rawMem]
            };

            return true;
        }

        private static List<(int Sign, string Term)> SplitMemoryTerms(string inner)
        {
            var list = new List<(int, string)>();
            int sign = 1;
            int start = 0;

            for (int i = 0; i < inner.Length; i++)
            {
                char c = inner[i];
                if (c == '+' || c == '-')
                {
                    if (i > start)
                        list.Add((sign, inner.Substring(start, i - start)));
                    sign = c == '-' ? -1 : 1;
                    start = i + 1;
                }
            }

            if (start < inner.Length)
                list.Add((sign, inner[start..]));

            return list;
        }

        private static bool IsBranchMnemonic(string m) =>
            m is "jmp" or "call" or "je" or "jz" or "jne" or "jnz" or "jg" or "jge" or "jl" or "jle" or "ja" or "jae" or "jb" or "jbe";

        private static bool EmitBranchLabel(Assembler asm, string m, Iced.Intel.Label lbl, out string error)
        {
            error = string.Empty;
            switch (m)
            {
                case "jmp": asm.jmp(lbl); return true;
                case "call": asm.call(lbl); return true;
                case "je": case "jz": asm.je(lbl); return true;
                case "jne": case "jnz": asm.jne(lbl); return true;
                case "jg": asm.jg(lbl); return true;
                case "jge": asm.jge(lbl); return true;
                case "jl": asm.jl(lbl); return true;
                case "jle": asm.jle(lbl); return true;
                case "ja": asm.ja(lbl); return true;
                case "jae": asm.jae(lbl); return true;
                case "jb": asm.jb(lbl); return true;
                case "jbe": asm.jbe(lbl); return true;
                default: error = $"Unsupported branch '{m}'."; return false;
            }
        }

        private static bool EmitBranchAddress(Assembler asm, string m, ulong addr, out string error)
        {
            error = string.Empty;
            switch (m)
            {
                case "jmp": asm.jmp(addr); return true;
                case "call": asm.call(addr); return true;
                case "je": case "jz": asm.je(addr); return true;
                case "jne": case "jnz": asm.jne(addr); return true;
                case "jg": asm.jg(addr); return true;
                case "jge": asm.jge(addr); return true;
                case "jl": asm.jl(addr); return true;
                case "jle": asm.jle(addr); return true;
                case "ja": asm.ja(addr); return true;
                case "jae": asm.jae(addr); return true;
                case "jb": asm.jb(addr); return true;
                case "jbe": asm.jbe(addr); return true;
                default: error = $"Unsupported branch '{m}'."; return false;
            }
        }

        private bool TryResolveAddressExpression(string expr, Dictionary<string, ulong> symbols, out ulong address)
        {
            address = 0;
            string clean = expr.Trim();
            if (string.IsNullOrEmpty(clean)) return false;

            if (symbols.TryGetValue(clean, out address))
                return address >= 0x10000UL;

            Match symOff = SymOffsetRegex.Match(clean);
            if (symOff.Success && symbols.TryGetValue(symOff.Groups["sym"].Value, out ulong symBase))
            {
                long off = ParseHexOrDecLong(symOff.Groups["off"].Value, 0);
                long res = symOff.Groups["sign"].Value == "-" ? unchecked((long)symBase - off) : unchecked((long)symBase + off);
                if (res >= 0x10000L)
                {
                    address = (ulong)res;
                    return true;
                }
            }

            Match modOff = ModOffsetRegex.Match(clean);
            if (modOff.Success)
            {
                string modName = modOff.Groups["mod"].Value.Trim();
                ModuleEntry? mod = _process.GetModule(modName);
                if (mod is null)
                {
                    _process.RefreshModules();
                    mod = _process.GetModule(modName);
                }
                if (mod is not null)
                {
                    long off = ParseHexOrDecLong(modOff.Groups["off"].Value, 0);
                    long res = modOff.Groups["sign"].Value == "-" ? unchecked((long)mod.BaseAddress - off) : unchecked((long)mod.BaseAddress + off);
                    if (res >= 0x10000L)
                    {
                        address = (ulong)res;
                        return true;
                    }
                }
            }

            if (TryParseCeHexOrDecimal(clean, out long rawNum) && rawNum >= 0x10000L)
            {
                address = (ulong)rawNum;
                return true;
            }

            return false;
        }

        private static bool TryParseImmediate(string raw, Dictionary<string, ulong> symbols, out ulong value)
        {
            value = 0;
            string t = raw.Trim();
            if (string.IsNullOrEmpty(t)) return false;

            if (t.StartsWith("(float)", StringComparison.OrdinalIgnoreCase))
            {
                if (float.TryParse(t[7..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
                {
                    value = BitConverter.SingleToUInt32Bits(f);
                    return true;
                }
                return false;
            }

            if (t.StartsWith("(double)", StringComparison.OrdinalIgnoreCase))
            {
                if (double.TryParse(t[8..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                {
                    value = BitConverter.DoubleToUInt64Bits(d);
                    return true;
                }
                return false;
            }

            if (t.StartsWith("(int)", StringComparison.OrdinalIgnoreCase))
            {
                if (long.TryParse(t[5..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long iv))
                {
                    value = unchecked((ulong)iv);
                    return true;
                }
                return false;
            }

            if (symbols.TryGetValue(t, out value))
                return true;

            if (TryParseCeHexOrDecimal(t, out long parsed))
            {
                value = unchecked((ulong)parsed);
                return true;
            }

            return false;
        }

        private static bool TryParseCeHexOrDecimal(string raw, out long value)
        {
            value = 0;
            string t = raw.Trim();
            if (string.IsNullOrEmpty(t)) return false;

            if (t.StartsWith('#'))
                return long.TryParse(t[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

            bool neg = t.StartsWith('-');
            if (neg) t = t[1..].Trim();

            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                t = t[2..];
            else if (t.StartsWith('$'))
                t = t[1..];
            else if (t.EndsWith('h') || t.EndsWith('H'))
                t = t[..^1];

            if (long.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hex))
            {
                value = neg ? -hex : hex;
                return true;
            }

            return false;
        }

        private static long ParseHexOrDecLong(string raw, long fallback) =>
            TryParseCeHexOrDecimal(raw, out long val) ? val : fallback;

        private static bool TryParseByteSequence(string raw, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            string[] tokens = raw.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return false;

            var list = new List<byte>(tokens.Length);
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i].Trim();
                if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) t = t[2..];
                if (!byte.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                    return false;
                list.Add(b);
            }

            bytes = list.ToArray();
            return true;
        }

        private static bool TryParseDataValues(string mnem, string raw, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            string[] tokens = SplitArgs(raw);
            if (tokens.Length == 0) return false;

            var list = new List<byte>(tokens.Length * 8);
            var dummySyms = new Dictionary<string, ulong>();
            Span<byte> scratch = stackalloc byte[8];

            for (int i = 0; i < tokens.Length; i++)
            {
                if (!TryParseImmediate(tokens[i], dummySyms, out ulong v))
                    return false;

                if (mnem == "dw")
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(scratch, unchecked((ushort)v));
                    list.Add(scratch[0]); list.Add(scratch[1]);
                }
                else if (mnem == "dd")
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(scratch, unchecked((uint)v));
                    for (int k = 0; k < 4; k++) list.Add(scratch[k]);
                }
                else
                {
                    BinaryPrimitives.WriteUInt64LittleEndian(scratch, v);
                    for (int k = 0; k < 8; k++) list.Add(scratch[k]);
                }
            }

            bytes = list.ToArray();
            return true;
        }

        private static string ExtractEnableSection(string script)
        {
            string cleaned = Regex.Replace(script, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            cleaned = Regex.Replace(cleaned, @"\{[^\$].*?\}", string.Empty, RegexOptions.Singleline);

            int enableIdx = cleaned.IndexOf("[ENABLE]", StringComparison.OrdinalIgnoreCase);
            int disableIdx = cleaned.IndexOf("[DISABLE]", StringComparison.OrdinalIgnoreCase);

            if (enableIdx >= 0)
            {
                int start = enableIdx + "[ENABLE]".Length;
                return disableIdx > start ? cleaned.Substring(start, disableIdx - start) : cleaned[start..];
            }

            return disableIdx >= 0 ? cleaned[..disableIdx] : cleaned;
        }

        private static List<string> PreprocessLines(string section)
        {
            var lines = new List<string>();
            foreach (string raw in section.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int comment = raw.IndexOf("//", StringComparison.Ordinal);
                string trimmed = (comment >= 0 ? raw[..comment] : raw).Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                    lines.Add(trimmed);
            }
            return lines;
        }

        private static string ApplyDefines(string line, Dictionary<string, string> defines)
        {
            if (defines.Count == 0) return line;
            string result = line;
            foreach (var kv in defines)
            {
                result = Regex.Replace(result, $@"\b{Regex.Escape(kv.Key)}\b", kv.Value, RegexOptions.IgnoreCase);
            }
            return result;
        }

        private static string[] SplitArgs(string raw)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            int bracketDepth = 0;

            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '"') inQuotes = !inQuotes;
                else if (c == '[' && !inQuotes) bracketDepth++;
                else if (c == ']' && !inQuotes && bracketDepth > 0) bracketDepth--;
                else if (c == ',' && !inQuotes && bracketDepth == 0)
                {
                    list.Add(sb.ToString().Trim());
                    sb.Clear();
                    continue;
                }
                sb.Append(c);
            }

            if (sb.Length > 0)
                list.Add(sb.ToString().Trim());

            return list.ToArray();
        }

        private static string Unquote(string s) =>
            s.Length >= 2 && s.StartsWith('"') && s.EndsWith('"') ? s[1..^1] : s;

        public void Dispose() => DisableAll();
    }
}