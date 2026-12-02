#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class DumpResult
    {
        public bool Success { get; init; }
        public string OutputPath { get; init; } = string.Empty;
        public long BytesWritten { get; init; }
        public int ItemsCount { get; init; }
        public int UnreadablePages { get; init; }
        public string Message { get; init; } = string.Empty;
    }

    public sealed class ProcessDumper
    {
        private readonly MemoryProcess _process;

        public ProcessDumper(MemoryProcess process)
        {
            _process = process;
        }

        public Task<DumpResult> DumpPeModuleAsync(
            ModuleEntry module,
            string outputPath,
            bool fixSectionLayout = true,
            bool rebaseImageBase = true,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached || module.BaseAddress < 0x10000UL || module.Size == 0)
                    return new DumpResult { Success = false, Message = "INVALID MODULE OR NOT ATTACHED" };

                const int pageSize = 0x1000;
                uint totalSize = module.Size;
                byte[] image = new byte[totalSize];
                byte[] pageBuf = new byte[pageSize];
                int unreadablePages = 0;
                long lastReportMs = 0;

                for (uint offset = 0; offset < totalSize; offset += pageSize)
                {
                    if (ct.IsCancellationRequested)
                        return new DumpResult { Success = false, Message = "PE DUMP CANCELED" };

                    int toRead = (int)Math.Min((uint)pageSize, totalSize - offset);
                    if (_process.ReadBytes(module.BaseAddress + offset, pageBuf, toRead, out int read) && read > 0)
                    {
                        Buffer.BlockCopy(pageBuf, 0, image, (int)offset, read);
                        if (read < toRead) unreadablePages++;
                    }
                    else
                    {
                        unreadablePages++;
                    }

                    long now = Environment.TickCount64;
                    if (now - lastReportMs >= 80)
                    {
                        lastReportMs = now;
                        int pct = (int)Math.Clamp(((long)offset * 100L) / totalSize, 0, 99);
                        progress?.Report((pct, $"DUMPING {module.Name} ({pct}%)  |  {offset / (1024 * 1024)}/{Math.Max(1, totalSize / (1024 * 1024))} MB"));
                    }

                    if ((offset & 0x3FFFFF) == 0 && offset > 0)
                        Thread.Sleep(1);
                }

                string peNote = string.Empty;
                if (fixSectionLayout)
                {
                    bool fixedOk = TryFixPeHeadersForDisk(image, module.BaseAddress, rebaseImageBase, out int fixedSections);
                    peNote = fixedOk ? $" | FIXED {fixedSections} PE SECTIONS" : " | RAW MEMORY IMAGE";
                }

                Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? AppSettings.DataDirectory);
                File.WriteAllBytes(outputPath, image);

                string msg = $"DUMPED {module.Name} ({totalSize / (1024.0 * 1024.0):0.00} MB{peNote}{(unreadablePages > 0 ? $", {unreadablePages} ZEROED PAGES" : string.Empty)})";
                progress?.Report((100, msg));
                return new DumpResult
                {
                    Success = true,
                    OutputPath = outputPath,
                    BytesWritten = image.Length,
                    UnreadablePages = unreadablePages,
                    Message = msg
                };
            });
        }

        public Task<DumpResult> DumpRawRegionAsync(
            ulong baseAddress,
            ulong size,
            string outputPath,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached || baseAddress < 0x10000UL || size == 0)
                    return new DumpResult { Success = false, Message = "INVALID REGION OR NOT ATTACHED" };

                const int chunkSize = 1024 * 1024;
                const int pageSize = 0x1000;
                byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
                byte[] pageBuf = new byte[pageSize];
                int unreadablePages = 0;
                long written = 0;
                long lastReportMs = 0;

                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? AppSettings.DataDirectory);
                    using FileStream fs = new(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);

                    ulong offset = 0;
                    while (offset < size)
                    {
                        if (ct.IsCancellationRequested)
                            return new DumpResult { Success = false, Message = "REGION DUMP CANCELED" };

                        int toRead = (int)Math.Min((ulong)chunkSize, size - offset);
                        if (_process.ReadBytes(baseAddress + offset, buffer, toRead, out int read) && read == toRead)
                        {
                            fs.Write(buffer, 0, read);
                            written += read;
                        }
                        else
                        {
                            int pageOff = 0;
                            while (pageOff < toRead)
                            {
                                int pLen = Math.Min(pageSize, toRead - pageOff);
                                Array.Clear(pageBuf, 0, pLen);
                                if (!_process.ReadBytes(baseAddress + offset + (ulong)pageOff, pageBuf, pLen, out int pr) || pr < pLen)
                                    unreadablePages++;
                                fs.Write(pageBuf, 0, pLen);
                                written += pLen;
                                pageOff += pLen;
                            }
                        }

                        offset += (ulong)toRead;

                        long now = Environment.TickCount64;
                        if (now - lastReportMs >= 80)
                        {
                            lastReportMs = now;
                            int pct = (int)Math.Clamp((offset * 100UL) / size, 0UL, 99UL);
                            progress?.Report((pct, $"DUMPING 0x{baseAddress:X} ({pct}%)  |  {written / (1024.0 * 1024.0):0.0} MB"));
                        }

                        if ((offset & 0xFFFFFF) == 0)
                            Thread.Sleep(1);
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }

                string msg = $"DUMPED REGION 0x{baseAddress:X} ({written / (1024.0 * 1024.0):0.00} MB)";
                progress?.Report((100, msg));
                return new DumpResult
                {
                    Success = true,
                    OutputPath = outputPath,
                    BytesWritten = written,
                    UnreadablePages = unreadablePages,
                    Message = msg
                };
            });
        }

        public Task<DumpResult> DumpStringsAsync(
            ModuleEntry? module,
            string outputPath,
            int minLength = 5,
            string? filterContains = null,
            bool includeUtf16 = true,
            int maxStrings = 250_000,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            return RunOnBelowNormalThreadAsync(() =>
            {
                if (!_process.IsAttached)
                    return new DumpResult { Success = false, Message = "ATTACH TO A GAME FIRST" };

                int minLen = Math.Clamp(minLength, 3, 64);
                string filter = (filterContains ?? string.Empty).Trim();
                bool hasFilter = !string.IsNullOrEmpty(filter);

                List<(ulong BaseAddr, ulong Size, string Label)> targets = new();
                if (module is not null)
                {
                    targets.Add((module.BaseAddress, module.Size, module.Name));
                }
                else
                {
                    foreach (MemoryRegion reg in _process.QueryRegions(writableOnly: false, includeImages: true, includeMapped: false))
                    {
                        ModuleEntry? m = _process.FindModuleContaining(reg.BaseAddress);
                        targets.Add((reg.BaseAddress, reg.RegionSize, m?.Name ?? "Heap"));
                    }
                }

                long totalBytes = targets.Sum(t => (long)t.Size);
                if (totalBytes <= 0)
                    return new DumpResult { Success = false, Message = "NO READABLE MEMORY TO EXTRACT STRINGS" };

                const int chunkSize = 2 * 1024 * 1024;
                byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
                var asciiRun = new StringBuilder(256);
                var utf16Run = new StringBuilder(256);
                int extracted = 0;
                long processed = 0;
                long bytesSinceYield = 0;
                long lastReportMs = 0;

                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? AppSettings.DataDirectory);
                    using StreamWriter sw = new(outputPath, false, new UTF8Encoding(false), 65536);

                    sw.WriteLine($"# ByteTools String Dump | Process: {_process.ProcessName} (PID {_process.Pid})");
                    sw.WriteLine($"# Target: {(module is not null ? module.Name : "ALL READABLE MEMORY")} | MinLen: {minLen} | Filter: {(hasFilter ? filter : "<none>")}");
                    sw.WriteLine($"# Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                    sw.WriteLine();

                    for (int t = 0; t < targets.Count && extracted < maxStrings && !ct.IsCancellationRequested; t++)
                    {
                        var (baseAddr, size, label) = targets[t];
                        ulong offset = 0;

                        while (offset < size && extracted < maxStrings && !ct.IsCancellationRequested)
                        {
                            int toRead = (int)Math.Min((ulong)chunkSize, size - offset);
                            ulong chunkAddr = baseAddr + offset;

                            if (_process.ReadBytes(chunkAddr, buffer, toRead, out int read) && read > minLen)
                            {
                                asciiRun.Clear();
                                int runStart = 0;
                                for (int i = 0; i < read && extracted < maxStrings; i++)
                                {
                                    byte b = buffer[i];
                                    if (b >= 0x20 && b <= 0x7E)
                                    {
                                        if (asciiRun.Length == 0) runStart = i;
                                        if (asciiRun.Length < 512) asciiRun.Append((char)b);
                                    }
                                    else
                                    {
                                        if (asciiRun.Length >= minLen)
                                        {
                                            string s = asciiRun.ToString();
                                            if (!hasFilter || s.Contains(filter, StringComparison.OrdinalIgnoreCase))
                                            {
                                                ulong addr = chunkAddr + (ulong)runStart;
                                                sw.WriteLine($"0x{addr:X12} | A | {label} | {s}");
                                                extracted++;
                                            }
                                        }
                                        asciiRun.Clear();
                                    }
                                }

                                if (includeUtf16 && extracted < maxStrings)
                                {
                                    utf16Run.Clear();
                                    int uStart = 0;
                                    for (int i = 0; i + 1 < read && extracted < maxStrings; i += 2)
                                    {
                                        byte lo = buffer[i];
                                        byte hi = buffer[i + 1];
                                        if (hi == 0 && lo >= 0x20 && lo <= 0x7E)
                                        {
                                            if (utf16Run.Length == 0) uStart = i;
                                            if (utf16Run.Length < 512) utf16Run.Append((char)lo);
                                        }
                                        else
                                        {
                                            if (utf16Run.Length >= minLen)
                                            {
                                                string s = utf16Run.ToString();
                                                if (!hasFilter || s.Contains(filter, StringComparison.OrdinalIgnoreCase))
                                                {
                                                    ulong addr = chunkAddr + (ulong)uStart;
                                                    sw.WriteLine($"0x{addr:X12} | W | {label} | {s}");
                                                    extracted++;
                                                }
                                            }
                                            utf16Run.Clear();
                                        }
                                    }
                                }
                            }

                            offset += (ulong)toRead;
                            processed += toRead;
                            bytesSinceYield += toRead;

                            if (bytesSinceYield >= 32L * 1024 * 1024)
                            {
                                bytesSinceYield = 0;
                                Thread.Sleep(1);
                            }

                            long now = Environment.TickCount64;
                            if (now - lastReportMs >= 100)
                            {
                                lastReportMs = now;
                                int pct = (int)Math.Clamp((processed * 100L) / totalBytes, 0, 99);
                                progress?.Report((pct, $"STRING DUMP {pct}%  |  FOUND: {extracted:N0}"));
                            }
                        }
                    }

                    if (ct.IsCancellationRequested)
                        return new DumpResult { Success = false, Message = "STRING DUMP CANCELED" };

                    sw.Flush();
                    long fileLen = sw.BaseStream.Length;
                    string msg = $"DUMPED {extracted:N0} STRING(S) TO {Path.GetFileName(outputPath)}";
                    progress?.Report((100, msg));

                    return new DumpResult
                    {
                        Success = true,
                        OutputPath = outputPath,
                        BytesWritten = fileLen,
                        ItemsCount = extracted,
                        Message = msg
                    };
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            });
        }

        public async Task<DumpResult> GenerateEngineReportAsync(
            EngineDetectionResult engine,
            EngineDetector detector,
            UnrealAnchorResolver unrealAnchor,
            string outputPath,
            IProgress<(int Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            if (!_process.IsAttached)
                return new DumpResult { Success = false, Message = "ATTACH TO A GAME FIRST" };

            progress?.Report((15, "COLLECTING PROCESS & ENGINE METADATA..."));
            _process.RefreshModules();

            ulong gNames = 0;
            ulong gObjects = 0;
            if (engine.EngineType == GameEngineType.UnrealEngine5 || engine.EngineType == GameEngineType.UnrealEngine4)
            {
                progress?.Report((45, "LOCATING UNREAL ENGINE GLOBALS (GNAMES / GOBJECTS)..."));
                (gNames, gObjects) = await detector.LocateUnrealGlobalsAsync(ct);
                if (ct.IsCancellationRequested)
                    return new DumpResult { Success = false, Message = "REPORT CANCELED" };
            }

            progress?.Report((80, "WRITING REPORT..."));

            var sb = new StringBuilder(8192);
            sb.AppendLine("================================================================");
            sb.AppendLine("  BYTETOOLS | ENGINE & MEMORY DUMP REPORT");
            sb.AppendLine("================================================================");
            sb.AppendLine($"Generated      : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Process        : {_process.ProcessName} (PID {_process.Pid})");
            sb.AppendLine($"Window Title   : {_process.WindowTitle}");
            sb.AppendLine($"Architecture   : {(_process.Is64Bit ? "x64" : "x86")}");
            sb.AppendLine($"Executable Path: {_process.MainModulePath}");
            sb.AppendLine($"SHA-256 Prefix : {_process.ExecutableHash}");
            sb.AppendLine($"Detected Engine: {engine.EngineLabel} ({engine.EngineType})");
            sb.AppendLine($"Primary Module : {engine.PrimaryModule} @ 0x{engine.PrimaryModuleBase:X}");
            foreach (string hint in engine.Hints)
                sb.AppendLine($"  Hint         : {hint}");
            sb.AppendLine();

            if (engine.EngineType == GameEngineType.UnrealEngine5 || engine.EngineType == GameEngineType.UnrealEngine4)
            {
                sb.AppendLine("----------------------------------------------------------------");
                sb.AppendLine("  UNREAL ENGINE ANCHORS & GLOBALS");
                sb.AppendLine("----------------------------------------------------------------");
                sb.AppendLine($"Anchor Status  : {(unrealAnchor.IsReady ? unrealAnchor.Summary : "Not discovered")}");
                sb.AppendLine($"GNames         : {(gNames != 0 ? FormatModuleRelative(gNames) : "Not found")}");
                sb.AppendLine($"GObjects       : {(gObjects != 0 ? FormatModuleRelative(gObjects) : "Not found")}");
                foreach (LiveAnchor a in unrealAnchor.GetLiveAnchors())
                    sb.AppendLine($"  {a.Key,-20} = 0x{a.Address:X}");
                if (unrealAnchor.TryResolveAnchor("UE:Pawn", out ulong pawn))
                    sb.AppendLine($"  {"UE:Pawn",-20} = 0x{pawn:X}");
                sb.AppendLine();
            }

            List<MemoryRegion> regions = _process.QueryRegions(writableOnly: false, includeImages: true, includeMapped: true);
            long totalCommittedMb = regions.Sum(r => (long)r.RegionSize) / (1024 * 1024);

            sb.AppendLine("----------------------------------------------------------------");
            sb.AppendLine($"  MEMORY SUMMARY ({regions.Count:N0} READABLE REGIONS, ~{totalCommittedMb:N0} MB)");
            sb.AppendLine("----------------------------------------------------------------");
            sb.AppendLine();
            sb.AppendLine("----------------------------------------------------------------");
            sb.AppendLine($"  LOADED MODULES ({_process.Modules.Count})");
            sb.AppendLine("----------------------------------------------------------------");
            sb.AppendLine($"{"BASE",-18} {"END",-18} {"SIZE",-12} {"MODULE",-36} PATH");

            foreach (ModuleEntry m in _process.Modules.OrderBy(x => x.BaseAddress))
            {
                sb.AppendLine($"0x{m.BaseAddress:X14}  0x{m.EndAddress:X14}  0x{m.Size:X8}  {m.Name,-36} {m.FilePath}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? AppSettings.DataDirectory);
            string text = sb.ToString();
            await File.WriteAllTextAsync(outputPath, text, Encoding.UTF8, ct);

            string msg = $"SAVED ENGINE REPORT ({_process.Modules.Count} MODULES) TO {Path.GetFileName(outputPath)}";
            progress?.Report((100, msg));

            return new DumpResult
            {
                Success = true,
                OutputPath = outputPath,
                BytesWritten = Encoding.UTF8.GetByteCount(text),
                ItemsCount = _process.Modules.Count,
                Message = msg
            };
        }

        private string FormatModuleRelative(ulong addr)
        {
            ModuleEntry? mod = _process.FindModuleContaining(addr);
            return mod is not null
                ? $"0x{addr:X} ({mod.Name}+0x{addr - mod.BaseAddress:X})"
                : $"0x{addr:X}";
        }

        private static bool TryFixPeHeadersForDisk(byte[] image, ulong runtimeBase, bool rebaseImageBase, out int fixedSections)
        {
            fixedSections = 0;
            if (image.Length < 0x100) return false;
            if (BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(0, 2)) != 0x5A4D) return false;

            int eLfanew = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(0x3C, 4));
            if (eLfanew < 0x40 || eLfanew + 24 >= image.Length) return false;
            if (BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(eLfanew, 4)) != 0x00004550) return false;

            ushort numSections = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(eLfanew + 6, 2));
            ushort optSize = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(eLfanew + 20, 2));
            int optOffset = eLfanew + 24;
            int secTableOffset = optOffset + optSize;

            if (numSections == 0 || numSections > 96 || secTableOffset + (numSections * 40) > image.Length)
                return false;

            ushort magic = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(optOffset, 2));
            bool isPe32Plus = magic == 0x20B;
            bool isPe32 = magic == 0x10B;

            if (isPe32Plus || isPe32)
            {
                uint secAlign = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(optOffset + 32, 4));
                if (secAlign >= 0x200 && secAlign <= 0x10000)
                    BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(optOffset + 36, 4), secAlign);

                if (rebaseImageBase)
                {
                    if (isPe32Plus && optOffset + 32 <= image.Length)
                        BinaryPrimitives.WriteUInt64LittleEndian(image.AsSpan(optOffset + 24, 8), runtimeBase);
                    else if (isPe32 && optOffset + 32 <= image.Length)
                        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(optOffset + 28, 4), (uint)runtimeBase);
                }
            }

            for (int i = 0; i < numSections; i++)
            {
                int off = secTableOffset + (i * 40);
                uint vSize = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(off + 8, 4));
                uint vAddr = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(off + 12, 4));

                if (vAddr >= (uint)image.Length) continue;

                uint maxAvail = (uint)image.Length - vAddr;
                uint rawSize = vSize == 0 ? maxAvail : Math.Min(vSize, maxAvail);

                BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(off + 16, 4), rawSize);
                BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(off + 20, 4), vAddr);
                fixedSections++;
            }

            return fixedSections > 0;
        }

        private static Task<DumpResult> RunOnBelowNormalThreadAsync(Func<DumpResult> work)
        {
            var tcs = new TaskCompletionSource<DumpResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { tcs.TrySetResult(work()); }
                catch (OperationCanceledException) { tcs.TrySetResult(new DumpResult { Success = false, Message = "DUMP CANCELED" }); }
                catch (Exception ex) { tcs.TrySetResult(new DumpResult { Success = false, Message = $"DUMP ERROR: {ex.Message}" }); }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            thread.Start();
            return tcs.Task;
        }
    }
}