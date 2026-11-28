using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Protocol.Tests;

public sealed class PdbSymbolSearcherTests
{
    [Theory]
    [InlineData("PrintApp!*PrinterService*instance*", null, "PrintApp", "*PrinterService*instance*")]
    [InlineData("PrintApp!*PrinterService*", "ExplicitMod", "ExplicitMod", "*PrinterService*")]
    [InlineData("*mCurrentTaskId*", null, null, "*mCurrentTaskId*")]
    [InlineData("*!*g_customSignal*", null, null, "*g_customSignal*")]
    public void ParsePattern_SplitsModuleAndSymbolPattern(
        string rawPattern,
        string? explicitMod,
        string? expectedMod,
        string expectedSym)
    {
        var (mod, sym) = PdbSymbolSearcher.ParsePattern(rawPattern, explicitMod);
        Assert.Equal(expectedMod, mod);
        Assert.Equal(expectedSym, sym);
    }

    [Theory]
    [InlineData("PrinterService::instance", "*PrinterService*instance*", true)]
    [InlineData("PrinterService::instance", "*printerservice*INSTANCE*", true)]
    [InlineData("CsxPrintSession::mCurrentTaskId", "*mCurrentTaskId*", true)]
    [InlineData("MainWindow::onPrint", "*PrinterService*", false)]
    [InlineData("g_signal_1", "g_signal_?", true)]
    [InlineData("g_signal_10", "g_signal_?", false)]
    public void MatchesWildcard_MatchesCaseInsensitively(string text, string pattern, bool expected)
    {
        Assert.Equal(expected, PdbSymbolSearcher.MatchesWildcard(text, pattern));
    }
}
