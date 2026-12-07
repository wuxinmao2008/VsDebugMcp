using System.Text.Json;
using Xunit;

namespace VsDebugMcp.Host.Tests;

public sealed class UnknownParameterValidationFilterTests
{
    private static JsonElement ParseSchema(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static IDictionary<string, JsonElement> ParseArgs(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var dict = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            dict[prop.Name] = prop.Value.Clone();
        }

        return dict;
    }

    [Fact]
    public void ValidateArguments_AllowsKnownParameters()
    {
        var schema = ParseSchema("""
            {
              "type": "object",
              "properties": {
                "address": { "type": "string" },
                "byteCount": { "type": "integer" }
              }
            }
            """);
        var args = ParseArgs("""{ "address": "0x1000", "byteCount": 128 }""");

        var error = UnknownParameterValidationFilter.ValidateArguments("vs_debugger_read_memory", schema, args);

        Assert.Null(error);
    }

    [Fact]
    public void ValidateArguments_RejectsUnknownParameterAndListsValidOnes()
    {
        var schema = ParseSchema("""
            {
              "type": "object",
              "properties": {
                "address": { "type": "string" },
                "byteCount": { "type": "integer" },
                "displayFormat": { "type": "string" }
              }
            }
            """);
        var args = ParseArgs("""{ "address": "0x1000", "length": 128 }""");

        var error = UnknownParameterValidationFilter.ValidateArguments("vs_debugger_read_memory", schema, args);

        Assert.NotNull(error);
        Assert.Contains("invalid_argument", error, StringComparison.Ordinal);
        Assert.Contains("length", error, StringComparison.Ordinal);
        Assert.Contains("byteCount", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateArguments_RejectsArgumentsWhenToolHasNoProperties()
    {
        var schema = ParseSchema("""{ "type": "object" }""");
        var args = ParseArgs("""{ "extra": true }""");

        var error = UnknownParameterValidationFilter.ValidateArguments("vs_health", schema, args);

        Assert.NotNull(error);
        Assert.Contains("invalid_argument", error, StringComparison.Ordinal);
        Assert.Contains("extra", error, StringComparison.Ordinal);
        Assert.Contains("(none)", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateArguments_AllowsEmptyArguments()
    {
        var schema = ParseSchema("""{ "type": "object" }""");

        Assert.Null(UnknownParameterValidationFilter.ValidateArguments("vs_health", schema, null));
        Assert.Null(UnknownParameterValidationFilter.ValidateArguments(
            "vs_health",
            schema,
            new Dictionary<string, JsonElement>()));
    }
}
