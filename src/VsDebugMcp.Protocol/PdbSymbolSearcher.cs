using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace VsDebugMcp.Protocol;

public sealed class SymbolSearchMatch
{
    public string Name { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public ulong AddressValue { get; set; }
    public uint Size { get; set; }
    public string Kind { get; set; } = "unknown";
}

public sealed class SymbolSearchResult
{
    public List<SymbolSearchMatch> Matches { get; set; } = new();
    public int ModulesSearched { get; set; }
    public int ModulesWithSymbols { get; set; }
    public bool Truncated { get; set; }
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Searches PDB symbols across loaded modules using dbghelp.dll (SymEnumSymbolsW),
/// supporting WinDbg-style wildcard patterns such as "module!*pattern*" or "*PrinterService*instance*".
/// </summary>
public static class PdbSymbolSearcher
{
    private const uint SYMOPT_CASE_INSENSITIVE = 0x00000001;
    private const uint SYMOPT_UNDNAME = 0x00000002;
    private const uint SYMOPT_DEFERRED_LOADS = 0x00000004;

    private const uint SymTagFunction = 5;
    private const uint SymTagData = 7;
    private const uint SymTagPublicSymbol = 10;

    private const int SymbolInfoStructSize = 88;
    private const int OffsetSize = 28;
    private const int OffsetModBase = 32;
    private const int OffsetAddress = 56;
    private const int OffsetTag = 72;
    private const int OffsetNameLen = 76;
    private const int OffsetName = 84;

    private static readonly object s_dbgHelpLock = new();
    private static readonly IntPtr s_pseudoHandle = new(0x56534D43);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate bool SymEnumSymbolsCallbackW(
        IntPtr pSymInfo,
        uint symbolSize,
        IntPtr userContext);

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern uint SymSetOptions(uint symOptions);

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern uint SymGetOptions();

