using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using VsDebugMcp.Protocol;

namespace VsDebugMcp.Host;

public sealed class MemorySearchService
{
    private const uint PROCESS_VM_READ = 0x0010;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;
    private const uint MEM_COMMIT = 0x1000;
    private const uint PAGE_NOACCESS = 0x01;
    private const uint PAGE_GUARD = 0x100;
    private const uint PAGE_READONLY = 0x02;
    private const uint PAGE_READWRITE = 0x04;
    private const uint PAGE_WRITECOPY = 0x08;
    private const uint PAGE_EXECUTE_READ = 0x20;
    private const uint PAGE_EXECUTE_READWRITE = 0x40;
    private const uint PAGE_EXECUTE_WRITECOPY = 0x80;
    private const int ScanChunkBytes = 1024 * 1024;

    private readonly IBridgeService _bridgeService;

    public MemorySearchService(IBridgeService bridgeService)
    {
        _bridgeService = bridgeService;
    }

    internal readonly struct CompiledPattern
    {
        public CompiledPattern(string patternType, byte[] bytes, byte[]? mask, int defaultAlignment)
        {
            PatternType = patternType;
            Bytes = bytes;
            Mask = mask;
            DefaultAlignment = defaultAlignment;
        }

        public string PatternType { get; }
        public byte[] Bytes { get; }
        public byte[]? Mask { get; }
        public int DefaultAlignment { get; }
    }

    internal readonly struct RegionFilterSpec
    {
        public RegionFilterSpec(string mode, ulong? startAddr, ulong? endAddr, string? moduleName)
        {
            Mode = mode;
            StartAddress = startAddr;
            EndAddress = endAddr;
            ModuleName = moduleName;
        }

        public string Mode { get; } // "all", "modules", "non_module", "range", "module_name"
        public ulong? StartAddress { get; }
        public ulong? EndAddress { get; }
        public string? ModuleName { get; }
    }

    public async Task<DebuggerSearchMemoryResponse> SearchMemoryAsync(
        string pattern,
        string? patternType,
        string? regionFilter,
        int? maxResults,
        int? timeoutMs,
        int? alignment,
        string? vsInstanceId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            throw new BridgeServiceException(BridgeErrorCodes.InvalidRequest, "pattern is required.", false);
        }

        var compiled = CompilePattern(pattern, patternType);
        var filterSpec = ParseRegionFilter(regionFilter);
        var limit = Math.Clamp(maxResults ?? 50, 1, 500);
        var budgetMs = Math.Clamp(timeoutMs ?? 10000, 500, 60000);
        var step = Math.Clamp(alignment ?? compiled.DefaultAlignment, 1, 64);

        var info = await _bridgeService.DebuggerGetInfoAsync(
            vsInstanceId,
            cancellationToken).ConfigureAwait(false);

        if (!info.IsDebugging)
        {
            throw new BridgeServiceException(
                BridgeErrorCodes.DebuggerNotDebugging,
                "Cannot search memory when the debugger is not active.",
                false);
        }

        var pid = info.CurrentProcessId ?? 0;
        var resolvedInstanceId = string.IsNullOrEmpty(info.VsInstanceId) ? (vsInstanceId ?? string.Empty) : info.VsInstanceId;
        var sw = Stopwatch.StartNew();

        if (info.IsDump && !string.IsNullOrEmpty(info.DumpFilePath))
        {
            return SearchMinidumpFile(
                resolvedInstanceId,
                pid,
                info.DumpFilePath!,
                pattern,
                compiled,
                filterSpec,
                limit,
                budgetMs,
                step,
                sw,
                cancellationToken);
        }

        if (pid > 0)
        {
            return SearchLiveProcess(
                resolvedInstanceId,
                pid,
                pattern,
                compiled,
                filterSpec,
                limit,
                budgetMs,
                step,
                sw,
                cancellationToken);
        }

