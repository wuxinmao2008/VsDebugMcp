using System.Globalization;
using System.Text;
using Microsoft.Diagnostics.Runtime;
using VsDebugMcp.Protocol;

namespace VsDebugMcp.Host;

public sealed class ClrDiagnosticsService
{
    private readonly IBridgeService _bridgeService;

    public ClrDiagnosticsService(IBridgeService bridgeService)
    {
        _bridgeService = bridgeService;
    }

    public async Task<ClrDumpExceptionsResponse> DumpExceptionsAsync(
        int? maxResults,
        string? vsInstanceId,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(maxResults ?? 20, 1, 200);
        var (resolvedInstanceId, target, source) = await OpenDataTargetAsync(vsInstanceId, cancellationToken).ConfigureAwait(false);
        using (target)
        {
            var runtime = CreateFirstRuntime(target);
            using (runtime)
            {
                var exceptions = CollectManagedExceptions(runtime, limit, out var truncated, cancellationToken);
                return new ClrDumpExceptionsResponse
                {
                    VsInstanceId = resolvedInstanceId,
                    Source = source,
                    ClrVersion = runtime.ClrInfo.Version.ToString(),
                    TotalFound = exceptions.Count,
                    Truncated = truncated,
                    Exceptions = exceptions,
                    Warnings = new List<BridgeWarning>()
                };
            }
        }
    }

    public async Task<ClrDumpObjectResponse> DumpObjectAsync(
        string address,
        string? vsInstanceId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(address) || !TryParseHexAddress(address, out var objAddr) || objAddr == 0)
        {
            throw new BridgeServiceException(
                BridgeErrorCodes.InvalidMemoryAddress,
                $"Invalid managed object address: '{address}'.",
                false);
        }

