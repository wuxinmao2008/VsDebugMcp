using System;
using System.Collections.Generic;
using System.Text;
using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Protocol.Tests;

public sealed class QtMemoryParserTests
{
    [Fact]
    public void TryReadQtString_AutoDetectsQt6X64()
    {
        const ulong strObjAddr = 0x1000_0000;
        const ulong dPtr = 0x2000_0000;
        const ulong dataPtr = 0x2000_0018;
        const string expected = "TASK_2026_001";

        var mem = new Dictionary<ulong, byte[]>();
        var header = new byte[24];
        BitConverter.GetBytes(dPtr).CopyTo(header, 0);
        BitConverter.GetBytes(dataPtr).CopyTo(header, 8);
        BitConverter.GetBytes((long)expected.Length).CopyTo(header, 16);
        mem[strObjAddr] = header;
        mem[dataPtr] = Encoding.Unicode.GetBytes(expected);

        var result = QtMemoryParser.TryReadQtStringOrByteArray(
            strObjAddr,
            "qstring",
            pointerSize: 8,
            maxChars: 256,
            (addr, len) => Slice(mem, addr, len));

        Assert.True(result.Success);
        Assert.Equal("qt6_qstring", result.DetectedLayout);
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected.Length, result.Length);
    }

    [Fact]
    public void TryReadQtString_AutoDetectsQt5X64()
    {
        const ulong strObjAddr = 0x1000_0000;
        const ulong dPtr = 0x3000_0000;
        const string expected = "PrintJob_Qt5";

        var mem = new Dictionary<ulong, byte[]>();
        // Qt 5 QString is a single pointer `d` (8 bytes) followed by unrelated stack/struct garbage
        var header = new byte[24];
        BitConverter.GetBytes(dPtr).CopyTo(header, 0);
        BitConverter.GetBytes(0xDEAD_BEEF_CAFE_BABEUL).CopyTo(header, 8);
        BitConverter.GetBytes(123456789L).CopyTo(header, 16);
        mem[strObjAddr] = header;

        // Qt 5 QArrayData (24 bytes) + UTF-16 data immediately after
        var arrayData = new byte[24];
        BitConverter.GetBytes(1).CopyTo(arrayData, 0); // ref
        BitConverter.GetBytes(expected.Length).CopyTo(arrayData, 4); // size
        BitConverter.GetBytes(32u).CopyTo(arrayData, 8); // alloc
        BitConverter.GetBytes(24L).CopyTo(arrayData, 16); // offset = 24
        mem[dPtr] = arrayData;
        mem[dPtr + 24] = Encoding.Unicode.GetBytes(expected);

        var result = QtMemoryParser.TryReadQtStringOrByteArray(
            strObjAddr,
            "qstring",
            pointerSize: 8,
            maxChars: 256,
            (addr, len) => Slice(mem, addr, len));

        Assert.True(result.Success);
        Assert.Equal("qt5_qstring", result.DetectedLayout);
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected.Length, result.Length);
    }

    [Fact]
    public void TryReadQtByteArray_SupportsQt6AndQt5()
    {
        const ulong qt6Addr = 0x4000_0000;
        const ulong qt6Data = 0x4000_1000;
        const string expected = "utf8-payload";

        var mem = new Dictionary<ulong, byte[]>();
        var header = new byte[24];
        BitConverter.GetBytes(0UL).CopyTo(header, 0);
        BitConverter.GetBytes(qt6Data).CopyTo(header, 8);
        BitConverter.GetBytes((long)expected.Length).CopyTo(header, 16);
        mem[qt6Addr] = header;
        mem[qt6Data] = Encoding.UTF8.GetBytes(expected);

        var result = QtMemoryParser.TryReadQtStringOrByteArray(
            qt6Addr,
            "qbytearray",
            pointerSize: 8,
            maxChars: 256,
            (addr, len) => Slice(mem, addr, len));

        Assert.True(result.Success);
        Assert.Equal("qt6_qbytearray", result.DetectedLayout);
        Assert.Equal(expected, result.Value);
    }

    private static byte[]? Slice(Dictionary<ulong, byte[]> mem, ulong addr, int len)
    {
        if (!mem.TryGetValue(addr, out var data))
        {
            return null;
        }

        int copyLen = Math.Min(len, data.Length);
        var buf = new byte[copyLen];
        Array.Copy(data, 0, buf, 0, copyLen);
        return buf;
    }
}