    [DllImport("dbghelp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SymInitializeW(
        IntPtr hProcess,
        string? userSearchPath,
        bool fInvadeProcess);

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern bool SymCleanup(IntPtr hProcess);

    [DllImport("dbghelp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ulong SymLoadModuleExW(
        IntPtr hProcess,
        IntPtr hFile,
        string imageName,
        string? moduleName,
        ulong baseOfDll,
        uint dllSize,
        IntPtr data,
        uint flags);

    [DllImport("dbghelp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SymEnumSymbolsW(
        IntPtr hProcess,
        ulong baseOfDll,
        string? mask,
        SymEnumSymbolsCallbackW enumSymbolsCallback,
        IntPtr userContext);

    public static (string? ModuleFilter, string SymbolPattern) ParsePattern(string rawPattern, string? explicitModuleFilter)
    {
        var trimmed = (rawPattern ?? string.Empty).Trim();
        string? moduleFilter = string.IsNullOrWhiteSpace(explicitModuleFilter) ? null : explicitModuleFilter!.Trim();

        int bangIdx = trimmed.IndexOf('!');
        if (bangIdx > 0 && bangIdx < trimmed.Length - 1)
        {
            var modPart = trimmed.Substring(0, bangIdx).Trim();
            var symPart = trimmed.Substring(bangIdx + 1).Trim();
            if (string.IsNullOrEmpty(moduleFilter) && !string.IsNullOrEmpty(modPart) && modPart != "*")
            {
                moduleFilter = modPart;
            }
            trimmed = symPart;
        }

        return (moduleFilter, trimmed);
    }

    public static bool MatchesWildcard(string text, string pattern)
    {
        if (string.IsNullOrEmpty(pattern) || pattern == "*")
        {
            return true;
        }

        int t = 0, p = 0, starIdx = -1, matchIdx = 0;
        while (t < text.Length)
        {
            if (p < pattern.Length && (pattern[p] == '?' || char.ToUpperInvariant(pattern[p]) == char.ToUpperInvariant(text[t])))
            {
                t++;
                p++;
            }
            else if (p < pattern.Length && pattern[p] == '*')
            {
                starIdx = p;
                matchIdx = t;
                p++;
            }
            else if (starIdx != -1)
            {
                p = starIdx + 1;
                matchIdx++;
                t = matchIdx;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
        {
            p++;
        }

        return p == pattern.Length;
    }

    public static SymbolSearchResult Search(
        string pattern,
        string? moduleFilter,
        string symbolKind,
        int maxResults,
        IReadOnlyList<ModuleRange> modules,
        IEnumerable<string>? symbolPaths)
    {
        var result = new SymbolSearchResult();
        if (modules == null || modules.Count == 0)
        {
            result.Warnings.Add("No loaded modules available to search.");
            return result;
        }

        var (effectiveModuleFilter, effectivePattern) = ParsePattern(pattern, moduleFilter);
        if (string.IsNullOrWhiteSpace(effectivePattern))
        {
            result.Warnings.Add("Symbol search pattern is empty.");
            return result;
        }

        // Normalize bare substring patterns (without * or ?) to *pattern* for ergonomic searching.
        if (effectivePattern.IndexOf('*') < 0 && effectivePattern.IndexOf('?') < 0)
        {
            effectivePattern = "*" + effectivePattern + "*";
        }

        var kindFilter = (symbolKind ?? "all").Trim().ToLowerInvariant();
        var targetModules = FilterModules(modules, effectiveModuleFilter);
        if (targetModules.Count == 0)
        {
            result.Warnings.Add($"No loaded modules matched filter '{effectiveModuleFilter}'.");
            return result;
        }

        var searchPath = BuildSearchPath(targetModules, symbolPaths);

        lock (s_dbgHelpLock)
        {
            uint prevOptions = 0;
            bool initialized = false;
            try
            {
                prevOptions = SymGetOptions();
                SymSetOptions((prevOptions | SYMOPT_CASE_INSENSITIVE | SYMOPT_UNDNAME) & ~SYMOPT_DEFERRED_LOADS);

                initialized = SymInitializeW(s_pseudoHandle, searchPath, fInvadeProcess: false);
                if (!initialized)
                {
                    int err = Marshal.GetLastWin32Error();
                    result.Warnings.Add($"SymInitializeW failed with Win32 error {err}.");
                    return result;
                }

                var loadedModules = new Dictionary<ulong, string>();
                foreach (var mod in targetModules)
                {
                    result.ModulesSearched++;
                    string modShortName = string.IsNullOrEmpty(mod.Name)
                        ? (string.IsNullOrEmpty(mod.Path) ? "unknown" : Path.GetFileName(mod.Path))
                        : Path.GetFileName(mod.Name);
                    string imagePath = !string.IsNullOrEmpty(mod.Path) ? mod.Path! : modShortName;
                    uint size = mod.EndAddress > mod.BaseAddress
                        ? (uint)Math.Min(uint.MaxValue, mod.EndAddress - mod.BaseAddress)
                        : 0u;

                    ulong loadedBase = SymLoadModuleExW(
                        s_pseudoHandle,
                        IntPtr.Zero,
                        imagePath,
                        modShortName,
                        mod.BaseAddress,
                        size,
                        IntPtr.Zero,
                        0);

                    if (loadedBase != 0)
                    {
                        loadedModules[loadedBase] = modShortName;
                    }
                }

                if (loadedModules.Count == 0)
                {
                    result.Warnings.Add("No modules could be loaded for PDB symbol enumeration.");
                    return result;
                }

                var seen = new HashSet<(ulong Address, string Name)>();
                var modsWithHits = new HashSet<ulong>();

                foreach (var kvp in loadedModules)
                {
                    if (result.Matches.Count >= maxResults)
                    {
                        result.Truncated = true;
                        break;
                    }

                    ulong modBase = kvp.Key;
                    string modName = kvp.Value;

                    SymEnumSymbolsCallbackW callback = (pSymInfo, symSize, _) =>
                    {
                        if (result.Matches.Count >= maxResults)
                        {
                            result.Truncated = true;
                            return false;
                        }

                        uint tag = (uint)Marshal.ReadInt32(pSymInfo, OffsetTag);
                        string kind = MapTagToKind(tag);
                        if (!MatchesKindFilter(kindFilter, kind))
                        {
                            return true;
                        }

                        int nameLen = Marshal.ReadInt32(pSymInfo, OffsetNameLen);
                        if (nameLen <= 0 || nameLen > 4096)
                        {
                            return true;
                        }

                        string name = Marshal.PtrToStringUni(IntPtr.Add(pSymInfo, OffsetName), nameLen) ?? string.Empty;
                        name = name.TrimEnd('\0');
                        if (string.IsNullOrEmpty(name))
                        {
                            return true;
                        }

                        ulong addr = unchecked((ulong)Marshal.ReadInt64(pSymInfo, OffsetAddress));
                        if (addr == 0)
                        {
                            return true;
                        }

                        uint size = (uint)Marshal.ReadInt32(pSymInfo, OffsetSize);
                        if (size == 0)
                        {
                            size = symSize;
                        }

                        if (!seen.Add((addr, name)))
                        {
                            return true;
                        }

                        modsWithHits.Add(modBase);
                        result.Matches.Add(new SymbolSearchMatch
                        {
                            Name = name,
                            Module = modName,
                            Address = $"0x{addr:X16}",
                            AddressValue = addr,
                            Size = size,
                            Kind = kind
                        });

                        return result.Matches.Count < maxResults;
                    };

                    SymEnumSymbolsW(s_pseudoHandle, modBase, effectivePattern, callback, IntPtr.Zero);
                    GC.KeepAlive(callback);
                }

                result.ModulesWithSymbols = loadedModules.Count;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                result.Warnings.Add($"dbghelp.dll is unavailable: {ex.Message}");
            }
            finally
            {
                if (initialized)
                {
                    SymCleanup(s_pseudoHandle);
                }
                if (prevOptions != 0)
                {
                    try { SymSetOptions(prevOptions); } catch { }
                }
            }
        }

        return result;
    }

    private static List<ModuleRange> FilterModules(IReadOnlyList<ModuleRange> modules, string? moduleFilter)
    {
        var list = new List<ModuleRange>();
        for (int i = 0; i < modules.Count; i++)
        {
            var mod = modules[i];
            if (string.IsNullOrWhiteSpace(moduleFilter))
            {
                list.Add(mod);
                continue;
            }

            var shortName = Path.GetFileName(mod.Name);
            var shortNoExt = Path.GetFileNameWithoutExtension(shortName);
            if (shortName.IndexOf(moduleFilter!, StringComparison.OrdinalIgnoreCase) >= 0 ||
                shortNoExt.IndexOf(moduleFilter!, StringComparison.OrdinalIgnoreCase) >= 0 ||
                MatchesWildcard(shortName, moduleFilter!) ||
                MatchesWildcard(shortNoExt, moduleFilter!))
            {
                list.Add(mod);
            }
        }
        return list;
    }

    private static string? BuildSearchPath(IReadOnlyList<ModuleRange> modules, IEnumerable<string>? symbolPaths)
    {
        var dirs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddDir(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            var trimmed = dir!.Trim();
            if (seen.Add(trimmed))
            {
                dirs.Add(trimmed);
            }
        }

        if (symbolPaths != null)
        {
            foreach (var p in symbolPaths)
            {
                AddDir(p);
            }
        }

        foreach (var mod in modules)
        {
            if (!string.IsNullOrWhiteSpace(mod.Path))
            {
                try { AddDir(Path.GetDirectoryName(mod.Path)); } catch { }
            }
        }

        var envSymPath = Environment.GetEnvironmentVariable("_NT_SYMBOL_PATH");
        if (!string.IsNullOrWhiteSpace(envSymPath))
        {
            AddDir(envSymPath);
        }

        return dirs.Count > 0 ? string.Join(";", dirs) : null;
    }

    private static string MapTagToKind(uint tag) => tag switch
    {
        SymTagData => "data",
        SymTagFunction => "function",
        SymTagPublicSymbol => "public",
        _ => "symbol"
    };

    private static bool MatchesKindFilter(string kindFilter, string kind) => kindFilter switch
    {
        "data" or "var" or "variable" => kind == "data" || kind == "public",
        "function" or "func" => kind == "function" || kind == "public",
        _ => true
    };
}