        throw new BridgeServiceException(
            BridgeErrorCodes.DebuggerUnavailable,
            "No active process ID or Minidump path is available for memory search.",
            false);
    }

    internal static CompiledPattern CompilePattern(string pattern, string? patternType)
    {
        var kind = (patternType ?? "auto").Trim().ToLowerInvariant();
        if (kind == "auto")
        {
            var trimmed = pattern.Trim();
            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                trimmed.Length > 2 &&
                trimmed.Length <= 18 &&
                ulong.TryParse(trimmed.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            {
                kind = "uint64";
            }
            else
            {
                kind = "utf8";
            }
        }

        switch (kind)
        {
            case "uint64":
            {
                var hex = pattern.Trim();
                if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    hex = hex.Substring(2);
                }

                if (!ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var val))
                {
                    throw new BridgeServiceException(BridgeErrorCodes.InvalidRequest, $"Invalid uint64 hex value: '{pattern}'.", false);
                }

                return new CompiledPattern("uint64", BitConverter.GetBytes(val), null, 8);
            }
            case "uint32":
            {
                var hex = pattern.Trim();
                if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    hex = hex.Substring(2);
                }

                if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var val))
                {
                    throw new BridgeServiceException(BridgeErrorCodes.InvalidRequest, $"Invalid uint32 hex value: '{pattern}'.", false);
                }

                return new CompiledPattern("uint32", BitConverter.GetBytes(val), null, 4);
            }
            case "utf8":
                return new CompiledPattern("utf8", Encoding.UTF8.GetBytes(pattern), null, 1);
            case "utf16":
            case "utf16le":
                return new CompiledPattern("utf16le", Encoding.Unicode.GetBytes(pattern), null, 2);
            case "bytes":
            {
                var tokens = pattern.Split(new[] { ' ', '\t', ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length == 0)
                {
                    throw new BridgeServiceException(BridgeErrorCodes.InvalidRequest, "Byte pattern cannot be empty.", false);
                }

                var bytes = new byte[tokens.Length];
                var mask = new byte[tokens.Length];
                var hasWildcard = false;
                for (var i = 0; i < tokens.Length; i++)
                {
                    var tok = tokens[i].Trim();
                    if (tok == "?" || tok == "??")
                    {
                        hasWildcard = true;
                        mask[i] = 0;
                        bytes[i] = 0;
                    }
                    else if (byte.TryParse(tok, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
                    {
                        mask[i] = 0xFF;
                        bytes[i] = b;
                    }
                    else
                    {
                        throw new BridgeServiceException(BridgeErrorCodes.InvalidRequest, $"Invalid byte token '{tok}' in bytes pattern.", false);
                    }
                }

                return new CompiledPattern("bytes", bytes, hasWildcard ? mask : null, 1);
            }
            default:
                throw new BridgeServiceException(
                    BridgeErrorCodes.InvalidRequest,
                    $"Unsupported patternType '{patternType}'. Expected 'auto', 'uint64', 'uint32', 'utf8', 'utf16le', or 'bytes'.",
                    false);
        }
    }

    internal static RegionFilterSpec ParseRegionFilter(string? regionFilter)
    {
        if (string.IsNullOrWhiteSpace(regionFilter))
        {
            return new RegionFilterSpec("all", null, null, null);
        }

        var trimmed = regionFilter.Trim();
        var lower = trimmed.ToLowerInvariant();
        if (lower == "all")
        {
            return new RegionFilterSpec("all", null, null, null);
        }

        if (lower is "modules" or "module")
        {
            return new RegionFilterSpec("modules", null, null, null);
        }

        if (lower is "non_module" or "non_modules" or "heaps" or "stacks")
        {
            return new RegionFilterSpec("non_module", null, null, null);
        }

        var dashIdx = trimmed.IndexOf('-');
        if (dashIdx > 0 && dashIdx < trimmed.Length - 1)
        {
            var left = trimmed.Substring(0, dashIdx).Trim();
            var right = trimmed.Substring(dashIdx + 1).Trim();
            if (TryParseHexUlong(left, out var start) && TryParseHexUlong(right, out var end) && end > start)
            {
                return new RegionFilterSpec("range", start, end, null);
            }
        }

        return new RegionFilterSpec("module_name", null, null, trimmed);
    }

    private static bool TryParseHexUlong(string s, out ulong value)
    {
        var hex = s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? s.Substring(2) : s;
        return ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    internal static DebuggerSearchMemoryResponse SearchMinidumpFile(
        string vsInstanceId,
        int pid,
        string dumpFilePath,
        string rawPattern,
        CompiledPattern compiled,
        RegionFilterSpec filterSpec,
        int maxResults,
        int timeoutMs,
        int alignment,
        Stopwatch sw,
        CancellationToken cancellationToken)
    {
        if (!MinidumpParser.TryEnumerateMemoryRegions(dumpFilePath, out var regions))
        {
            throw new BridgeServiceException(
                BridgeErrorCodes.MemoryReadFailed,
                $"Unable to enumerate memory regions from Minidump '{Path.GetFileName(dumpFilePath)}'.",
                false);
        }

        MinidumpParser.TryReadModules(dumpFilePath, out var modules);
        var matches = new List<MemorySearchMatch>();
        var warnings = new List<BridgeWarning>();
        var scannedRegions = 0;
        long scannedBytes = 0;
        var truncated = false;

        using var fs = new FileStream(dumpFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var patLen = compiled.Bytes.Length;
        var overlap = Math.Max(0, patLen - 1);
        var buffer = new byte[ScanChunkBytes + overlap];

        foreach (var region in regions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sw.ElapsedMilliseconds >= timeoutMs)
            {
                truncated = true;
                warnings.Add(new BridgeWarning
                {
                    Code = "search_timeout",
                    Message = $"Memory search stopped after {sw.ElapsedMilliseconds} ms (limit: {timeoutMs} ms)."
                });
                break;
            }

            if (!RegionMatchesFilter(region.VirtualAddress, region.Size, modules, filterSpec, out var scanStart, out var scanEnd))
            {
                continue;
            }

            scannedRegions++;
            var regionOffset = (long)(scanStart - region.VirtualAddress);
            var remaining = (long)(scanEnd - scanStart);
            fs.Seek(region.FileOffset + regionOffset, SeekOrigin.Begin);

            var currentVa = scanStart;
            var carry = 0;

            while (remaining > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (sw.ElapsedMilliseconds >= timeoutMs)
                {
                    truncated = true;
                    break;
                }

                var toRead = (int)Math.Min(ScanChunkBytes, remaining);
                var read = fs.Read(buffer, carry, toRead);
                if (read <= 0)
                {
                    break;
                }

                scannedBytes += read;
                var totalValid = carry + read;
                var chunkStartVa = currentVa - (ulong)carry;

                ScanBuffer(
                    buffer,
                    totalValid,
                    chunkStartVa,
                    compiled,
                    alignment,
                    modules,
                    matches,
                    maxResults,
                    ref truncated);

                if (truncated)
                {
                    break;
                }

                currentVa += (ulong)read;
                remaining -= read;

                if (overlap > 0 && totalValid >= overlap)
                {
                    Buffer.BlockCopy(buffer, totalValid - overlap, buffer, 0, overlap);
                    carry = overlap;
                }
                else
                {
                    carry = 0;
                }
            }

            if (truncated)
            {
                if (matches.Count >= maxResults && !warnings.Exists(w => w.Code == "search_max_results"))
                {
                    warnings.Add(new BridgeWarning
                    {
                        Code = "search_max_results",
                        Message = $"Search stopped after reaching maxResults ({maxResults})."
                    });
                }
                else if (sw.ElapsedMilliseconds >= timeoutMs && !warnings.Exists(w => w.Code == "search_timeout"))
                {
                    warnings.Add(new BridgeWarning
                    {
                        Code = "search_timeout",
                        Message = $"Memory search stopped after {sw.ElapsedMilliseconds} ms (limit: {timeoutMs} ms)."
                    });
                }
                break;
            }
        }

        return new DebuggerSearchMemoryResponse
        {
            VsInstanceId = vsInstanceId,
            ProcessId = pid,
            Source = "minidump_stream",
            PatternType = compiled.PatternType,
            Pattern = rawPattern,
            ScannedRegions = scannedRegions,
            ScannedBytes = scannedBytes,
            TotalMatches = matches.Count,
            Truncated = truncated,
            ElapsedMs = sw.ElapsedMilliseconds,
            Matches = matches,
            Warnings = warnings
        };
    }

    private static DebuggerSearchMemoryResponse SearchLiveProcess(
        string vsInstanceId,
        int pid,
        string rawPattern,
        CompiledPattern compiled,
        RegionFilterSpec filterSpec,
        int maxResults,
        int timeoutMs,
        int alignment,
        Stopwatch sw,
        CancellationToken cancellationToken)
    {
        var hProcess = OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            var err = Marshal.GetLastWin32Error();
            throw new BridgeServiceException(
                BridgeErrorCodes.MemoryReadFailed,
                $"OpenProcess failed for PID {pid} (Win32 error: {err}).",
                false);
        }

        var matches = new List<MemorySearchMatch>();
        var warnings = new List<BridgeWarning>();
        var modules = new List<ModuleRange>();
        var scannedRegions = 0;
        long scannedBytes = 0;
        var truncated = false;

        try
        {
            ulong addr = 0;
            var mbiSize = (UIntPtr)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();
            var patLen = compiled.Bytes.Length;
            var overlap = Math.Max(0, patLen - 1);
            var buffer = new byte[ScanChunkBytes + overlap];

            while (VirtualQueryEx(hProcess, (IntPtr)(long)addr, out var mbi, mbiSize) != UIntPtr.Zero)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (sw.ElapsedMilliseconds >= timeoutMs)
                {
                    truncated = true;
                    warnings.Add(new BridgeWarning
                    {
                        Code = "search_timeout",
                        Message = $"Memory search stopped after {sw.ElapsedMilliseconds} ms (limit: {timeoutMs} ms)."
                    });
                    break;
                }

                var regionBase = (ulong)mbi.BaseAddress.ToInt64();
                var regionSize = (ulong)mbi.RegionSize.ToInt64();
                var nextAddr = regionBase + regionSize;
                if (nextAddr <= addr)
                {
                    break;
                }
                addr = nextAddr;

                if (mbi.State != MEM_COMMIT || !IsReadableProtect(mbi.Protect))
                {
                    continue;
                }

                if (!RegionMatchesFilter(regionBase, regionSize, modules, filterSpec, out var scanStart, out var scanEnd))
                {
                    continue;
                }

                scannedRegions++;
                var currentVa = scanStart;
                var remaining = (long)(scanEnd - scanStart);
                var carry = 0;

                while (remaining > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (sw.ElapsedMilliseconds >= timeoutMs)
                    {
                        truncated = true;
                        break;
                    }

                    var toRead = (int)Math.Min(ScanChunkBytes, remaining);
                    var chunkBuf = new byte[toRead];
                    if (!ReadProcessMemory(hProcess, (IntPtr)(long)currentVa, chunkBuf, toRead, out var readPtr) || readPtr.ToInt64() <= 0)
                    {
                        break;
                    }

                    var read = (int)readPtr.ToInt64();
                    Buffer.BlockCopy(chunkBuf, 0, buffer, carry, read);
                    scannedBytes += read;
                    var totalValid = carry + read;
                    var chunkStartVa = currentVa - (ulong)carry;

                    ScanBuffer(
                        buffer,
                        totalValid,
                        chunkStartVa,
                        compiled,
                        alignment,
                        modules,
                        matches,
                        maxResults,
                        ref truncated);

                    if (truncated)
                    {
                        break;
                    }

                    currentVa += (ulong)read;
                    remaining -= read;

                    if (overlap > 0 && totalValid >= overlap)
                    {
                        Buffer.BlockCopy(buffer, totalValid - overlap, buffer, 0, overlap);
                        carry = overlap;
                    }
                    else
                    {
                        carry = 0;
                    }
                }

                if (truncated)
                {
                    break;
                }
            }
        }
        finally
        {
            CloseHandle(hProcess);
        }

        return new DebuggerSearchMemoryResponse
        {
            VsInstanceId = vsInstanceId,
            ProcessId = pid,
            Source = "win32_read_process_memory",
            PatternType = compiled.PatternType,
            Pattern = rawPattern,
            ScannedRegions = scannedRegions,
            ScannedBytes = scannedBytes,
            TotalMatches = matches.Count,
            Truncated = truncated,
            ElapsedMs = sw.ElapsedMilliseconds,
            Matches = matches,
            Warnings = warnings
        };
    }

    internal static void ScanBuffer(
        byte[] buffer,
        int validLength,
        ulong bufferStartVa,
        CompiledPattern compiled,
        int alignment,
        IReadOnlyList<ModuleRange> modules,
        List<MemorySearchMatch> matches,
        int maxResults,
        ref bool truncated)
    {
        var pat = compiled.Bytes;
        var mask = compiled.Mask;
        var patLen = pat.Length;
        if (validLength < patLen)
        {
            return;
        }

        var lastStart = validLength - patLen;
        var startOffset = 0;
        if (alignment > 1)
        {
            var mod = (int)(bufferStartVa % (ulong)alignment);
            if (mod != 0)
            {
                startOffset = alignment - mod;
            }
        }

        for (var i = startOffset; i <= lastStart; i += alignment)
        {
            var matched = true;
            if (mask == null)
            {
                if (buffer[i] != pat[0])
                {
                    continue;
                }

                for (var j = 1; j < patLen; j++)
                {
                    if (buffer[i + j] != pat[j])
                    {
                        matched = false;
                        break;
                    }
                }
            }
            else
            {
                for (var j = 0; j < patLen; j++)
                {
                    if ((buffer[i + j] & mask[j]) != (pat[j] & mask[j]))
                    {
                        matched = false;
                        break;
                    }
                }
            }

            if (!matched)
            {
                continue;
            }

            var matchVa = bufferStartVa + (ulong)i;
            var modInfo = PeExportResolver.FindContainingModule(matchVa, modules);

            var previewStart = i;
            var previewLen = Math.Min(32, validLength - previewStart);
            var hexPreview = BitConverter.ToString(buffer, previewStart, previewLen).Replace("-", " ");

            string? textPreview = null;
            if (compiled.PatternType == "utf8")
            {
                textPreview = ExtractPrintablePreview(buffer, previewStart, Math.Min(64, validLength - previewStart), utf16: false);
            }
            else if (compiled.PatternType == "utf16le")
            {
                textPreview = ExtractPrintablePreview(buffer, previewStart, Math.Min(128, validLength - previewStart), utf16: true);
            }

            matches.Add(new MemorySearchMatch
            {
                Address = $"0x{matchVa:X16}",
                Module = modInfo != null ? Path.GetFileName(modInfo.Name) : null,
                OffsetInModule = modInfo != null ? $"0x{matchVa - modInfo.BaseAddress:X}" : null,
                ContextHex = hexPreview,
                ContextText = textPreview
            });

            if (matches.Count >= maxResults)
            {
                truncated = true;
                return;
            }
        }
    }

    private static string? ExtractPrintablePreview(byte[] buffer, int offset, int length, bool utf16)
    {
        if (length <= 0)
        {
            return null;
        }

        var raw = utf16
            ? Encoding.Unicode.GetString(buffer, offset, length & ~1)
            : Encoding.UTF8.GetString(buffer, offset, length);

        var nul = raw.IndexOf('\0');
        if (nul >= 0)
        {
            raw = raw.Substring(0, nul);
        }

        return string.IsNullOrWhiteSpace(raw) ? null : raw;
    }

    private static bool RegionMatchesFilter(
        ulong regionBase,
        ulong regionSize,
        IReadOnlyList<ModuleRange> modules,
        RegionFilterSpec filter,
        out ulong scanStart,
        out ulong scanEnd)
    {
        scanStart = regionBase;
        scanEnd = regionBase + regionSize;

        switch (filter.Mode)
        {
            case "all":
                return true;
            case "range":
            {
                var start = Math.Max(regionBase, filter.StartAddress!.Value);
                var end = Math.Min(regionBase + regionSize, filter.EndAddress!.Value);
                if (end <= start)
                {
                    return false;
                }
                scanStart = start;
                scanEnd = end;
                return true;
            }
            case "modules":
                return OverlapsAnyModule(regionBase, regionSize, modules, nameFilter: null);
            case "non_module":
                return !OverlapsAnyModule(regionBase, regionSize, modules, nameFilter: null);
            case "module_name":
                return OverlapsAnyModule(regionBase, regionSize, modules, filter.ModuleName);
            default:
                return true;
        }
    }

    private static bool OverlapsAnyModule(
        ulong regionBase,
        ulong regionSize,
        IReadOnlyList<ModuleRange> modules,
        string? nameFilter)
    {
        var regionEnd = regionBase + regionSize;
        for (var i = 0; i < modules.Count; i++)
        {
            var m = modules[i];
            if (m.EndAddress <= regionBase || m.BaseAddress >= regionEnd)
            {
                continue;
            }

            if (string.IsNullOrEmpty(nameFilter))
            {
                return true;
            }

            var baseName = Path.GetFileName(m.Name);
            if (baseName.IndexOf(nameFilter, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsReadableProtect(uint protect)
    {
        if ((protect & PAGE_NOACCESS) != 0 || (protect & PAGE_GUARD) != 0)
        {
            return false;
        }

        var basic = protect & 0xFF;
        return basic is PAGE_READONLY or PAGE_READWRITE or PAGE_WRITECOPY or
            PAGE_EXECUTE_READ or PAGE_EXECUTE_READWRITE or PAGE_EXECUTE_WRITECOPY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORY_BASIC_INFORMATION
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public IntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr VirtualQueryEx(
        IntPtr hProcess,
        IntPtr lpAddress,
        out MEMORY_BASIC_INFORMATION lpBuffer,
        UIntPtr dwLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(
        IntPtr hProcess,
        IntPtr lpBaseAddress,
        [Out] byte[] lpBuffer,
        int dwSize,
        out IntPtr lpNumberOfBytesRead);
}
