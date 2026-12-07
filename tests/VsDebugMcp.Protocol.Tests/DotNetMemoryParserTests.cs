using System;
using System.Text;
using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Protocol.Tests;

public sealed class DotNetMemoryParserTests
{
    [Fact]
    public void TryReadDotNetString_ReadsX64ManagedString()
    {
        const ulong objAddr = 0x000001F9AB534FACUL;
        const string expected = "NullReferenceException in MissionPage";
        var utf16 = Encoding.Unicode.GetBytes(expected);
        var mem = new byte[12 + utf16.Length];
        BitConverter.GetBytes(0x7FF812345678UL).CopyTo(mem, 0); // MethodTable
        BitConverter.GetBytes(expected.Length).CopyTo(mem, 8);  // m_stringLength
        utf16.CopyTo(mem, 12);

        byte[]? Reader(ulong addr, int size)
        {
            var off = (int)(addr - objAddr);
            if (off < 0 || off >= mem.Length) return null;
            var len = Math.Min(size, mem.Length - off);
            var slice = new byte[len];
            Buffer.BlockCopy(mem, off, slice, 0, len);
            return slice;
        }

        var result = DotNetMemoryParser.TryReadDotNetString(objAddr, ptrSize: 8, maxChars: 256, Reader);

        Assert.True(result.Success);
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected.Length, result.Length);
        Assert.False(result.Truncated);
    }

    [Fact]
    public void TryReadDotNetString_TruncatesWhenExceedingMaxChars()
    {
        const ulong objAddr = 0x10000000UL;
        var utf16 = Encoding.Unicode.GetBytes("ABCDEFGHIJ");
        var mem = new byte[8 + utf16.Length];
        BitConverter.GetBytes(0x12345678U).CopyTo(mem, 0); // x86 MethodTable
        BitConverter.GetBytes(10).CopyTo(mem, 4);
        utf16.CopyTo(mem, 8);

        byte[]? Reader(ulong addr, int size)
        {
            var off = (int)(addr - objAddr);
            if (off < 0 || off >= mem.Length) return null;
            var len = Math.Min(size, mem.Length - off);
            var slice = new byte[len];
            Buffer.BlockCopy(mem, off, slice, 0, len);
            return slice;
        }

        var result = DotNetMemoryParser.TryReadDotNetString(objAddr, ptrSize: 4, maxChars: 4, Reader);

        Assert.True(result.Success);
        Assert.Equal("ABCD", result.Value);
        Assert.Equal(10, result.Length);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void TryReadDotNetString_RejectsInvalidLength()
    {
        const ulong objAddr = 0x20000000UL;
        var mem = new byte[16];
        BitConverter.GetBytes(-5).CopyTo(mem, 8);

        var result = DotNetMemoryParser.TryReadDotNetString(objAddr, ptrSize: 8, maxChars: 64, (_, _) => mem);

        Assert.False(result.Success);
        Assert.Contains("Invalid .NET String length", result.Error);
    }
}
