using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Host.Tests;

public sealed class ClrDiagnosticsServiceTests
{
    [Theory]
    [InlineData("0x000001f9ab534fac", true, 0x000001f9ab534facUL)]
    [InlineData("1f9ab534fac", true, 0x000001f9ab534facUL)]
    [InlineData("not_a_hex", false, 0UL)]
    public void TryParseHexAddress_ParsesCorrectly(string input, bool expectedOk, ulong expectedAddr)
    {
        var ok = ClrDiagnosticsService.TryParseHexAddress(input, out var addr);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedAddr, addr);
    }

    [Fact]
    public void TryEnrichCrashSummaryWithManagedExceptions_SkipsGracefullyWhenDumpMissing()
    {
        var svc = new ClrDiagnosticsService(null!);
        var resp = new DebuggerGetCrashSummaryResponse
        {
            DumpPath = Path.Combine(Path.GetTempPath(), $"missing_{Guid.NewGuid():N}.dmp"),
            HasException = false,
            FormattedSummary = "Base summary"
        };

        svc.TryEnrichCrashSummaryWithManagedExceptions(resp, CancellationToken.None);

        Assert.Null(resp.ManagedExceptions);
        Assert.Equal("Base summary", resp.FormattedSummary);
    }
}
