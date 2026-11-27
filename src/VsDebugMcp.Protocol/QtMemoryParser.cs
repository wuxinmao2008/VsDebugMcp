using System;
using System.Text;

namespace VsDebugMcp.Protocol;

public sealed class QtParsedStringResult
{
    public bool Success { get; set; }
    public string? Value { get; set; }
    public int Length { get; set; }
    public string DetectedLayout { get; set; } = string.Empty;
    public int BytesRead { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Parses Qt 5 and Qt 6 QString / QByteArray memory layouts directly from raw process or dump memory.
/// </summary>
public static class QtMemoryParser
{
    private const int MaxReasonableQtStringLength = 1_000_000;
    private const long MaxReasonableQt5Offset = 4096;

    public static bool IsQtStringType(string? requestedType)
    {
        if (string.IsNullOrWhiteSpace(requestedType))
        {
            return false;
        }

        switch (requestedType!.Trim().ToLowerInvariant())
        {
            case "qstring":
            case "qt5_qstring":
            case "qt6_qstring":
            case "qbytearray":
            case "qt5_qbytearray":
            case "qt6_qbytearray":
                return true;
            default:
                return false;
        }
    }

    public static QtParsedStringResult TryReadQtStringOrByteArray(
        ulong address,
        string requestedType,
        int pointerSize,
        int maxChars,
        Func<ulong, int, byte[]?> readMemory)
    {
        if (address == 0)
        {
            return new QtParsedStringResult { Error = "Target address is null." };
        }

        if (pointerSize != 4 && pointerSize != 8)
        {
            pointerSize = 8;
        }

        var normalized = requestedType.Trim().ToLowerInvariant();
        bool isByteArray = normalized.Contains("qbytearray");
        bool forceQt5 = normalized.StartsWith("qt5_", StringComparison.Ordinal);
        bool forceQt6 = normalized.StartsWith("qt6_", StringComparison.Ordinal);

        int headerSize = forceQt5 ? pointerSize : pointerSize * 3;
        var header = readMemory(address, headerSize);
        if (header == null || header.Length < pointerSize)
        {
            return new QtParsedStringResult
            {
                Error = $"Failed to read Qt container header at 0x{address:X16}."
            };
        }

        if (forceQt6)
        {
            return TryParseQt6(header, pointerSize, maxChars, isByteArray, readMemory);
        }

        if (forceQt5)
        {
            return TryParseQt5(header, pointerSize, maxChars, isByteArray, readMemory);
        }

        // Auto-detect: try Qt 6 first when header has all 3 pointer-sized fields and looks valid.
        if (header.Length >= pointerSize * 3)
        {
            var qt6 = TryParseQt6(header, pointerSize, maxChars, isByteArray, readMemory, strictForAutoDetect: true);
            if (qt6.Success)
            {
                return qt6;
            }
        }

        var qt5 = TryParseQt5(header, pointerSize, maxChars, isByteArray, readMemory);
        if (qt5.Success)
        {
            return qt5;
        }

        if (header.Length >= pointerSize * 3)
        {
            var qt6Fallback = TryParseQt6(header, pointerSize, maxChars, isByteArray, readMemory, strictForAutoDetect: false);
            if (qt6Fallback.Success)
            {
                return qt6Fallback;
            }
        }

        return new QtParsedStringResult
        {
            Error = qt5.Error ?? "Unable to recognize Qt 5 or Qt 6 string layout at target address."
        };
    }

    private static QtParsedStringResult TryParseQt6(
        byte[] header,
        int pointerSize,
        int maxChars,
        bool isByteArray,
        Func<ulong, int, byte[]?> readMemory,
        bool strictForAutoDetect = false)
    {
        if (header.Length < pointerSize * 3)
        {
            return new QtParsedStringResult { Error = "Insufficient header bytes for Qt 6 layout." };
        }

        ulong d = ReadUIntPtr(header, 0, pointerSize);
        ulong ptr = ReadUIntPtr(header, pointerSize, pointerSize);
        long size = ReadIntPtr(header, pointerSize * 2, pointerSize);
        string typeName = isByteArray ? "qt6_qbytearray" : "qt6_qstring";

        if (size < 0 || size > MaxReasonableQtStringLength)
        {
            return new QtParsedStringResult { Error = $"Implausible Qt 6 size ({size})." };
        }

        if (d != 0 && !IsPlausiblePointer(d, pointerSize))
        {
            return new QtParsedStringResult { Error = $"Implausible Qt 6 d-pointer (0x{d:X16})." };
        }

        if (size == 0)
        {
            if (d == 0 && ptr == 0)
            {
                return new QtParsedStringResult
                {
                    Success = true,
                    Value = string.Empty,
                    Length = 0,
                    DetectedLayout = typeName,
                    BytesRead = header.Length
                };
            }

            if (strictForAutoDetect)
            {
                return new QtParsedStringResult { Error = "Ambiguous empty Qt 6 vs Qt 5 header." };
            }

            if (ptr == 0 || IsPlausiblePointer(ptr, pointerSize))
            {
                return new QtParsedStringResult
                {
                    Success = true,
                    Value = string.Empty,
                    Length = 0,
                    DetectedLayout = typeName,
                    BytesRead = header.Length
                };
            }

            return new QtParsedStringResult { Error = $"Implausible Qt 6 ptr (0x{ptr:X16})." };
        }

        if (!IsPlausiblePointer(ptr, pointerSize))
        {
            return new QtParsedStringResult { Error = $"Implausible Qt 6 data pointer (0x{ptr:X16})." };
        }

        int charsToRead = Math.Min((int)size, maxChars);
        int elemSize = isByteArray ? 1 : 2;
        int bytesToRead = charsToRead * elemSize;
        var raw = readMemory(ptr, bytesToRead);
        if (raw == null || raw.Length < elemSize)
        {
            return new QtParsedStringResult { Error = $"Failed to read Qt 6 string data at 0x{ptr:X16}." };
        }

        string text = DecodeText(raw, isByteArray);
        return new QtParsedStringResult
        {
            Success = true,
            Value = text,
            Length = (int)size,
            DetectedLayout = typeName,
            BytesRead = header.Length + raw.Length
        };
    }

    private static QtParsedStringResult TryParseQt5(
        byte[] header,
        int pointerSize,
        int maxChars,
        bool isByteArray,
        Func<ulong, int, byte[]?> readMemory)
    {
        ulong d = ReadUIntPtr(header, 0, pointerSize);
        string typeName = isByteArray ? "qt5_qbytearray" : "qt5_qstring";

        if (d == 0)
        {
            return new QtParsedStringResult { Error = "Qt 5 QArrayData* d is null." };
        }

        if (!IsPlausiblePointer(d, pointerSize))
        {
            return new QtParsedStringResult { Error = $"Implausible Qt 5 d-pointer (0x{d:X16})." };
        }

        // Qt 5 QArrayData layout:
        // x64: int ref (0..4), int size (4..8), uint alloc:31 (8..12), pad (12..16), qptrdiff offset (16..24)
        // x86: int ref (0..4), int size (4..8), uint alloc:31 (8..12), qptrdiff offset (12..16)
        int arrayDataHeaderSize = pointerSize == 8 ? 24 : 16;
        var arrayData = readMemory(d, arrayDataHeaderSize);
        if (arrayData == null || arrayData.Length < arrayDataHeaderSize)
        {
            return new QtParsedStringResult { Error = $"Failed to read Qt 5 QArrayData at 0x{d:X16}." };
        }

        int size = BitConverter.ToInt32(arrayData, 4);
        long offset = pointerSize == 8
            ? BitConverter.ToInt64(arrayData, 16)
            : BitConverter.ToInt32(arrayData, 12);

        if (size < 0 || size > MaxReasonableQtStringLength)
        {
            return new QtParsedStringResult { Error = $"Implausible Qt 5 size ({size}) at 0x{d:X16}." };
        }

        if (offset < arrayDataHeaderSize || offset > MaxReasonableQt5Offset)
        {
            return new QtParsedStringResult { Error = $"Implausible Qt 5 data offset ({offset}) at 0x{d:X16}." };
        }

        if (size == 0)
        {
            return new QtParsedStringResult
            {
                Success = true,
                Value = string.Empty,
                Length = 0,
                DetectedLayout = typeName,
                BytesRead = pointerSize + arrayData.Length
            };
        }

        ulong dataAddr = (ulong)((long)d + offset);
        int charsToRead = Math.Min(size, maxChars);
        int elemSize = isByteArray ? 1 : 2;
        int bytesToRead = charsToRead * elemSize;
        var raw = readMemory(dataAddr, bytesToRead);
        if (raw == null || raw.Length < elemSize)
        {
            return new QtParsedStringResult { Error = $"Failed to read Qt 5 string data at 0x{dataAddr:X16}." };
        }

        string text = DecodeText(raw, isByteArray);
        return new QtParsedStringResult
        {
            Success = true,
            Value = text,
            Length = size,
            DetectedLayout = typeName,
            BytesRead = pointerSize + arrayData.Length + raw.Length
        };
    }

    private static string DecodeText(byte[] raw, bool isByteArray)
    {
        if (isByteArray)
        {
            return Encoding.UTF8.GetString(raw);
        }

        int evenLen = raw.Length - (raw.Length % 2);
        return Encoding.Unicode.GetString(raw, 0, evenLen);
    }

    private static ulong ReadUIntPtr(byte[] buffer, int offset, int pointerSize) =>
        pointerSize == 4
            ? BitConverter.ToUInt32(buffer, offset)
            : BitConverter.ToUInt64(buffer, offset);

    private static long ReadIntPtr(byte[] buffer, int offset, int pointerSize) =>
        pointerSize == 4
            ? BitConverter.ToInt32(buffer, offset)
            : BitConverter.ToInt64(buffer, offset);

    private static bool IsPlausiblePointer(ulong ptr, int pointerSize)
    {
        if (ptr < 0x10000)
        {
            return false;
        }

        if (pointerSize == 8 && ptr > 0x00007FFFFFFFFFFFUL)
        {
            return false;
        }

        return true;
    }
}
