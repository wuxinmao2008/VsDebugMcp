using System;
using System.Text;

namespace VsDebugMcp.Protocol;

public sealed class DotNetStringReadResult
{
    public bool Success { get; set; }
    public string? Value { get; set; }
    public int Length { get; set; }
    public int BytesRead { get; set; }
    public bool Truncated { get; set; }
    public string? Error { get; set; }
}

public static class DotNetMemoryParser
{
    public static bool IsDotNetStringType(string requestedType) =>
        requestedType is "dotnet_string" or "clr_string" or "net_string";

    /// <summary>
    /// Reads a managed System.String object at <paramref name="objectAddress"/>.
    /// x64 layout: [0x00] MethodTable (8B), [0x08] int32 m_stringLength (4B), [0x0C] char16 m_firstChar[].
    /// x86 layout: [0x00] MethodTable (4B), [0x04] int32 m_stringLength (4B), [0x08] char16 m_firstChar[].
    /// </summary>
    public static DotNetStringReadResult TryReadDotNetString(
        ulong objectAddress,
        int ptrSize,
        int maxChars,
        Func<ulong, int, byte[]?> readMemory)
    {
        if (objectAddress == 0 || readMemory == null)
        {
            return new DotNetStringReadResult { Success = false, Error = "Invalid address or memory reader." };
        }

        var lenOffset = ptrSize == 4 ? 4 : 8;
        var charsOffset = lenOffset + 4;

        var header = readMemory(objectAddress, charsOffset);
        if (header == null || header.Length < charsOffset)
        {
            return new DotNetStringReadResult
            {
                Success = false,
                Error = $"Failed to read .NET String header at 0x{objectAddress:X16}."
            };
        }

        var stringLength = BitConverter.ToInt32(header, lenOffset);
        if (stringLength < 0 || stringLength > 1_000_000)
        {
            return new DotNetStringReadResult
            {
                Success = false,
                Error = $"Invalid .NET String length ({stringLength}) at 0x{objectAddress:X16}. Ensure address points to a System.String object."
            };
        }

        if (stringLength == 0)
        {
            return new DotNetStringReadResult
            {
                Success = true,
                Value = string.Empty,
                Length = 0,
                BytesRead = header.Length,
                Truncated = false
            };
        }

        var charsToRead = Math.Min(stringLength, Math.Max(1, maxChars));
        var byteCount = charsToRead * 2;
        var charBytes = readMemory(objectAddress + (ulong)charsOffset, byteCount);
        if (charBytes == null || charBytes.Length < 2)
        {
            return new DotNetStringReadResult
            {
                Success = false,
                Error = $"Failed to read .NET String characters at 0x{objectAddress + (ulong)charsOffset:X16}."
            };
        }

        var actualBytes = charBytes.Length & ~1;
        var decoded = Encoding.Unicode.GetString(charBytes, 0, actualBytes);
        return new DotNetStringReadResult
        {
            Success = true,
            Value = decoded,
            Length = stringLength,
            BytesRead = header.Length + actualBytes,
            Truncated = stringLength > (actualBytes / 2)
        };
    }
}
