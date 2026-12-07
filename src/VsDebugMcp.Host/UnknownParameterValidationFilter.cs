using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace VsDebugMcp.Host;

internal static class UnknownParameterValidationFilter
{
    public static McpRequestFilter<CallToolRequestParams, CallToolResult> Filter =>
        next => async (context, cancellationToken) =>
        {
            if (context.MatchedPrimitive is McpServerTool tool)
            {
                var error = ValidateArguments(
                    tool.ProtocolTool.Name,
                    tool.ProtocolTool.InputSchema,
                    context.Params?.Arguments);
                if (error is not null)
                {
                    throw new McpException(error);
                }
            }

            return await next(context, cancellationToken).ConfigureAwait(false);
        };

    internal static string? ValidateArguments(
        string toolName,
        JsonElement inputSchema,
        IDictionary<string, JsonElement>? arguments)
    {
        if (arguments is null || arguments.Count == 0)
        {
            return null;
        }

        var validParameters = ExtractValidParameters(inputSchema);
        var unknownParameters = arguments.Keys
            .Where(key => !validParameters.Contains(key))
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        if (unknownParameters.Length == 0)
        {
            return null;
        }

        var validList = validParameters.Count > 0
            ? string.Join(", ", validParameters.OrderBy(k => k, StringComparer.Ordinal))
            : "(none)";

        return $"invalid_argument: Unknown parameter(s) for '{toolName}': {string.Join(", ", unknownParameters)}. Valid parameters: {validList}.";
    }

    private static HashSet<string> ExtractValidParameters(JsonElement inputSchema)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (inputSchema.ValueKind == JsonValueKind.Object &&
            inputSchema.TryGetProperty("properties", out var properties) &&
            properties.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in properties.EnumerateObject())
            {
                result.Add(prop.Name);
            }
        }

        return result;
    }
}
