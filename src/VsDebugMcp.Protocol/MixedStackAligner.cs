using System;
using System.Collections.Generic;
using System.IO;

namespace VsDebugMcp.Protocol;

public static class MixedStackAligner
{
    public static bool IsPseudoOrManagedFrame(StackFrameInfo frame)
    {
        if (frame == null)
        {
            return true;
        }

        var fn = (frame.FunctionName ?? string.Empty).Trim();
        if (fn.StartsWith("[", StringComparison.Ordinal) && fn.Contains("]"))
        {
            return true;
        }

        if (fn.IndexOf("[Inline Frame]", StringComparison.OrdinalIgnoreCase) >= 0 ||
            fn.IndexOf("[内联框架]", StringComparison.OrdinalIgnoreCase) >= 0 ||
            fn.IndexOf("Transition]", StringComparison.OrdinalIgnoreCase) >= 0 ||
            fn.IndexOf("转换]", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        var lang = (frame.Language ?? string.Empty).Trim();
        if (lang.Equals("C#", StringComparison.OrdinalIgnoreCase) ||
            lang.Equals("Basic", StringComparison.OrdinalIgnoreCase) ||
            lang.Equals("VB", StringComparison.OrdinalIgnoreCase) ||
            lang.Equals("F#", StringComparison.OrdinalIgnoreCase) ||
            lang.Equals("Managed", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Managed GAC / .NET assemblies often report localized "未知" / "Unknown" when PDBs are absent
        var mod = frame.Module ?? string.Empty;
        if (mod.IndexOf("\\GAC_MSIL\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            mod.IndexOf("\\GAC_64\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            mod.IndexOf("\\GAC_32\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            mod.IndexOf("\\Microsoft.Net\\assembly\\", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        return false;
    }

    public static int FindMatchingUnwoundIndex(
        StackFrameInfo frame,
        IReadOnlyList<UnwoundFrameInfo> unwoundFrames,
        IReadOnlyList<ModuleRange> modules,
        int startIndex)
    {
        if (unwoundFrames == null || startIndex < 0 || startIndex >= unwoundFrames.Count || IsPseudoOrManagedFrame(frame))
        {
            return -1;
        }

        var frameModule = NormalizeModuleName(frame.Module);
        var hasModuleTable = modules != null && modules.Count > 0;
        var limit = Math.Min(unwoundFrames.Count, startIndex + 4);
        for (var i = startIndex; i < limit; i++)
        {
            var uf = unwoundFrames[i];
            if (uf.InstructionPointer < 0x10000)
            {
                continue;
            }

            if (string.IsNullOrEmpty(frameModule))
            {
                if (hasModuleTable && string.IsNullOrEmpty(FindModuleNameForAddress(modules, uf.InstructionPointer)))
                {
                    continue;
                }
                return i == startIndex ? i : -1;
            }

            var unwoundModule = FindModuleNameForAddress(modules, uf.InstructionPointer);
            if (string.IsNullOrEmpty(unwoundModule))
            {
                // Never assign an unmapped/heap/JIT address (e.g. 0x113 or 0x1F9...) to a named module frame
                if (hasModuleTable)
                {
                    continue;
                }
                return i == startIndex ? i : -1;
            }

            if (string.Equals(frameModule, unwoundModule, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    internal static string NormalizeModuleName(string? moduleName)
    {
        if (string.IsNullOrWhiteSpace(moduleName))
        {
            return string.Empty;
        }

        var trimmed = moduleName!.Trim();
        var fileName = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(fileName) ? trimmed : fileName;
    }

    internal static string FindModuleNameForAddress(IReadOnlyList<ModuleRange>? modules, ulong address)
    {
        if (modules == null || address == 0)
        {
            return string.Empty;
        }

        for (var i = 0; i < modules.Count; i++)
        {
            var mod = modules[i];
            if (address >= mod.BaseAddress && address < mod.EndAddress)
            {
                return NormalizeModuleName(mod.Name);
            }
        }

        return string.Empty;
    }
}
