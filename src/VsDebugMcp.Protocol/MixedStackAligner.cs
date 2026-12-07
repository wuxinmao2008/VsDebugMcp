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
        var limit = Math.Min(unwoundFrames.Count, startIndex + 4);
        for (var i = startIndex; i < limit; i++)
        {
            var uf = unwoundFrames[i];
            if (uf.InstructionPointer == 0)
            {
                continue;
            }

            if (string.IsNullOrEmpty(frameModule))
            {
                return i == startIndex ? i : -1;
            }

            var unwoundModule = FindModuleNameForAddress(modules, uf.InstructionPointer);
            if (string.IsNullOrEmpty(unwoundModule))
            {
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
