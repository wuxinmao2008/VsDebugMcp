namespace VsDebugMcp.Protocol.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using VsDebugMcp.Protocol;
using Xunit;

public class DebugEnvironmentHelperTests
{
    [Fact]
    public void ParseEnvironmentLines_ParsesValidLinesCorrectly()
    {
        string raw = @"
# This is a comment
PATH=C:\Qt\5.12.2\bin;%PATH%
MY_VAR=value_1
EQUALS_VAR=foo=bar=baz

";
        var parsed = DebugEnvironmentHelper.ParseEnvironmentLines(raw);

        Assert.Equal(3, parsed.Count);
        Assert.Equal(@"C:\Qt\5.12.2\bin;%PATH%", parsed["PATH"]);
        Assert.Equal("value_1", parsed["MY_VAR"]);
        Assert.Equal("foo=bar=baz", parsed["EQUALS_VAR"]);
    }

    [Fact]
    public void ExpandVariables_ExpandsKnownTokens()
    {
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ROOT"] = @"C:\MyApp",
            ["VERSION"] = "1.0"
        };

        var result = DebugEnvironmentHelper.ExpandVariables(@"%ROOT%\bin\%VERSION%\app.dll;%UNKNOWN%", lookup);

        Assert.Equal(@"C:\MyApp\bin\1.0\app.dll;%UNKNOWN%", result);
    }

    [Fact]
    public void MergeEnvironment_MergesBaseProjectAndUserWithExpansion()
    {
        var baseEnv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PATH"] = @"C:\Windows;C:\Windows\System32",
            ["SYSTEMROOT"] = @"C:\Windows",
            ["FOO"] = "base"
        };

        var projectEnv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PATH"] = @"C:\Qt\bin;%PATH%",
            ["FOO"] = "project"
        };

        var userEnv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CUSTOM_DEBUG"] = "1",
            ["FOO"] = "user"
        };

        var merged = DebugEnvironmentHelper.MergeEnvironment(baseEnv, projectEnv, userEnv);

        Assert.Equal(@"C:\Qt\bin;C:\Windows;C:\Windows\System32", merged["PATH"]);
        Assert.Equal(@"C:\Windows", merged["SYSTEMROOT"]);
        Assert.Equal("user", merged["FOO"]);
        Assert.Equal("1", merged["CUSTOM_DEBUG"]);
    }

    [Fact]
    public void EnhanceQtEnvironment_ReplacesMacroAndInjectsBin()
    {
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PATH"] = @"$(QtDllPath);C:\Windows",
            ["OTHER"] = "foo"
        };

        // Create a temporary simulated Qt bin directory for testing
        var tempQt = Path.Combine(Path.GetTempPath(), "qt_test_" + Guid.NewGuid().ToString("N"));
        var tempBin = Path.Combine(tempQt, "bin");
        Directory.CreateDirectory(tempBin);

        try
        {
            DebugEnvironmentHelper.EnhanceQtEnvironment(
                env,
                projectContentOrPath: "QtSettings in project.vcxproj",
                getSystemEnv: name => name == "QTDIR" ? tempQt : null);

            // $(QtDllPath) should have been replaced with tempBin
            Assert.Contains(tempBin, env["PATH"]);
            Assert.DoesNotContain("$(QtDllPath)", env["PATH"]);
            Assert.Equal(tempQt, env["QTDIR"]);
        }
        finally
        {
            try { Directory.Delete(tempQt, true); } catch { }
        }
    }

    [Fact]
    public void BuildWin32EnvironmentBlock_GeneratesDoubleNullTerminatedString()
    {
        var env = new Dictionary<string, string>
        {
            ["BBB"] = "2",
            ["AAA"] = "1"
        };

        var block = DebugEnvironmentHelper.BuildWin32EnvironmentBlock(env);
        Assert.NotNull(block);

        // Win32 format: "AAA=1\0BBB=2\0\0"
        var expected = "AAA=1\0BBB=2\0\0";
        Assert.Equal(expected, block);
    }
}