        var (resolvedInstanceId, target, source) = await OpenDataTargetAsync(vsInstanceId, cancellationToken).ConfigureAwait(false);
        using (target)
        {
            var runtime = CreateFirstRuntime(target);
            using (runtime)
            {
                var obj = runtime.Heap.GetObject(objAddr);
                if (!obj.IsValid || obj.Type == null)
                {
                    throw new BridgeServiceException(
                        BridgeErrorCodes.MemoryReadFailed,
                        $"Address 0x{objAddr:X16} is not a valid managed object on the CLR heap.",
                        false);
                }

                var type = obj.Type;
                string? stringValue = null;
                int? arrayLength = null;
                if (type.IsString)
                {
                    stringValue = obj.AsString(maxLength: 2048);
                }
                else if (type.IsArray)
                {
                    arrayLength = obj.AsArray().Length;
                }

                var fields = new List<ClrFieldInfo>();
                foreach (var field in type.Fields)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var entry = new ClrFieldInfo
                    {
                        Name = field.Name ?? "<unnamed>",
                        TypeName = field.Type?.Name ?? field.ElementType.ToString()
                    };

                    try
                    {
                        if (field.IsObjectReference)
                        {
                            var refObj = obj.ReadObjectField(field.Name!);
                            entry.ObjectAddress = refObj.Address != 0 ? $"0x{refObj.Address:X16}" : "0x0000000000000000";
                            if (refObj.IsValid && refObj.Type != null)
                            {
                                entry.Value = refObj.Type.IsString
                                    ? $"\"{refObj.AsString(maxLength: 256)}\""
                                    : refObj.Type.Name;
                            }
                            else
                            {
                                entry.Value = "null";
                            }
                        }
                        else if (field.IsPrimitive)
                        {
                            entry.Value = ReadPrimitiveFieldString(obj, field);
                        }
                        else if (field.IsValueType)
                        {
                            var valAddr = field.GetAddress(obj.Address);
                            entry.Value = $"struct @ 0x{valAddr:X16}";
                        }
                    }
                    catch (Exception ex)
                    {
                        entry.Value = $"<unreadable: {ex.Message}>";
                    }

                    fields.Add(entry);
                    if (fields.Count >= 128)
                    {
                        break;
                    }
                }

                return new ClrDumpObjectResponse
                {
                    VsInstanceId = resolvedInstanceId,
                    Source = source,
                    Address = $"0x{obj.Address:X16}",
                    TypeName = type.Name ?? "<unknown>",
                    MethodTable = $"0x{type.MethodTable:X16}",
                    Size = obj.Size,
                    StringValue = stringValue,
                    ArrayLength = arrayLength,
                    Fields = fields,
                    Warnings = new List<BridgeWarning>()
                };
            }
        }
    }

    public async Task<ClrDumpHeapStatsResponse> DumpHeapStatsAsync(
        string? typeFilter,
        int? topN,
        string? vsInstanceId,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(topN ?? 30, 1, 200);
        var (resolvedInstanceId, target, source) = await OpenDataTargetAsync(vsInstanceId, cancellationToken).ConfigureAwait(false);
        using (target)
        {
            var runtime = CreateFirstRuntime(target);
            using (runtime)
            {
                var stats = new Dictionary<ulong, (string Name, long Count, ulong Size)>();
                long totalObjects = 0;
                ulong totalBytes = 0;

                foreach (var obj in runtime.Heap.EnumerateObjects())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!obj.IsValid || obj.Type == null)
                    {
                        continue;
                    }

                    var name = obj.Type.Name ?? "<unknown>";
                    if (!string.IsNullOrWhiteSpace(typeFilter) &&
                        name.IndexOf(typeFilter!, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    var mt = obj.Type.MethodTable;
                    var size = obj.Size;
                    totalObjects++;
                    totalBytes += size;

                    if (stats.TryGetValue(mt, out var existing))
                    {
                        stats[mt] = (existing.Name, existing.Count + 1, existing.Size + size);
                    }
                    else
                    {
                        stats[mt] = (name, 1, size);
                    }
                }

                var top = stats
                    .OrderByDescending(kv => kv.Value.Size)
                    .Take(limit)
                    .Select(kv => new ClrHeapTypeStat
                    {
                        MethodTable = $"0x{kv.Key:X16}",
                        TypeName = kv.Value.Name,
                        Count = kv.Value.Count,
                        TotalSize = kv.Value.Size
                    })
                    .ToList();

                return new ClrDumpHeapStatsResponse
                {
                    VsInstanceId = resolvedInstanceId,
                    Source = source,
                    ClrVersion = runtime.ClrInfo.Version.ToString(),
                    TotalObjects = totalObjects,
                    TotalBytes = totalBytes,
                    Types = top,
                    Warnings = new List<BridgeWarning>()
                };
            }
        }
    }

    public async Task<ClrGcHandlesResponse> DumpGcHandlesAsync(
        string? handleKind,
        string? typeFilter,
        int? maxResults,
        string? vsInstanceId,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(maxResults ?? 100, 1, 500);
        var (resolvedInstanceId, target, source) = await OpenDataTargetAsync(vsInstanceId, cancellationToken).ConfigureAwait(false);
        using (target)
        {
            var runtime = CreateFirstRuntime(target);
            using (runtime)
            {
                var entries = new List<ClrGcHandleEntry>();
                var truncated = false;

                foreach (var handle in runtime.EnumerateHandles())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var kindStr = handle.HandleKind.ToString();
                    if (!string.IsNullOrWhiteSpace(handleKind) &&
                        !kindStr.Equals(handleKind!.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var obj = handle.Object;
                    var typeName = obj.IsValid ? obj.Type?.Name : null;
                    if (!string.IsNullOrWhiteSpace(typeFilter) &&
                        (string.IsNullOrEmpty(typeName) || typeName!.IndexOf(typeFilter!, StringComparison.OrdinalIgnoreCase) < 0))
                    {
                        continue;
                    }

                    entries.Add(new ClrGcHandleEntry
                    {
                        HandleAddress = $"0x{handle.Address:X16}",
                        HandleKind = kindStr,
                        ObjectAddress = $"0x{obj.Address:X16}",
                        TypeName = typeName
                    });

                    if (entries.Count >= limit)
                    {
                        truncated = true;
                        break;
                    }
                }

                return new ClrGcHandlesResponse
                {
                    VsInstanceId = resolvedInstanceId,
                    Source = source,
                    TotalMatched = entries.Count,
                    Truncated = truncated,
                    Handles = entries,
                    Warnings = new List<BridgeWarning>()
                };
            }
        }
    }

    public void TryEnrichCrashSummaryWithManagedExceptions(
        DebuggerGetCrashSummaryResponse response,
        CancellationToken cancellationToken)
    {
        if (response == null || string.IsNullOrEmpty(response.DumpPath) || !File.Exists(response.DumpPath))
        {
            return;
        }

        try
        {
            using var target = DataTarget.LoadDump(response.DumpPath);
            if (target.ClrVersions.Length == 0)
            {
                return;
            }

            using var runtime = target.ClrVersions[0].CreateRuntime();
            var exceptions = CollectManagedExceptions(runtime, maxResults: 10, out _, cancellationToken);
            if (exceptions.Count == 0)
            {
                return;
            }

            response.ManagedExceptions = exceptions;
            var sb = new StringBuilder(response.FormattedSummary ?? string.Empty);
            sb.AppendLine();
            sb.AppendLine($"Managed Exceptions Found via ClrMD ({exceptions.Count}):");
            foreach (var ex in exceptions)
            {
                var tidTag = ex.ThreadId.HasValue ? $" [TID {ex.ThreadId.Value}]" : string.Empty;
                sb.AppendLine($"  - {ex.TypeName}{tidTag} @ {ex.Address}: {ex.Message}");
            }
            response.FormattedSummary = sb.ToString().TrimEnd();
        }
        catch
        {
            // Non-CLR dump or DAC unavailable: gracefully skip managed enrichment
        }
    }

    private async Task<(string VsInstanceId, DataTarget Target, string Source)> OpenDataTargetAsync(
        string? vsInstanceId,
        CancellationToken cancellationToken)
    {
        var info = await _bridgeService.DebuggerGetInfoAsync(vsInstanceId, cancellationToken).ConfigureAwait(false);
        if (!info.IsDebugging)
        {
            throw new BridgeServiceException(
                BridgeErrorCodes.DebuggerNotDebugging,
                "Cannot inspect CLR runtime when the debugger is not active.",
                false);
        }

        var resolvedId = string.IsNullOrEmpty(info.VsInstanceId) ? (vsInstanceId ?? string.Empty) : info.VsInstanceId;
        if (info.IsDump && !string.IsNullOrEmpty(info.DumpFilePath) && File.Exists(info.DumpFilePath))
        {
            return (resolvedId, DataTarget.LoadDump(info.DumpFilePath!), "clrmd_minidump");
        }

        if (info.CurrentProcessId is > 0)
        {
            return (resolvedId, DataTarget.AttachToProcess(info.CurrentProcessId.Value, suspend: false), "clrmd_live_process");
        }

        throw new BridgeServiceException(
            BridgeErrorCodes.DebuggerUnavailable,
            "No active process ID or Minidump path is available for ClrMD inspection.",
            false);
    }

    private static ClrRuntime CreateFirstRuntime(DataTarget target)
    {
        if (target.ClrVersions.Length == 0)
        {
            throw new BridgeServiceException(
                BridgeErrorCodes.DiagnosticsUnavailable,
                "No .NET CLR runtime (clr.dll / coreclr.dll) was detected in the target process or dump.",
                false);
        }

        try
        {
            return target.ClrVersions[0].CreateRuntime();
        }
        catch (Exception ex)
        {
            throw new BridgeServiceException(
                BridgeErrorCodes.DiagnosticsUnavailable,
                $"Failed to initialize ClrMD runtime (DAC may be missing for CLR {target.ClrVersions[0].Version}): {ex.Message}",
                false,
                ex);
        }
    }

    private static List<ManagedExceptionSummary> CollectManagedExceptions(
        ClrRuntime runtime,
        int maxResults,
        out bool truncated,
        CancellationToken cancellationToken)
    {
        truncated = false;
        var results = new List<ManagedExceptionSummary>();
        var seenAddresses = new HashSet<ulong>();

        // 1. Thread CurrentExceptions first (highest relevance)
        foreach (var thread in runtime.Threads)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var ex = thread.CurrentException;
            if (ex is { Address: > 0 } && seenAddresses.Add(ex.Address))
            {
                results.Add(ToExceptionSummary(ex, (int)thread.OSThreadId));
                if (results.Count >= maxResults)
                {
                    truncated = true;
                    return results;
                }
            }
        }

        // 2. Scan managed heap for Exception instances (skipping pre-allocated empty runtime singletons)
        foreach (var obj in runtime.Heap.EnumerateObjects())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!obj.IsValid || obj.Type == null || !obj.Type.IsException)
            {
                continue;
            }

            if (!seenAddresses.Add(obj.Address))
            {
                continue;
            }

            var clrEx = obj.AsException();
            if (clrEx == null)
            {
                continue;
            }

            // Skip empty pre-allocated OutOfMemory/StackOverflow/ExecutionEngine exceptions with no message and no stack
            if (string.IsNullOrEmpty(clrEx.Message) && clrEx.StackTrace.Length == 0)
            {
                continue;
            }

            results.Add(ToExceptionSummary(clrEx, threadId: null));
            if (results.Count >= maxResults)
            {
                truncated = true;
                break;
            }
        }

        return results;
    }

    private static ManagedExceptionSummary ToExceptionSummary(ClrException ex, int? threadId)
    {
        var stack = ex.StackTrace
            .Take(16)
            .Select(f => f.ToString())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        return new ManagedExceptionSummary
        {
            Address = $"0x{ex.Address:X16}",
            TypeName = ex.Type?.Name ?? "<unknown>",
            Message = ex.Message,
            HResult = $"0x{ex.HResult:X8}",
            ThreadId = threadId,
            StackTrace = stack.Count > 0 ? stack : null
        };
    }

    private static string? ReadPrimitiveFieldString(ClrObject obj, ClrInstanceField field) =>
        field.ElementType switch
        {
            ClrElementType.Boolean => obj.ReadField<bool>(field.Name!).ToString(),
            ClrElementType.Char => obj.ReadField<char>(field.Name!).ToString(),
            ClrElementType.Int8 => obj.ReadField<sbyte>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.UInt8 => obj.ReadField<byte>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.Int16 => obj.ReadField<short>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.UInt16 => obj.ReadField<ushort>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.Int32 => obj.ReadField<int>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.UInt32 => obj.ReadField<uint>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.Int64 => obj.ReadField<long>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.UInt64 => obj.ReadField<ulong>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.Float => obj.ReadField<float>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.Double => obj.ReadField<double>(field.Name!).ToString(CultureInfo.InvariantCulture),
            ClrElementType.NativeInt => $"0x{obj.ReadField<nint>(field.Name!):X}",
            ClrElementType.NativeUInt => $"0x{obj.ReadField<nuint>(field.Name!):X}",
            _ => null
        };

    internal static bool TryParseHexAddress(string raw, out ulong address)
    {
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed.Substring(2);
        }

        return ulong.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address);
    }
}
