namespace VsDebugMcp.Protocol;

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Helper class for parsing, merging, expanding, and encoding environment variables
/// for debugger process launching (e.g. LocalDebuggerEnvironment, Win32 bstrEnv, and Qt/CUDA injection).
/// </summary>
public static class DebugEnvironmentHelper
{
    private static readonly Regex VarRegex = new Regex(@"%([a-zA-Z0-9_()]+)%", RegexOptions.Compiled);

    /// <summary>
    /// Parses newline-delimited or semicolon-delimited environment variable definitions.
    /// Each valid line should follow the format "NAME=VALUE".
    /// </summary>
    public static Dictionary<string, string> ParseEnvironmentLines(string? rawEnv)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(rawEnv))
        {
            return result;
        }

        var lines = rawEnv!.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
            {
                continue;
            }

            var eqIndex = line.IndexOf('=');
            if (eqIndex <= 0)
            {
                continue;
            }

            var key = line.Substring(0, eqIndex).Trim();
            var val = line.Substring(eqIndex + 1);

            if (!string.IsNullOrEmpty(key))
            {
                result[key] = val;
            }
        }

        return result;
    }

    /// <summary>
    /// Expands '%VAR%' tokens inside a value string using the provided variable lookup dictionary.
    /// </summary>
    public static string ExpandVariables(string value, IDictionary<string, string> lookup)
    {
        if (string.IsNullOrEmpty(value) || !value.Contains("%"))
        {
            return value;
        }

        return VarRegex.Replace(value, match =>
        {
            var varName = match.Groups[1].Value;
            if (lookup.TryGetValue(varName, out var foundVal))
            {
                return foundVal ?? string.Empty;
            }

            return match.Value; // Keep unchanged if not found
        });
    }

    /// <summary>
    /// Merges base host environment, project-level debug settings environment, and explicit user-specified environment.
    /// Values referencing '%VAR%' are expanded against the existing merged environment.
    /// </summary>
    public static Dictionary<string, string> MergeEnvironment(
        IDictionary<string, string>? baseEnv,
        IDictionary<string, string>? projectEnv,
        IDictionary<string, string>? userEnv)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (baseEnv != null)
        {
            foreach (var kvp in baseEnv)
            {
                if (!string.IsNullOrEmpty(kvp.Key))
                {
                    merged[kvp.Key] = kvp.Value ?? string.Empty;
                }
            }
        }

        if (projectEnv != null)
        {
            foreach (var kvp in projectEnv)
            {
                if (string.IsNullOrEmpty(kvp.Key))
                {
                    continue;
                }

                var val = kvp.Value ?? string.Empty;
                merged[kvp.Key] = ExpandVariables(val, merged);
            }
        }

        if (userEnv != null)
        {
            foreach (var kvp in userEnv)
            {
                if (string.IsNullOrEmpty(kvp.Key))
                {
                    continue;
                }

                var val = kvp.Value ?? string.Empty;
                merged[kvp.Key] = ExpandVariables(val, merged);
            }
        }

        return merged;
    }

    /// <summary>
    /// Captures the current process environment variables as a case-insensitive dictionary.
    /// </summary>
    public static Dictionary<string, string> GetCurrentProcessEnvironment()
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var envVars = Environment.GetEnvironmentVariables();
        foreach (DictionaryEntry entry in envVars)
        {
            if (entry.Key is string key && !string.IsNullOrEmpty(key))
            {
                dict[key] = entry.Value?.ToString() ?? string.Empty;
            }
        }
        return dict;
    }

    /// <summary>
    /// Enhances environment for Qt projects:
    /// 1. Expands or replaces unexpanded '$(QtDllPath)' macros with detected Qt bin path.
    /// 2. If project exhibits Qt markers and PATH is missing Qt bin, attempts to inject QTDIR/bin.
    /// </summary>
    public static void EnhanceQtEnvironment(
        IDictionary<string, string> env,
        string? projectContentOrPath = null,
        Func<string, string?>? getSystemEnv = null)
    {
        getSystemEnv ??= (name => Environment.GetEnvironmentVariable(name));

        bool hasQtMarker = false;
        if (!string.IsNullOrEmpty(projectContentOrPath))
        {
            if (projectContentOrPath.IndexOf("QtSettings", StringComparison.OrdinalIgnoreCase) >= 0 ||
                projectContentOrPath.IndexOf("QtMsBuild", StringComparison.OrdinalIgnoreCase) >= 0 ||
                projectContentOrPath.IndexOf("QtVersion", StringComparison.OrdinalIgnoreCase) >= 0 ||
                projectContentOrPath.IndexOf(".ui", StringComparison.OrdinalIgnoreCase) >= 0 ||
                projectContentOrPath.IndexOf(".qrc", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                hasQtMarker = true;
            }
        }

        // Check if any env value contains '$(QtDllPath)' or references Qt
        bool hasQtMacro = false;
        foreach (var val in env.Values)
        {
            if (val != null && val.IndexOf("$(QtDllPath)", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                hasQtMacro = true;
                hasQtMarker = true;
                break;
            }
        }

        if (!hasQtMarker)
        {
            return;
        }

        // Locate Qt bin directory
        string? qtDir = getSystemEnv("QTDIR");
        if (string.IsNullOrWhiteSpace(qtDir))
        {
            qtDir = getSystemEnv("QT_ROOT") ?? getSystemEnv("QTDIR64");
        }

        string? qtBinDir = null;
        if (!string.IsNullOrWhiteSpace(qtDir))
        {
            var candidateBin = Path.Combine(qtDir!, "bin");
            if (Directory.Exists(candidateBin))
            {
                qtBinDir = candidateBin;
            }
            else if (Directory.Exists(qtDir!))
            {
                qtBinDir = qtDir;
            }
        }

        // 1. Replace $(QtDllPath) literal macro if present
        if (hasQtMacro && !string.IsNullOrEmpty(qtBinDir))
        {
            var keys = env.Keys.ToList();
            foreach (var key in keys)
            {
                var val = env[key];
                if (val != null && val.IndexOf("$(QtDllPath)", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    env[key] = val.Replace("$(QtDllPath)", qtBinDir);
                }
            }
        }

        // 2. Ensure Qt bin path is in PATH
        if (!string.IsNullOrEmpty(qtBinDir))
        {
            if (env.TryGetValue("PATH", out var currentPath))
            {
                if (currentPath.IndexOf(qtBinDir!, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    env["PATH"] = qtBinDir + ";" + currentPath;
                }
            }
            else
            {
                env["PATH"] = qtBinDir!;
            }

            if (!env.ContainsKey("QTDIR") && !string.IsNullOrEmpty(qtDir))
            {
                env["QTDIR"] = qtDir!;
            }
        }
    }

    /// <summary>
    /// Builds a Win32 null-terminated environment block (NAME=VALUE\0...NAME_N=VALUE_N\0\0).
    /// Returns null if the dictionary is empty.
    /// </summary>
    public static string? BuildWin32EnvironmentBlock(IDictionary<string, string>? env)
    {
        if (env == null || env.Count == 0)
        {
            return null;
        }

        // Win32 convention requires sorting environment variables alphabetically
        var sorted = env
            .Where(kvp => !string.IsNullOrEmpty(kvp.Key))
            .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (sorted.Count == 0)
        {
            return null;
        }

        var sb = new StringBuilder();
        foreach (var kvp in sorted)
        {
            sb.Append(kvp.Key).Append('=').Append(kvp.Value ?? string.Empty).Append('\0');
        }
        sb.Append('\0');

        return sb.ToString();
    }
}
