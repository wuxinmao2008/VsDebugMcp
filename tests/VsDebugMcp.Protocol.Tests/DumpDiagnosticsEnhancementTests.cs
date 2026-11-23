using System;
using System.Collections.Generic;
using System.Text;
using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Protocol.Tests;

public sealed class DumpDiagnosticsEnhancementTests
{
    [Fact]
    public void ExtractUtf16Strings_ExtractsAllStringsIncludingAfterHeaderAndCjk()
    {
        // Simulate a 24-byte QStringData header followed by "Station2", null terminator, and "台板"
        var buffer = new byte[64];
        buffer[0] = 0x01; // non-printable header bytes
        buffer[4] = 0x08; // size=8

        var str1 = Encoding.Unicode.GetBytes("Station2");
        Buffer.BlockCopy(str1, 0, buffer, 24, str1.Length);

        var str2 = Encoding.Unicode.GetBytes("台板");
        Buffer.BlockCopy(str2, 0, buffer, 44, str2.Length);

        var strings = MinidumpParser.ExtractUtf16Strings(buffer, 0x0000010000001000UL, minLength: 2);

        Assert.Equal(2, strings.Count);
        Assert.Equal("Station2", strings[0].Text);
        Assert.Equal("+0x0018", strings[0].Offset);
        Assert.Equal("0x0000010000001018", strings[0].Address);
        Assert.Equal("台板", strings[1].Text);
        Assert.Equal("+0x002C", strings[1].Offset);
    }

    [Fact]
    public void FormatMemoryPointers_FormatsLittleEndian64BitAndAnnotatesModules()
    {
        var buffer = new byte[16];
        // Pointer 0: 0x00007FFE2F7CE0D6
        BitConverter.GetBytes(0x00007FFE2F7CE0D6UL).CopyTo(buffer, 0);
        // Pointer 1: 0x0000000000000002 (small integer, not resolved)
        BitConverter.GetBytes(2UL).CopyTo(buffer, 8);

        var (entries, formatted) = MinidumpParser.FormatMemoryPointers(
            buffer,
            0x000001A200001000UL,
            addr => addr == 0x00007FFE2F7CE0D6UL ? "PrintProcDll.dll+0x11E0D6" : null);

        Assert.Equal(2, entries.Count);
        Assert.Equal("0x00007FFE2F7CE0D6", entries[0].ValueHex);
        Assert.Equal("PrintProcDll.dll+0x11E0D6", entries[0].ResolvedSymbol);
        Assert.Equal("0x0000000000000002", entries[1].ValueHex);
        Assert.Null(entries[1].ResolvedSymbol);
        Assert.Contains("PrintProcDll.dll+0x11E0D6", formatted);
    }

    [Fact]
    public void DisassembleMemoryBytesWithContext_SynchronizesBeforeTargetAndAnnotatesCalls()
    {
        // Base = 0x180001000
        // 0x180001000: 48 83 EC 28        sub rsp, 28h
        // 0x180001004: E8 07 00 00 00     call 0x180001010 (rel32 = +7)
        // 0x180001009: 48 83 C4 28        add rsp, 28h  <-- targetAddress
        // 0x18000100D: C3                 ret
        var code = new byte[]
        {
            0x48, 0x83, 0xEC, 0x28,
            0xE8, 0x07, 0x00, 0x00, 0x00,
            0x48, 0x83, 0xC4, 0x28,
            0xC3
        };

        var instructions = MinidumpParser.DisassembleMemoryBytesWithContext(
            code,
            0x180001000UL,
            0x180001009UL,
            bitness: 64,
            instructionCount: 10,
            instructionsBefore: 2,
            callTargetResolver: addr => addr == 0x180001010UL ? "PrintProcDll.dll!Config::GetInstance" : null);

        Assert.Equal(4, instructions.Count);
        Assert.True(instructions[2].IsCurrentInstruction);
        Assert.Equal("0x0000000180001009", instructions[2].Address);
        Assert.Equal("PrintProcDll.dll!Config::GetInstance", instructions[1].Symbol);

        var formatted = MinidumpParser.FormatDisassemblyText(instructions);
        Assert.Contains("; PrintProcDll.dll!Config::GetInstance", formatted);
        Assert.Contains(">>> 0x0000000180001009:", formatted);
    }

