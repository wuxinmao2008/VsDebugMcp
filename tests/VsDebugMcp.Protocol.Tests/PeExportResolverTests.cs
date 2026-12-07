using System;
using System.Collections.Generic;
using System.Text;
using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Protocol.Tests;

public sealed class PeExportResolverTests
{
    [Fact]
    public void TryReadPeDebugInfo_ExtractsTimeDateStampAndCodeViewRsds()
    {
        const ulong baseAddr = 0x7FF800000000UL;
        var image = BuildSyntheticPeImage(
            timeDateStamp: 0x674F1234U,
            pdbGuid: new Guid("11223344-5566-7788-99AA-BBCCDDEEFF00"),
            pdbAge: 3,
            pdbName: @"D:\build\printConfigDll.pdb",
            exportName: "showConfDlg",
            exportRva: 0x2400U);

        byte[]? Reader(ulong addr, int size)
        {
            if (addr < baseAddr || addr >= baseAddr + (ulong)image.Length)
            {
                return null;
            }

            var off = (int)(addr - baseAddr);
            var len = Math.Min(size, image.Length - off);
            var slice = new byte[len];
            Buffer.BlockCopy(image, off, slice, 0, len);
            return slice;
        }

        Assert.True(PeExportResolver.TryReadPeDebugInfo(baseAddr, Reader, out var info));
        Assert.NotNull(info);
        Assert.Equal(0x674F1234U, info!.TimeDateStamp);
        Assert.Equal("11223344-5566-7788-99AA-BBCCDDEEFF00", info.PdbGuid);
        Assert.Equal(3, info.PdbAge);
        Assert.Equal(@"D:\build\printConfigDll.pdb", info.PdbName);
    }

    [Fact]
    public void TryResolveExportAddress_ResolvesModuleBangExportWithoutPdb()
    {
        const ulong baseAddr = 0x7FF810000000UL;
        var image = BuildSyntheticPeImage(
            timeDateStamp: 0x674F1234U,
            pdbGuid: Guid.NewGuid(),
            pdbAge: 1,
            pdbName: "printConfigDll.pdb",
            exportName: "showConfDlg",
            exportRva: 0x2400U);

        byte[]? Reader(ulong addr, int size)
        {
            if (addr < baseAddr || addr >= baseAddr + (ulong)image.Length)
            {
                return null;
            }

            var off = (int)(addr - baseAddr);
            var len = Math.Min(size, image.Length - off);
            var slice = new byte[len];
            Buffer.BlockCopy(image, off, slice, 0, len);
            return slice;
        }

        var modules = new List<ModuleRange>
        {
            new() { Name = "printConfigDll.dll", BaseAddress = baseAddr, EndAddress = baseAddr + 0x10000 }
        };

        Assert.True(PeExportResolver.TryResolveExportAddress("printConfigDll!showConfDlg", modules, Reader, out var addr, out var resolved));
        Assert.Equal(baseAddr + 0x2400UL, addr);
        Assert.NotNull(resolved);
        Assert.Equal("pe_export_table", resolved!.Source);
        Assert.Equal("printConfigDll.dll!showConfDlg", resolved.FormattedSymbol);
    }

    private static byte[] BuildSyntheticPeImage(
        uint timeDateStamp,
        Guid pdbGuid,
        int pdbAge,
        string pdbName,
        string exportName,
        uint exportRva)
    {
        var image = new byte[0x4000];
        // DOS header
        BitConverter.GetBytes((ushort)0x5A4D).CopyTo(image, 0);
        BitConverter.GetBytes(0x80).CopyTo(image, 0x3C);

        // PE header at 0x80
        const int pe = 0x80;
        BitConverter.GetBytes(0x00004550U).CopyTo(image, pe); // 'PE\0\0'
        BitConverter.GetBytes(timeDateStamp).CopyTo(image, pe + 8);
        BitConverter.GetBytes((ushort)0x20B).CopyTo(image, pe + 24); // PE32+
        BitConverter.GetBytes(16U).CopyTo(image, pe + 24 + 108); // NumberOfRvaAndSizes

        // DataDirectory[0] = Export (RVA 0x1000, Size 0x200)
        BitConverter.GetBytes(0x1000U).CopyTo(image, pe + 24 + 112);
        BitConverter.GetBytes(0x200U).CopyTo(image, pe + 24 + 112 + 4);

        // DataDirectory[6] = Debug (RVA 0x1800, Size 28)
        BitConverter.GetBytes(0x1800U).CopyTo(image, pe + 24 + 112 + (6 * 8));
        BitConverter.GetBytes(28U).CopyTo(image, pe + 24 + 112 + (6 * 8) + 4);

        // Export directory at 0x1000
        BitConverter.GetBytes(1U).CopyTo(image, 0x1000 + 16); // Base
        BitConverter.GetBytes(1U).CopyTo(image, 0x1000 + 20); // NumberOfFunctions
        BitConverter.GetBytes(1U).CopyTo(image, 0x1000 + 24); // NumberOfNames
        BitConverter.GetBytes(0x1040U).CopyTo(image, 0x1000 + 28); // AddressOfFunctions
        BitConverter.GetBytes(0x1050U).CopyTo(image, 0x1000 + 32); // AddressOfNames
        BitConverter.GetBytes(0x1060U).CopyTo(image, 0x1000 + 36); // AddressOfNameOrdinals

        BitConverter.GetBytes(exportRva).CopyTo(image, 0x1040);
        BitConverter.GetBytes(0x1070U).CopyTo(image, 0x1050);
        BitConverter.GetBytes((ushort)0).CopyTo(image, 0x1060);
        Encoding.ASCII.GetBytes(exportName + "\0").CopyTo(image, 0x1070);

        // Debug directory at 0x1800 (IMAGE_DEBUG_TYPE_CODEVIEW = 2)
        BitConverter.GetBytes(2U).CopyTo(image, 0x1800 + 12);
        var pdbBytes = Encoding.UTF8.GetBytes(pdbName + "\0");
        BitConverter.GetBytes((uint)(24 + pdbBytes.Length)).CopyTo(image, 0x1800 + 16);
        BitConverter.GetBytes(0x1900U).CopyTo(image, 0x1800 + 20);

        // RSDS CodeView record at 0x1900
        BitConverter.GetBytes(0x53445352U).CopyTo(image, 0x1900);
        pdbGuid.ToByteArray().CopyTo(image, 0x1904);
        BitConverter.GetBytes(pdbAge).CopyTo(image, 0x1914);
        pdbBytes.CopyTo(image, 0x1918);

        return image;
    }
}
