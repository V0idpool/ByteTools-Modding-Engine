#nullable enable

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class EngineDetector
    {
        private readonly MemoryProcess _process;
        private readonly AobScanner _aob;

        private static readonly string[] Ue5GNamesPatterns =
        {
            "48 8D 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? C6 05 ?? ?? ?? ?? 01",
            "4C 8D 05 ?? ?? ?? ?? EB ?? 48 8D 0D ?? ?? ?? ?? E8",
            "74 09 48 8D 15 ?? ?? ?? ?? EB 16"
        };

        private static readonly string[] Ue5GObjectsPatterns =
        {
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 48 8D 04 D1",
            "48 8B 05 ?? ?? ?? ?? 48 8B 0C C8 4C 8D 04 D1"
        };

        public EngineDetector(MemoryProcess process, AobScanner aob)
        {
            _process = process;
            _aob = aob;
        }

        public EngineDetectionResult Detect()
        {
            var result = new EngineDetectionResult();
            if (!_process.IsAttached) return result;

            IReadOnlyList<ModuleEntry> mods = _process.Modules;
            ModuleEntry? mainMod = mods.FirstOrDefault(m =>
                m.Name.Equals(_process.ProcessName + ".exe", StringComparison.OrdinalIgnoreCase)) ?? mods.FirstOrDefault();

            string mainExePath = !string.IsNullOrWhiteSpace(mainMod?.FilePath)
                ? mainMod.FilePath
                : _process.MainModulePath;

            result.PrimaryModule = mainMod?.Name ?? (_process.ProcessName + ".exe");
            result.PrimaryModuleBase = mainMod?.BaseAddress ?? 0;

            ModuleEntry? il2cpp = mods.FirstOrDefault(m => m.Name.Equals("GameAssembly.dll", StringComparison.OrdinalIgnoreCase));
            ModuleEntry? unityPlayer = mods.FirstOrDefault(m => m.Name.Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase));
            ModuleEntry? mono = mods.FirstOrDefault(m =>
                m.Name.Contains("mono-2.0", StringComparison.OrdinalIgnoreCase) ||
                m.Name.Equals("mono.dll", StringComparison.OrdinalIgnoreCase));

            if (il2cpp is not null)
            {
                result.EngineType = GameEngineType.UnityIL2CPP;
                result.EngineLabel = "Unity (IL2CPP)";
                result.PrimaryModule = il2cpp.Name;
                result.PrimaryModuleBase = il2cpp.BaseAddress;
                result.SupportsReflection = true;
                result.Hints.Add("Detected GameAssembly.dll");
                return result;
            }

            if (mono is not null || unityPlayer is not null)
            {
                result.EngineType = GameEngineType.UnityMono;
                result.EngineLabel = "Unity (Mono)";
                result.PrimaryModule = (mono ?? unityPlayer)!.Name;
                result.PrimaryModuleBase = (mono ?? unityPlayer)!.BaseAddress;
                result.SupportsReflection = true;
                result.Hints.Add($"Detected {result.PrimaryModule}");
                return result;
            }

            bool hasUeName =
                _process.ProcessName.Contains("-Win64-Shipping", StringComparison.OrdinalIgnoreCase) ||
                _process.ProcessName.Contains("-WinGDK-Shipping", StringComparison.OrdinalIgnoreCase) ||
                result.PrimaryModule.Contains("-Win64-Shipping", StringComparison.OrdinalIgnoreCase);

            bool hasUePath = IsUnrealDirectoryLayout(mainExePath);

            bool hasUeModule = mods.Any(m =>
                m.Name.Contains("Unreal", StringComparison.OrdinalIgnoreCase) ||
                m.Name.Contains("UE4-", StringComparison.OrdinalIgnoreCase) ||
                m.Name.Contains("UE5-", StringComparison.OrdinalIgnoreCase) ||
                m.Name.Contains("PhysX", StringComparison.OrdinalIgnoreCase) ||
                m.Name.StartsWith("oo2core_", StringComparison.OrdinalIgnoreCase));

            GameEngineType peEngine = InspectExecutableMarkers(mainExePath);
            if (peEngine == GameEngineType.UnrealEngine5 || peEngine == GameEngineType.UnrealEngine4)
            {
                result.EngineType = peEngine;
                result.EngineLabel = peEngine == GameEngineType.UnrealEngine5 ? "Unreal Engine 5" : "Unreal Engine 4";
                result.SupportsReflection = true;
                result.Hints.Add($"Detected {result.EngineLabel} binary signatures.");
                return result;
            }

            if (hasUeName || hasUePath || hasUeModule)
            {
                result.EngineType = GameEngineType.UnrealEngine5;
                result.EngineLabel = "Unreal Engine (4/5)";
                result.SupportsReflection = true;
                result.Hints.Add("Detected Unreal Shipping executable layout.");
                return result;
            }

            if (peEngine == GameEngineType.Godot || mods.Any(m => m.Name.Contains("godot", StringComparison.OrdinalIgnoreCase)))
            {
                result.EngineType = GameEngineType.Godot;
                result.EngineLabel = "Godot Engine";
                result.SupportsReflection = false;
                result.Hints.Add("Godot runtime detected; use Guided Smart Scan.");
                return result;
            }

            result.EngineType = GameEngineType.NativeCpp;
            result.EngineLabel = "Native C++ / Custom";
            result.SupportsReflection = false;
            result.Hints.Add("Stripped native binary; Guided Smart Scan + Auto Verify active.");
            return result;
        }

        public Task<(ulong GNamesAddress, ulong GObjectsAddress)> LocateUnrealGlobalsAsync(CancellationToken ct)
        {
            return Task.Run(() =>
            {
                ulong gNames = 0;
                ulong gObjects = 0;
                if (!_process.IsAttached || ct.IsCancellationRequested) return (gNames, gObjects);

                string mainName = _process.ProcessName + ".exe";

                for (int i = 0; i < Ue5GNamesPatterns.Length && gNames == 0; i++)
                {
                    if (ct.IsCancellationRequested) return (gNames, gObjects);
                    var sig = new AobSignature
                    {
                        ModuleName = mainName,
                        Pattern = Ue5GNamesPatterns[i],
                        RipRelativeOffset = 3,
                        InstructionLength = 7
                    };
                    if (_aob.ResolveSignature(sig, out ulong found, ct)) gNames = found;
                }

                for (int i = 0; i < Ue5GObjectsPatterns.Length && gObjects == 0; i++)
                {
                    if (ct.IsCancellationRequested) return (gNames, gObjects);
                    var sig = new AobSignature
                    {
                        ModuleName = mainName,
                        Pattern = Ue5GObjectsPatterns[i],
                        RipRelativeOffset = 3,
                        InstructionLength = 7
                    };
                    if (_aob.ResolveSignature(sig, out ulong found, ct)) gObjects = found;
                }

                return (gNames, gObjects);
            });
        }

        public Task<List<ReflectedFieldHit>> SearchReflectedSymbolsAsync(
            string query,
            EngineDetectionResult engine,
            double? expectedNumericHint,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<List<ReflectedFieldHit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = new Thread(() =>
            {
                try
                {
                    tcs.TrySetResult(RunSymbolSearchCore(query, engine, expectedNumericHint, progress, ct));
                }
                catch (OperationCanceledException)
                {
                    tcs.TrySetResult(new List<ReflectedFieldHit>());
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            worker.Start();
            return tcs.Task;
        }

        private List<ReflectedFieldHit> RunSymbolSearchCore(
            string query,
            EngineDetectionResult engine,
            double? expectedNumericHint,
            IProgress<(int Percent, string Status)>? progress,
            CancellationToken ct)
        {
            var results = new List<ReflectedFieldHit>();
            if (!_process.IsAttached || string.IsNullOrWhiteSpace(query) || ct.IsCancellationRequested)
                return results;

            string cleanQuery = query.Trim();
            byte[] needleAscii = Encoding.ASCII.GetBytes(cleanQuery.ToLowerInvariant());
            if (needleAscii.Length < 2) return results;

            var regions = _process.QueryRegions(
                writableOnly: false,
                includeImages: true,
                includeMapped: AppSettings.Current.ScanMappedMemory);
            if (regions.Count == 0) return results;

            const int chunkSize = 2 * 1024 * 1024;
            const int maxHits = 60;
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);

            try
            {
                long totalBytes = regions.Sum(r => (long)r.RegionSize);
                long processed = 0;
                long bytesSinceYield = 0;
                long lastReportMs = 0;

                for (int r = 0; r < regions.Count && results.Count < maxHits && !ct.IsCancellationRequested; r++)
                {
                    MemoryRegion reg = regions[r];
                    ulong offset = 0;

                    while (offset < reg.RegionSize && results.Count < maxHits && !ct.IsCancellationRequested)
                    {
                        int toRead = (int)Math.Min((ulong)chunkSize, reg.RegionSize - offset);
                        ulong chunkBase = reg.BaseAddress + offset;

                        if (_process.ReadBytes(chunkBase, buffer, toRead, out int read) && read > needleAscii.Length + 8)
                        {
                            ScanBufferForSymbolMetadata(
                                buffer.AsSpan(0, read),
                                chunkBase,
                                needleAscii,
                                engine.EngineType,
                                expectedNumericHint,
                                seenNames,
                                results,
                                maxHits);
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
                        if (totalBytes > 0 && now - lastReportMs >= 100)
                        {
                            lastReportMs = now;
                            int pct = (int)Math.Clamp((processed * 100L) / totalBytes, 0, 100);
                            progress?.Report((pct, $"REFLECTION SEARCH {pct}%  |  SYMBOLS: {results.Count}"));
                        }
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            if (ct.IsCancellationRequested)
            {
                progress?.Report((0, "SYMBOL SEARCH CANCELED"));
                return new List<ReflectedFieldHit>();
            }

            progress?.Report((100, $"REFLECTION SEARCH DONE  |  {results.Count} SYMBOL(S)"));
            return results;
        }

        private void ScanBufferForSymbolMetadata(
            ReadOnlySpan<byte> data,
            ulong chunkBase,
            byte[] lowerNeedle,
            GameEngineType engineType,
            double? expectedHint,
            HashSet<string> seenNames,
            List<ReflectedFieldHit> results,
            int maxHits)
        {
            int nLen = lowerNeedle.Length;
            int limit = data.Length - nLen - 1;
            byte firstLower = lowerNeedle[0];
            byte firstUpper = (byte)char.ToUpperInvariant((char)firstLower);

            for (int i = 0; i < limit && results.Count < maxHits; i++)
            {
                byte b = data[i];
                if (b != firstLower && b != firstUpper) continue;

                bool match = true;
                for (int j = 1; j < nLen; j++)
                {
                    byte c = data[i + j];
                    if (c >= (byte)'A' && c <= (byte)'Z') c = (byte)(c + 32);
                    if (c != lowerNeedle[j])
                    {
                        match = false;
                        break;
                    }
                }

                if (!match) continue;

                int start = i;
                while (start > 0 && i - start < 48 && IsIdentifierChar(data[start - 1])) start--;

                int end = i + nLen;
                while (end < data.Length && end - start < 80 && IsIdentifierChar(data[end])) end++;

                int idLen = end - start;
                if (idLen < nLen || idLen > 72)
                {
                    i = end;
                    continue;
                }

                bool boundedAfter = end >= data.Length || data[end] == 0 || data[end] == (byte)' ' || data[end] == (byte)'.' || data[end] == (byte)':';
                if (!boundedAfter)
                {
                    i = end;
                    continue;
                }

                string identifier = Encoding.ASCII.GetString(data.Slice(start, idLen));
                if (!IsPlausibleStatSymbol(identifier))
                {
                    i = end;
                    continue;
                }

                ulong symbolAddr = chunkBase + (ulong)start;
                (ulong candidateAddr, ScanValueType candidateType, string liveVal) = ProbeNearbyValue(data, end, chunkBase, expectedHint);

                string dedupeKey = $"{identifier}@{(candidateAddr != 0 ? candidateAddr : symbolAddr)}";
                if (seenNames.Add(dedupeKey))
                {
                    string classHint = engineType switch
                    {
                        GameEngineType.UnrealEngine5 or GameEngineType.UnrealEngine4 => "UProperty",
                        GameEngineType.UnityMono => "MonoField",
                        GameEngineType.UnityIL2CPP => "Il2CppField",
                        _ => "Symbol"
                    };

                    results.Add(new ReflectedFieldHit
                    {
                        ObjectName = _process.FindModuleContaining(symbolAddr)?.Name ?? "Heap",
                        ClassName = classHint,
                        FieldName = identifier,
                        Address = candidateAddr != 0 ? candidateAddr : symbolAddr,
                        ValueType = candidateType,
                        CurrentValue = liveVal
                    });
                }

                i = end;
            }
        }

        private static (ulong Address, ScanValueType Type, string Value) ProbeNearbyValue(
            ReadOnlySpan<byte> data,
            int afterIdentifierIndex,
            ulong chunkBase,
            double? expectedHint)
        {
            if (!expectedHint.HasValue)
                return (0, ScanValueType.Float, "SYMBOL ONLY");

            double target = expectedHint.Value;
            int searchStart = Math.Max(0, afterIdentifierIndex - 64);
            int searchEnd = Math.Min(data.Length - 4, afterIdentifierIndex + 128);

            for (int p = searchStart; p <= searchEnd; p += 4)
            {
                ReadOnlySpan<byte> slice = data.Slice(p, 4);
                float f = BinaryPrimitives.ReadSingleLittleEndian(slice);
                if (float.IsFinite(f) && ValueCodec.MatchesExact(ScanValueType.Float, f, target, true))
                    return (chunkBase + (ulong)p, ScanValueType.Float, ValueCodec.FormatNumber(ScanValueType.Float, f));

                int iv = BinaryPrimitives.ReadInt32LittleEndian(slice);
                if (ValueCodec.MatchesExact(ScanValueType.Int32, iv, target, true))
                    return (chunkBase + (ulong)p, ScanValueType.Int32, ValueCodec.FormatNumber(ScanValueType.Int32, iv));
            }

            return (0, ScanValueType.Float, "SYMBOL ONLY");
        }

        private static bool IsIdentifierChar(byte b)
        {
            return (b >= (byte)'a' && b <= (byte)'z') ||
                   (b >= (byte)'A' && b <= (byte)'Z') ||
                   (b >= (byte)'0' && b <= (byte)'9') ||
                   b == (byte)'_' || b == (byte)'.';
        }

        private static bool IsPlausibleStatSymbol(string text)
        {
            if (text.Length < 3) return false;
            if (!char.IsLetter(text[0]) && text[0] != '_') return false;
            int letters = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsLetter(text[i])) letters++;
            }
            return letters >= 3;
        }

        private static bool IsUnrealDirectoryLayout(string? exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return false;

            if (exePath.Contains(@"\Binaries\Win64\", StringComparison.OrdinalIgnoreCase) ||
                exePath.Contains(@"\Binaries\WinGDK\", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            try
            {
                string? dir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrWhiteSpace(dir)) return false;

                DirectoryInfo? grandParent = Directory.GetParent(dir)?.Parent;
                if (grandParent is not null && Directory.Exists(Path.Combine(grandParent.FullName, "Content", "Paks")))
                    return true;
            }
            catch { }

            return false;
        }

        private static GameEngineType InspectExecutableMarkers(string? exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath)) return GameEngineType.Unknown;

            try
            {
                var ver = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);
                string meta = $"{ver.ProductName} {ver.FileDescription} {ver.CompanyName}";
                if (meta.Contains("UnrealEngine", StringComparison.OrdinalIgnoreCase) ||
                    meta.Contains("Unreal Engine", StringComparison.OrdinalIgnoreCase))
                {
                    return ver.FileMajorPart >= 5 ? GameEngineType.UnrealEngine5 : GameEngineType.UnrealEngine4;
                }
            }
            catch { }

            try
            {
                using FileStream fs = new(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                long fileLen = fs.Length;
                const int sampleSize = 4 * 1024 * 1024;
                byte[] buf = new byte[(int)Math.Min(fileLen, sampleSize)];

                long[] offsets = fileLen > sampleSize * 2
                    ? new[] { 0L, Math.Max(0L, (fileLen / 2) - (sampleSize / 2)), Math.Max(0L, fileLen - sampleSize) }
                    : new[] { 0L };

                for (int i = 0; i < offsets.Length; i++)
                {
                    fs.Seek(offsets[i], SeekOrigin.Begin);
                    int read = fs.Read(buf, 0, buf.Length);
                    string ascii = Encoding.ASCII.GetString(buf, 0, read);

                    if (ascii.Contains("++UE5+", StringComparison.Ordinal) ||
                        ascii.Contains("UnrealEngine5", StringComparison.OrdinalIgnoreCase) ||
                        ascii.Contains("FNamePool", StringComparison.Ordinal))
                        return GameEngineType.UnrealEngine5;

                    if (ascii.Contains("++UE4+", StringComparison.Ordinal) ||
                        ascii.Contains("UnrealEngine", StringComparison.OrdinalIgnoreCase) ||
                        ascii.Contains("GUObjectArray", StringComparison.Ordinal))
                        return GameEngineType.UnrealEngine4;

                    if (ascii.Contains("Godot Engine", StringComparison.OrdinalIgnoreCase))
                        return GameEngineType.Godot;
                }
            }
            catch { }

            return GameEngineType.Unknown;
        }
    }
}