    [Fact]
    public void PeExportResolver_ResolvesSyntheticPeExportsAndPdata()
    {
        const ulong modBase = 0x00007FFE2F6B0000UL;
        var image = new byte[0x2000];

        // DOS header
        BitConverter.GetBytes((ushort)0x5A4D).CopyTo(image, 0); // 'MZ'
        BitConverter.GetBytes(0x80).CopyTo(image, 0x3C); // e_lfanew = 0x80

        // PE header at 0x80
        BitConverter.GetBytes(0x00004550U).CopyTo(image, 0x80); // 'PE\0\0'
        BitConverter.GetBytes((ushort)0x20B).CopyTo(image, 0x80 + 24); // PE32+
        BitConverter.GetBytes(16U).CopyTo(image, 0x80 + 24 + 108); // NumberOfRvaAndSizes

        // DataDirectory[0] = Export Table at RVA 0x1000, size 0x200
        BitConverter.GetBytes(0x1000U).CopyTo(image, 0x80 + 24 + 112);
        BitConverter.GetBytes(0x200U).CopyTo(image, 0x80 + 24 + 116);

        // DataDirectory[3] = Exception (.pdata) at RVA 0x1400, size 24 (2 entries)
        BitConverter.GetBytes(0x1400U).CopyTo(image, 0x80 + 24 + 112 + (3 * 8));
        BitConverter.GetBytes(24U).CopyTo(image, 0x80 + 24 + 116 + (3 * 8));

        // IMAGE_EXPORT_DIRECTORY at 0x1000
        BitConverter.GetBytes(2U).CopyTo(image, 0x1000 + 20); // NumberOfFunctions
        BitConverter.GetBytes(2U).CopyTo(image, 0x1000 + 24); // NumberOfNames
        BitConverter.GetBytes(0x1040U).CopyTo(image, 0x1000 + 28); // AddressOfFunctions
        BitConverter.GetBytes(0x1050U).CopyTo(image, 0x1000 + 32); // AddressOfNames
        BitConverter.GetBytes(0x1060U).CopyTo(image, 0x1000 + 36); // AddressOfNameOrdinals

        // Functions: [0] = 0x500, [1] = 0x800
        BitConverter.GetBytes(0x500U).CopyTo(image, 0x1040);
        BitConverter.GetBytes(0x800U).CopyTo(image, 0x1044);

        // Names: [0] -> 0x1080 ("PlainFunc"), [1] -> 0x10A0 ("?GetInstance@Config@@SAAEAV1@H@Z")
        BitConverter.GetBytes(0x1080U).CopyTo(image, 0x1050);
        BitConverter.GetBytes(0x10A0U).CopyTo(image, 0x1054);

        // Ordinals: [0] = 0, [1] = 1
        BitConverter.GetBytes((ushort)0).CopyTo(image, 0x1060);
        BitConverter.GetBytes((ushort)1).CopyTo(image, 0x1062);

        Encoding.ASCII.GetBytes("PlainFunc\0").CopyTo(image, 0x1080);
        Encoding.ASCII.GetBytes("?GetInstance@Config@@SAAEAV1@H@Z\0").CopyTo(image, 0x10A0);

        // .pdata at 0x1400
        BitConverter.GetBytes(0x500U).CopyTo(image, 0x1400);
        BitConverter.GetBytes(0x600U).CopyTo(image, 0x1404);
        BitConverter.GetBytes(0x1500U).CopyTo(image, 0x1408);

        var modules = new List<ModuleRange>
        {
            new()
            {
                Name = @"C:\App\PrintProcDll.dll",
                Path = @"C:\App\PrintProcDll.dll",
                BaseAddress = modBase,
                EndAddress = modBase + (ulong)image.Length
            }
        };

        byte[]? ReadMem(ulong addr, int size)
        {
            if (addr < modBase || addr >= modBase + (ulong)image.Length)
            {
                return null;
            }
            int off = (int)(addr - modBase);
            int avail = Math.Min(size, image.Length - off);
            var buf = new byte[avail];
            Buffer.BlockCopy(image, off, buf, 0, avail);
            return buf;
        }

        PeExportResolver.ClearCache();

        var resolvedExact = PeExportResolver.ResolveAddress(modBase + 0x500, modules, ReadMem);
        Assert.Equal("PrintProcDll.dll", resolvedExact.ModuleName);
        Assert.Equal("PlainFunc", resolvedExact.NearestExportSymbol);
        Assert.Equal(0UL, resolvedExact.SymbolOffset);
        Assert.Equal("PrintProcDll.dll!PlainFunc", resolvedExact.FormattedSymbol);

        var resolvedOffset = PeExportResolver.ResolveAddress(modBase + 0x820, modules, ReadMem);
        Assert.Equal("PrintProcDll.dll", resolvedOffset.ModuleName);
        Assert.Equal(0x20UL, resolvedOffset.SymbolOffset);
        Assert.Contains("GetInstance", resolvedOffset.NearestExportSymbol);
        Assert.Equal("pe_export_table", resolvedOffset.Source);

        var resolvedUnmapped = PeExportResolver.ResolveAddress(0x12345678UL, modules, ReadMem);
        Assert.Equal("unmapped", resolvedUnmapped.Source);

        Assert.True(PeExportResolver.TryFindRuntimeFunction(modBase, 0x550, modules, ReadMem, out var beginRva, out var endRva, out var unwindRva));
        Assert.Equal(0x500U, beginRva);
        Assert.Equal(0x600U, endRva);
        Assert.Equal(0x1500U, unwindRva);
    }
}
