using System.Diagnostics;
using System.Text;
using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Host.Tests;

public sealed class MemorySearchServiceTests
{
    [Fact]
    public void CompilePattern_AutoDetectsHexAsUint64AndTextAsUtf8()
    {
        var ptr = MemorySearchService.CompilePattern("0x1f9ab534fac", null);
        Assert.Equal("uint64", ptr.PatternType);
        Assert.Equal(8, ptr.Bytes.Length);
        Assert.Equal(8, ptr.DefaultAlignment);
        Assert.Equal(0x000001f9ab534facUL, BitConverter.ToUInt64(ptr.Bytes, 0));

        var txt = MemorySearchService.CompilePattern("::SetCallback", "auto");
        Assert.Equal("utf8", txt.PatternType);
        Assert.Equal(1, txt.DefaultAlignment);
        Assert.Equal("::SetCallback", Encoding.UTF8.GetString(txt.Bytes));
    }

    [Fact]
    public void CompilePattern_BytesSupportsWildcards()
    {
        var pat = MemorySearchService.CompilePattern("48 8B ?? 12", "bytes");
        Assert.Equal("bytes", pat.PatternType);
        Assert.Equal(new byte[] { 0x48, 0x8B, 0x00, 0x12 }, pat.Bytes);
        Assert.Equal(new byte[] { 0xFF, 0xFF, 0x00, 0xFF }, pat.Mask);
    }

    [Fact]
    public void ParseRegionFilter_ParsesAllVariants()
    {
        Assert.Equal("all", MemorySearchService.ParseRegionFilter(null).Mode);
        Assert.Equal("modules", MemorySearchService.ParseRegionFilter("modules").Mode);
        Assert.Equal("non_module", MemorySearchService.ParseRegionFilter("heaps").Mode);

        var range = MemorySearchService.ParseRegionFilter("0x1000-0x5000");
        Assert.Equal("range", range.Mode);
        Assert.Equal(0x1000UL, range.StartAddress);
        Assert.Equal(0x5000UL, range.EndAddress);

        var mod = MemorySearchService.ParseRegionFilter("Qt5Core");
        Assert.Equal("module_name", mod.Mode);
        Assert.Equal("Qt5Core", mod.ModuleName);
    }

    [Fact]
    public void ScanBuffer_FindsAlignedUint64AndWildcardBytesAndRespectsMaxResults()
    {
        var buf = new byte[64];
        BitConverter.GetBytes(0x000001F9AB534FACUL).CopyTo(buf, 8);
        BitConverter.GetBytes(0x000001F9AB534FACUL).CopyTo(buf, 32);

        var pat = MemorySearchService.CompilePattern("0x1f9ab534fac", "uint64");
        var modules = new List<ModuleRange>
        {
            new() { Name = "ColoursCore.dll", BaseAddress = 0x10000000, EndAddress = 0x10010000 }
        };
        var matches = new List<MemorySearchMatch>();
        var truncated = false;

        MemorySearchService.ScanBuffer(buf, buf.Length, 0x10001000, pat, 8, modules, matches, maxResults: 1, ref truncated);

        Assert.True(truncated);
        Assert.Single(matches);
        Assert.Equal("0x0000000010001008", matches[0].Address);
        Assert.Equal("ColoursCore.dll", matches[0].Module);
        Assert.Equal("0x1008", matches[0].OffsetInModule);
    }

    [Fact]
    public void SearchMinidumpFile_FindsUtf16PatternAcrossDumpStream()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"vsdbg_search_{Guid.NewGuid():N}.dmp");
        try
        {
            var payload = Encoding.Unicode.GetBytes("Before::SetCallback::After");
            WriteMinimalMemoryListDump(tempPath, 0x0000020000001000UL, payload);

            var pat = MemorySearchService.CompilePattern("::SetCallback", "utf16le");
            var filter = MemorySearchService.ParseRegionFilter("all");
            var sw = Stopwatch.StartNew();

            var resp = MemorySearchService.SearchMinidumpFile(
                "vs-test",
                1234,
                tempPath,
                "::SetCallback",
                pat,
                filter,
                maxResults: 10,
                timeoutMs: 5000,
                alignment: 2,
                sw,
                CancellationToken.None);

            Assert.Equal("minidump_stream", resp.Source);
            Assert.Equal(1, resp.TotalMatches);
            Assert.Equal("0x000002000000100C", resp.Matches[0].Address);
            Assert.Contains("::SetCallback", resp.Matches[0].ContextText);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static void WriteMinimalMemoryListDump(string path, ulong virtualAddress, byte[] data)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        // Header (32 bytes): Signature 'MDMP', Version, NumberOfStreams=1, StreamDirectoryRva=32, CheckSum, TimeDateStamp, Flags
        bw.Write(0x504D444DU);
        bw.Write(0xA793U);
        bw.Write(1U);
        bw.Write(32U);
        bw.Write(0U);
        bw.Write(0U);
        bw.Write(0UL);

        // StreamDirectory[0] at offset 32 (12 bytes): StreamType=5 (MemoryListStream), DataSize=20, Rva=44
        bw.Write(5U);
        bw.Write(20U);
        bw.Write(44U);

        // MemoryListStream at offset 44: NumberOfMemoryRanges=1 (4 bytes) + MINIDUMP_MEMORY_DESCRIPTOR (16 bytes)
        bw.Write(1U);
        bw.Write(virtualAddress);
        bw.Write((uint)data.Length);
        bw.Write(64U); // RVA of data

        bw.Write(data);
    }
}
