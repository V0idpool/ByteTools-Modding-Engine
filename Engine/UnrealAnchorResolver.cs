#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class UnrealAnchorResolver
    {
        private readonly struct RipPattern
        {
            public readonly string Pattern;
            public readonly int DispOffset;
            public readonly int InstrLen;

            public RipPattern(string pattern, int dispOffset, int instrLen)
            {
                Pattern = pattern;
                DispOffset = dispOffset;
                InstrLen = instrLen;
            }
        }

        private sealed class UeLayout
        {
            public bool ViaGEngine;
            public ulong RootSlotAddress;
            public ulong RootSlotRva;
            public int ViewportOffset;
            public int WorldInViewportOffset;
            public int GameInstanceOffset;
            public int LocalPlayersOffset;
            public int PlayerControllerOffset;
            public int PawnOffset = -1;
        }

        private static readonly RipPattern[] GWorldPatterns =
        {
            new("48 8B 1D ?? ?? ?? ?? 48 85 DB 74 ?? 41 B0 01", 3, 7),
            new("48 8B 05 ?? ?? ?? ?? 48 8B 88 ?? ?? ?? ?? 48 85 C9 74", 3, 7),
            new("48 8B 1D ?? ?? ?? ?? 48 85 DB 74 ?? 48 8B", 3, 7),
            new("48 8B 0D ?? ?? ?? ?? 48 85 C9 74 ?? E8", 3, 7),
            new("48 8B 05 ?? ?? ?? ?? 48 85 C0 74 ?? 48 8B", 3, 7),
            new("4C 8B 05 ?? ?? ?? ?? 4D 85 C0 74", 3, 7),
            new("48 8B 3D ?? ?? ?? ?? 48 85 FF 74", 3, 7),
            new("48 8B 35 ?? ?? ?? ?? 48 85 F6 74", 3, 7)
        };

        private static readonly RipPattern[] GEnginePatterns =
        {
            new("48 8B 0D ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 01 FF", 3, 7),
            new("48 8B 05 ?? ?? ?? ?? 48 85 C0 74 ?? 48 8B 88", 3, 7),
            new("48 8B 1D ?? ?? ?? ?? 48 85 DB 74 ?? 48 8B 03", 3, 7)
        };

        private static readonly int[] CommonGameInstanceOffsets =
        {
            0x1D8, 0x1D0, 0x1B8, 0x1C0, 0x1C8, 0x180, 0x188, 0x190,
            0x1E0, 0x1E8, 0x1F0, 0x1F8, 0x200, 0x210, 0x220, 0x170
        };

        private static readonly int[] LocalPlayersOffsets = { 0x38, 0x40, 0x30, 0x48 };
        private static readonly int[] PlayerControllerOffsets = { 0x30, 0x38 };

        private readonly MemoryProcess _process;
        private readonly AobScanner _aob;
        private readonly object _sync = new();
        private UeLayout? _layout;

        public bool IsReady
        {
            get { lock (_sync) return _layout is not null; }
        }

        public string Summary
        {
            get
            {
                lock (_sync)
                {
                    if (_layout is null) return string.Empty;
                    string rootTag = _layout.ViaGEngine
                        ? $"GEngine+0x{_layout.RootSlotRva:X}"
                        : $"GWorld+0x{_layout.RootSlotRva:X}";
                    return $"{rootTag} (GI+0x{_layout.GameInstanceOffset:X}, LP+0x{_layout.PlayerControllerOffset:X})";
                }
            }
        }

        public UnrealAnchorResolver(MemoryProcess process, AobScanner aob)
        {
            _process = process;
            _aob = aob;
        }

        public void Reset()
        {
            lock (_sync) _layout = null;
        }

        public Task<bool> DiscoverAsync(CancellationToken ct = default)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = new Thread(() =>
            {
                try { tcs.TrySetResult(DiscoverCore(ct)); }
                catch (OperationCanceledException) { tcs.TrySetResult(false); }
                catch { tcs.TrySetResult(false); }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            worker.Start();
            return tcs.Task;
        }

        private bool DiscoverCore(CancellationToken ct)
        {
            Reset();
            if (!_process.IsAttached || !_process.Is64Bit || ct.IsCancellationRequested) return false;

            string mainName = _process.ProcessName + ".exe";
            ModuleEntry? mainMod = _process.GetModule(mainName) ?? _process.Modules.FirstOrDefault();
            if (mainMod is null || mainMod.Size == 0) return false;

            var validVTables = new HashSet<ulong>();
            var invalidVTables = new HashSet<ulong>();
            var testedSlots = new HashSet<ulong>();

            for (int p = 0; p < GWorldPatterns.Length && !ct.IsCancellationRequested; p++)
            {
                RipPattern pat = GWorldPatterns[p];
                List<ulong> matches = _aob.FindModulePatternMatches(mainMod.Name, pat.Pattern, 48, ct);
                for (int i = 0; i < matches.Count && !ct.IsCancellationRequested; i++)
                {
                    if (!TryResolveRipSlot(matches[i], pat.DispOffset, pat.InstrLen, mainMod, out ulong slot))
                        continue;
                    if (!testedSlots.Add(slot)) continue;

                    if (_process.ReadPointer(slot, out ulong worldPtr) &&
                        TryValidateUWorld(worldPtr, mainMod, validVTables, invalidVTables, out UeLayout? found))
                    {
                        found!.ViaGEngine = false;
                        found.RootSlotAddress = slot;
                        found.RootSlotRva = slot - mainMod.BaseAddress;
                        lock (_sync) _layout = found;
                        return true;
                    }
                }
            }

            testedSlots.Clear();
            for (int p = 0; p < GEnginePatterns.Length && !ct.IsCancellationRequested; p++)
            {
                RipPattern pat = GEnginePatterns[p];
                List<ulong> matches = _aob.FindModulePatternMatches(mainMod.Name, pat.Pattern, 32, ct);
                for (int i = 0; i < matches.Count && !ct.IsCancellationRequested; i++)
                {
                    if (!TryResolveRipSlot(matches[i], pat.DispOffset, pat.InstrLen, mainMod, out ulong slot))
                        continue;
                    if (!testedSlots.Add(slot)) continue;

                    if (_process.ReadPointer(slot, out ulong enginePtr) &&
                        TryValidateGEngine(enginePtr, mainMod, validVTables, invalidVTables, out UeLayout? found))
                    {
                        found!.ViaGEngine = true;
                        found.RootSlotAddress = slot;
                        found.RootSlotRva = slot - mainMod.BaseAddress;
                        lock (_sync) _layout = found;
                        return true;
                    }
                }
            }

            if (!ct.IsCancellationRequested &&
                TryScanWritablePeSections(mainMod, validVTables, invalidVTables, ct, out UeLayout? peLayout))
            {
                lock (_sync) _layout = peLayout;
                return true;
            }

            return false;
        }

        public bool TryResolveAnchor(string anchorKey, out ulong address)
        {
            address = 0;
            UeLayout? layout;
            lock (_sync) layout = _layout;
            if (layout is null || !_process.HasHandle) return false;

            if (!ResolveWorld(layout, out ulong worldPtr)) return false;
            if (anchorKey.Equals("UE:GWorld", StringComparison.OrdinalIgnoreCase))
            {
                address = worldPtr;
                return true;
            }

            if (!_process.ReadPointer(worldPtr + (ulong)layout.GameInstanceOffset, out ulong giPtr) || !IsValidHeapPtr(giPtr))
                return false;
            if (anchorKey.Equals("UE:GameInstance", StringComparison.OrdinalIgnoreCase))
            {
                address = giPtr;
                return true;
            }

            if (!_process.ReadPointer(giPtr + (ulong)layout.LocalPlayersOffset, out ulong lpArray) || !IsValidHeapPtr(lpArray))
                return false;
            if (!_process.ReadPointer(lpArray, out ulong localPlayer) || !IsValidHeapPtr(localPlayer))
                return false;
            if (anchorKey.Equals("UE:LocalPlayer", StringComparison.OrdinalIgnoreCase))
            {
                address = localPlayer;
                return true;
            }

            if (!_process.ReadPointer(localPlayer + (ulong)layout.PlayerControllerOffset, out ulong pc) || !IsValidHeapPtr(pc))
                return false;
            if (anchorKey.Equals("UE:PlayerController", StringComparison.OrdinalIgnoreCase))
            {
                address = pc;
                return true;
            }

            if (anchorKey.Equals("UE:Pawn", StringComparison.OrdinalIgnoreCase))
            {
                int pawnOff = layout.PawnOffset;
                if (pawnOff < 0)
                {
                    ModuleEntry? mainMod = _process.GetModule(_process.ProcessName + ".exe") ?? _process.Modules.FirstOrDefault();
                    if (mainMod is not null)
                    {
                        pawnOff = ProbePawnOffset(pc, mainMod, new HashSet<ulong>(), new HashSet<ulong>());
                        if (pawnOff >= 0) layout.PawnOffset = pawnOff;
                    }
                }

                if (pawnOff >= 0 && _process.ReadPointer(pc + (ulong)pawnOff, out ulong pawn) && IsValidHeapPtr(pawn))
                {
                    address = pawn;
                    return true;
                }
            }

            return false;
        }

        public List<LiveAnchor> GetLiveAnchors()
        {
            var list = new List<LiveAnchor>(4);
            if (!IsReady) return list;

            if (TryResolveAnchor("UE:LocalPlayer", out ulong lp))
                list.Add(new LiveAnchor { Key = "UE:LocalPlayer", Address = lp, Priority = 95 });
            if (TryResolveAnchor("UE:GameInstance", out ulong gi))
                list.Add(new LiveAnchor { Key = "UE:GameInstance", Address = gi, Priority = 90 });
            if (TryResolveAnchor("UE:PlayerController", out ulong pc))
                list.Add(new LiveAnchor { Key = "UE:PlayerController", Address = pc, Priority = 85 });
            if (TryResolveAnchor("UE:GWorld", out ulong gw))
                list.Add(new LiveAnchor { Key = "UE:GWorld", Address = gw, Priority = 80 });

            return list;
        }

        private bool ResolveWorld(UeLayout layout, out ulong worldPtr)
        {
            worldPtr = 0;
            if (!_process.ReadPointer(layout.RootSlotAddress, out ulong rootObj) || !IsValidHeapPtr(rootObj))
                return false;

            if (!layout.ViaGEngine)
            {
                worldPtr = rootObj;
                return true;
            }

            if (!_process.ReadPointer(rootObj + (ulong)layout.ViewportOffset, out ulong vp) || !IsValidHeapPtr(vp))
                return false;
            if (!_process.ReadPointer(vp + (ulong)layout.WorldInViewportOffset, out ulong w) || !IsValidHeapPtr(w))
                return false;

            worldPtr = w;
            return true;
        }

        private bool TryScanWritablePeSections(
            ModuleEntry mainMod,
            HashSet<ulong> validVt,
            HashSet<ulong> invalidVt,
            CancellationToken ct,
            out UeLayout? foundLayout)
        {
            foundLayout = null;
            List<(ulong Start, ulong Size)> sections = ReadWritablePeSections(mainMod.BaseAddress);
            if (sections.Count == 0) return false;

            const int chunkSize = 256 * 1024;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
            try
            {
                for (int s = 0; s < sections.Count && !ct.IsCancellationRequested; s++)
                {
                    var (secStart, secSize) = sections[s];
                    ulong offset = 0;
                    while (offset < secSize && !ct.IsCancellationRequested)
                    {
                        int toRead = (int)Math.Min((ulong)chunkSize, secSize - offset);
                        ulong curBase = secStart + offset;

                        if (_process.ReadBytes(curBase, buffer, toRead, out int read) && read >= 8)
                        {
                            ReadOnlySpan<byte> span = buffer.AsSpan(0, read);
                            int limit = read - 8;
                            for (int i = 0; i <= limit; i += 8)
                            {
                                ulong candidate = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(i, 8));
                                if (!IsValidHeapPtr(candidate)) continue;
                                if (!IsLikelyUObject(candidate, mainMod, validVt, invalidVt)) continue;

                                if (TryValidateUWorld(candidate, mainMod, validVt, invalidVt, out UeLayout? wLayout))
                                {
                                    ulong slot = curBase + (ulong)i;
                                    wLayout!.ViaGEngine = false;
                                    wLayout.RootSlotAddress = slot;
                                    wLayout.RootSlotRva = slot - mainMod.BaseAddress;
                                    foundLayout = wLayout;
                                    return true;
                                }
                            }
                        }

                        offset += (ulong)toRead;
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return false;
        }

        private bool TryValidateGEngine(
            ulong enginePtr,
            ModuleEntry mainMod,
            HashSet<ulong> validVt,
            HashSet<ulong> invalidVt,
            out UeLayout? layout)
        {
            layout = null;
            if (!IsLikelyUObject(enginePtr, mainMod, validVt, invalidVt)) return false;

            const int startOff = 0x680;
            const int probeLen = 0x580;
            byte[]? engBytes = _process.ReadBytesExact(enginePtr + startOff, probeLen);
            if (engBytes is null) return false;

            for (int i = 0; i <= engBytes.Length - 8; i += 8)
            {
                ulong vp = BinaryPrimitives.ReadUInt64LittleEndian(engBytes.AsSpan(i, 8));
                if (!IsValidHeapPtr(vp) || !IsLikelyUObject(vp, mainMod, validVt, invalidVt)) continue;

                byte[]? vpBytes = _process.ReadBytesExact(vp + 0x60, 0x50);
                if (vpBytes is null) continue;

                for (int w = 0; w <= vpBytes.Length - 8; w += 8)
                {
                    ulong worldPtr = BinaryPrimitives.ReadUInt64LittleEndian(vpBytes.AsSpan(w, 8));
                    if (!IsValidHeapPtr(worldPtr)) continue;

                    if (TryValidateUWorld(worldPtr, mainMod, validVt, invalidVt, out UeLayout? found))
                    {
                        found!.ViewportOffset = startOff + i;
                        found.WorldInViewportOffset = 0x60 + w;
                        layout = found;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryValidateUWorld(
            ulong worldPtr,
            ModuleEntry mainMod,
            HashSet<ulong> validVt,
            HashSet<ulong> invalidVt,
            out UeLayout? layout)
        {
            layout = null;
            if (!IsLikelyUObject(worldPtr, mainMod, validVt, invalidVt)) return false;

            byte[]? worldBytes = _process.ReadBytesExact(worldPtr, 0x260);
            if (worldBytes is null) return false;

            var checkedOffsets = new HashSet<int>();

            for (int i = 0; i < CommonGameInstanceOffsets.Length; i++)
            {
                int giOff = CommonGameInstanceOffsets[i];
                if (giOff + 8 > worldBytes.Length) continue;
                checkedOffsets.Add(giOff);

                ulong giPtr = BinaryPrimitives.ReadUInt64LittleEndian(worldBytes.AsSpan(giOff, 8));
                if (TryValidateGameInstance(giPtr, mainMod, validVt, invalidVt, out int lpOff, out int pcOff, out int pawnOff))
                {
                    layout = new UeLayout
                    {
                        GameInstanceOffset = giOff,
                        LocalPlayersOffset = lpOff,
                        PlayerControllerOffset = pcOff,
                        PawnOffset = pawnOff
                    };
                    return true;
                }
            }

            for (int giOff = 0x140; giOff <= worldBytes.Length - 8; giOff += 8)
            {
                if (!checkedOffsets.Add(giOff)) continue;

                ulong giPtr = BinaryPrimitives.ReadUInt64LittleEndian(worldBytes.AsSpan(giOff, 8));
                if (TryValidateGameInstance(giPtr, mainMod, validVt, invalidVt, out int lpOff, out int pcOff, out int pawnOff))
                {
                    layout = new UeLayout
                    {
                        GameInstanceOffset = giOff,
                        LocalPlayersOffset = lpOff,
                        PlayerControllerOffset = pcOff,
                        PawnOffset = pawnOff
                    };
                    return true;
                }
            }

            return false;
        }

        private bool TryValidateGameInstance(
            ulong giPtr,
            ModuleEntry mainMod,
            HashSet<ulong> validVt,
            HashSet<ulong> invalidVt,
            out int localPlayersOffset,
            out int playerControllerOffset,
            out int pawnOffset)
        {
            localPlayersOffset = 0;
            playerControllerOffset = 0;
            pawnOffset = -1;

            if (!IsLikelyUObject(giPtr, mainMod, validVt, invalidVt)) return false;

            byte[]? giBytes = _process.ReadBytesExact(giPtr, 0x60);
            if (giBytes is null) return false;

            for (int i = 0; i < LocalPlayersOffsets.Length; i++)
            {
                int lpOff = LocalPlayersOffsets[i];
                if (lpOff + 16 > giBytes.Length) continue;

                ulong arrData = BinaryPrimitives.ReadUInt64LittleEndian(giBytes.AsSpan(lpOff, 8));
                int arrNum = BinaryPrimitives.ReadInt32LittleEndian(giBytes.AsSpan(lpOff + 8, 4));
                int arrMax = BinaryPrimitives.ReadInt32LittleEndian(giBytes.AsSpan(lpOff + 12, 4));

                if (arrNum < 1 || arrNum > 4 || arrMax < arrNum || arrMax > 16 || !IsValidHeapPtr(arrData))
                    continue;

                if (!_process.ReadPointer(arrData, out ulong localPlayer) ||
                    !IsLikelyUObject(localPlayer, mainMod, validVt, invalidVt))
                    continue;

                for (int j = 0; j < PlayerControllerOffsets.Length; j++)
                {
                    int pcOff = PlayerControllerOffsets[j];
                    if (!_process.ReadPointer(localPlayer + (ulong)pcOff, out ulong pc) ||
                        !IsLikelyUObject(pc, mainMod, validVt, invalidVt))
                        continue;

                    byte[]? pcBytes = _process.ReadBytesExact(pc + 0x220, 0x260);
                    if (pcBytes is null) continue;

                    bool hasBackPtr = false;
                    for (int k = 0; k <= pcBytes.Length - 8; k += 8)
                    {
                        if (BinaryPrimitives.ReadUInt64LittleEndian(pcBytes.AsSpan(k, 8)) == localPlayer)
                        {
                            hasBackPtr = true;
                            break;
                        }
                    }

                    if (!hasBackPtr) continue;

                    localPlayersOffset = lpOff;
                    playerControllerOffset = pcOff;
                    pawnOffset = ProbePawnOffset(pc, mainMod, validVt, invalidVt);
                    return true;
                }
            }

            return false;
        }

        private int ProbePawnOffset(
            ulong playerController,
            ModuleEntry mainMod,
            HashSet<ulong> validVt,
            HashSet<ulong> invalidVt)
        {
            const int start = 0x260;
            const int len = 0x160;
            byte[]? pcBytes = _process.ReadBytesExact(playerController + start, len);
            if (pcBytes is null) return -1;

            for (int i = 0; i <= pcBytes.Length - 8; i += 8)
            {
                ulong candPawn = BinaryPrimitives.ReadUInt64LittleEndian(pcBytes.AsSpan(i, 8));
                if (!IsValidHeapPtr(candPawn) || candPawn == playerController) continue;
                if (!IsLikelyUObject(candPawn, mainMod, validVt, invalidVt)) continue;

                byte[]? pawnBytes = _process.ReadBytesExact(candPawn + 0x240, 0x140);
                if (pawnBytes is null) continue;

                for (int k = 0; k <= pawnBytes.Length - 8; k += 8)
                {
                    if (BinaryPrimitives.ReadUInt64LittleEndian(pawnBytes.AsSpan(k, 8)) == playerController)
                        return start + i;
                }
            }

            return -1;
        }

        private bool IsLikelyUObject(
            ulong obj,
            ModuleEntry mainMod,
            HashSet<ulong> validVt,
            HashSet<ulong> invalidVt)
        {
            if (!IsValidHeapPtr(obj)) return false;
            byte[]? hdr = _process.ReadBytesExact(obj, 0x18);
            if (hdr is null) return false;

            ulong vtable = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0, 8));
            if (vtable < mainMod.BaseAddress || vtable >= mainMod.EndAddress || (vtable & 7UL) != 0)
                return false;

            ulong classPtr = BinaryPrimitives.ReadUInt64LittleEndian(hdr.AsSpan(0x10, 8));
            if (!IsValidHeapPtr(classPtr)) return false;

            if (validVt.Contains(vtable)) return true;
            if (invalidVt.Contains(vtable)) return false;

            if (_process.ReadPointer(vtable, out ulong firstMethod) &&
                firstMethod >= mainMod.BaseAddress &&
                firstMethod < mainMod.EndAddress)
            {
                validVt.Add(vtable);
                return true;
            }

            invalidVt.Add(vtable);
            return false;
        }

        private bool TryResolveRipSlot(ulong matchAddr, int dispOffset, int instrLen, ModuleEntry mainMod, out ulong slotAddress)
        {
            slotAddress = 0;
            byte[]? dispBytes = _process.ReadBytesExact(matchAddr + (ulong)dispOffset, 4);
            if (dispBytes is null) return false;

            int rel = BinaryPrimitives.ReadInt32LittleEndian(dispBytes);
            long target = unchecked((long)matchAddr + instrLen + rel);
            if (target <= 0x10000L) return false;

            ulong slot = (ulong)target;
            if (slot < mainMod.BaseAddress || slot >= mainMod.EndAddress) return false;

            slotAddress = slot;
            return true;
        }

        private List<(ulong Start, ulong Size)> ReadWritablePeSections(ulong moduleBase)
        {
            var list = new List<(ulong, ulong)>();
            byte[]? dos = _process.ReadBytesExact(moduleBase, 0x40);
            if (dos is null || BinaryPrimitives.ReadUInt16LittleEndian(dos) != 0x5A4D) return list;

            int eLfanew = BinaryPrimitives.ReadInt32LittleEndian(dos.AsSpan(0x3C, 4));
            if (eLfanew < 0x40 || eLfanew > 0x1000) return list;

            ulong peAddr = moduleBase + (ulong)eLfanew;
            byte[]? peHdr = _process.ReadBytesExact(peAddr, 24);
            if (peHdr is null || BinaryPrimitives.ReadUInt32LittleEndian(peHdr) != 0x00004550) return list;

            ushort numSections = BinaryPrimitives.ReadUInt16LittleEndian(peHdr.AsSpan(6, 2));
            ushort optSize = BinaryPrimitives.ReadUInt16LittleEndian(peHdr.AsSpan(20, 2));
            if (numSections == 0 || numSections > 96 || optSize < 0x60 || optSize > 0x400) return list;

            ulong secTable = peAddr + 24UL + optSize;
            byte[]? tableBytes = _process.ReadBytesExact(secTable, numSections * 40);
            if (tableBytes is null) return list;

            for (int i = 0; i < numSections; i++)
            {
                int off = i * 40;
                uint vSize = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(off + 8, 4));
                uint rva = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(off + 12, 4));
                uint flags = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(off + 36, 4));

                bool isWritable = (flags & 0x80000000U) != 0;
                if (isWritable && vSize > 0 && vSize <= 0x10000000U && rva < 0x40000000U)
                    list.Add((moduleBase + rva, vSize));
            }

            return list;
        }

        private bool IsValidHeapPtr(ulong addr)
        {
            return _process.IsValidUserAddress(addr) && (addr & 7UL) == 0;
        }
    }
}