using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace VsDebugMcp.Protocol;

public sealed class ModuleRange
{
    public string Name { get; set; } = string.Empty;
    public string? Path { get; set; }
    public ulong BaseAddress { get; set; }
    public ulong EndAddress { get; set; }
}

public sealed class ResolvedAddressInfo
{
    public string? ModuleName { get; set; }
    public string? ModulePath { get; set; }
    public ulong ModuleBase { get; set; }
    public ulong ModuleOffset { get; set; }
    public string? NearestExportSymbol { get; set; }
    public string? MangledExportSymbol { get; set; }
    public ulong? SymbolOffset { get; set; }
    public string Source { get; set; } = "unmapped";
    public string? FormattedSymbol { get; set; }
}

public static class PeExportResolver
{
    private const uint UNDNAME_NAME_ONLY = 0x1000;
    private const int MaxExportCount = 100_000;
    private const int MaxPdataEntries = 200_000;

    [DllImport("dbghelp.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern uint UnDecorateSymbolName(
        string name,
        StringBuilder outputString,
        int maxStringLength,
        uint flags);

    private readonly struct ExportEntry
    {
        public ExportEntry(uint rva, string name, string? demangledName)
        {
            Rva = rva;
            Name = name;
            DemangledName = demangledName;
        }

        public uint Rva { get; }
        public string Name { get; }
        public string? DemangledName { get; }
    }

    private readonly struct RuntimeFunctionEntry
    {
        public RuntimeFunctionEntry(uint beginRva, uint endRva, uint unwindRva)
        {
            BeginRva = beginRva;
            EndRva = endRva;
            UnwindRva = unwindRva;
        }

        public uint BeginRva { get; }
        public uint EndRva { get; }
        public uint UnwindRva { get; }
    }

    private sealed class ModulePeMetadata
    {
        public bool ExportsLoaded;
        public List<ExportEntry> Exports = new();
        public bool PdataLoaded;
        public List<RuntimeFunctionEntry> Pdata = new();
    }

    private static readonly ConcurrentDictionary<(ulong Base, ulong End, string Name), ModulePeMetadata> s_cache = new();

    public static void ClearCache() => s_cache.Clear();

    public static string? DemangleName(string? mangled)
    {
        if (string.IsNullOrWhiteSpace(mangled) || !mangled!.StartsWith("?", StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var sb = new StringBuilder(512);
            var len = UnDecorateSymbolName(mangled, sb, sb.Capacity, UNDNAME_NAME_ONLY);
            if (len > 0)
            {
                var result = sb.ToString();
                if (!string.IsNullOrWhiteSpace(result) && !string.Equals(result, mangled, StringComparison.Ordinal))
                {
                    return result;
                }
            }
        }
        catch
        {
            // Ignore on platforms or environments where dbghelp is unavailable
        }

        return null;
    }

    public static ModuleRange? FindContainingModule(ulong address, IReadOnlyList<ModuleRange>? modules)
    {
        if (address == 0 || modules == null)
        {
            return null;
        }

        for (int i = 0; i < modules.Count; i++)
        {
            var mod = modules[i];
            if (mod.BaseAddress > 0 && mod.EndAddress > mod.BaseAddress &&
                address >= mod.BaseAddress && address < mod.EndAddress)
            {
                return mod;
            }
        }

        return null;
    }

    public static ResolvedAddressInfo ResolveAddress(
        ulong address,
        IReadOnlyList<ModuleRange>? modules,
        Func<ulong, int, byte[]?>? readMemory)
    {
        var mod = FindContainingModule(address, modules);
        if (mod == null)
        {
            return new ResolvedAddressInfo
            {
                Source = "unmapped"
            };
        }

        var shortName = string.IsNullOrWhiteSpace(mod.Name)
            ? (string.IsNullOrWhiteSpace(mod.Path) ? "unknown" : Path.GetFileName(mod.Path))
            : Path.GetFileName(mod.Name);

        var modOffset = address - mod.BaseAddress;
        var result = new ResolvedAddressInfo
        {
            ModuleName = shortName,
            ModulePath = mod.Path,
            ModuleBase = mod.BaseAddress,
            ModuleOffset = modOffset,
            Source = "module_range_only",
            FormattedSymbol = $"{shortName}+0x{modOffset:X}"
        };

        var meta = GetOrLoadMetadata(mod, readMemory);
        if (meta.Exports.Count > 0 && modOffset <= uint.MaxValue)
        {
            var targetRva = (uint)modOffset;
            var idx = BinarySearchNearestExport(meta.Exports, targetRva);
            if (idx >= 0)
            {
                var exp = meta.Exports[idx];
                var symOffset = (ulong)(targetRva - exp.Rva);
                var displaySym = !string.IsNullOrWhiteSpace(exp.DemangledName) ? exp.DemangledName! : exp.Name;

                result.NearestExportSymbol = displaySym;
                result.MangledExportSymbol = !string.Equals(displaySym, exp.Name, StringComparison.Ordinal) ? exp.Name : null;
                result.SymbolOffset = symOffset;
                result.Source = "pe_export_table";
                result.FormattedSymbol = symOffset == 0
                    ? $"{shortName}!{displaySym}"
                    : $"{shortName}!{displaySym}+0x{symOffset:X}";
            }
        }

        return result;
    }

    public static bool TryFindRuntimeFunction(
        ulong moduleBase,
        uint rva,
        IReadOnlyList<ModuleRange>? modules,
        Func<ulong, int, byte[]?>? readMemory,
        out uint beginRva,
        out uint endRva,
        out uint unwindRva)
    {
        beginRva = 0;
        endRva = 0;
        unwindRva = 0;

        ModuleRange? mod = null;
        if (modules != null)
        {
            for (int i = 0; i < modules.Count; i++)
            {
                if (modules[i].BaseAddress == moduleBase)
                {
                    mod = modules[i];
                    break;
                }
            }
        }

        mod ??= new ModuleRange { BaseAddress = moduleBase, EndAddress = moduleBase + 0x1000, Name = $"mod_{moduleBase:X}" };
        var meta = GetOrLoadPdata(mod, readMemory);
        if (meta.Pdata.Count == 0)
        {
            return false;
        }

        int lo = 0;
        int hi = meta.Pdata.Count - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) / 2);
            var entry = meta.Pdata[mid];
            if (rva < entry.BeginRva)
            {
                hi = mid - 1;
            }
            else if (rva >= entry.EndRva)
            {
                lo = mid + 1;
            }
            else
            {
                beginRva = entry.BeginRva;
                endRva = entry.EndRva;
                unwindRva = entry.UnwindRva;
                return true;
            }
        }

        return false;
    }

    private static ModulePeMetadata GetOrLoadMetadata(ModuleRange mod, Func<ulong, int, byte[]?>? readMemory)
    {
        var key = (mod.BaseAddress, mod.EndAddress, mod.Name ?? string.Empty);
        var meta = s_cache.GetOrAdd(key, _ => new ModulePeMetadata());
        if (!meta.ExportsLoaded)
        {
            lock (meta)
            {
                if (!meta.ExportsLoaded)
                {
                    meta.Exports = LoadExports(mod, readMemory);
                    meta.ExportsLoaded = true;
                }
            }
        }
        return meta;
    }

    private static ModulePeMetadata GetOrLoadPdata(ModuleRange mod, Func<ulong, int, byte[]?>? readMemory)
    {
        var key = (mod.BaseAddress, mod.EndAddress, mod.Name ?? string.Empty);
        var meta = s_cache.GetOrAdd(key, _ => new ModulePeMetadata());
        if (!meta.PdataLoaded)
        {
            lock (meta)
            {
                if (!meta.PdataLoaded)
                {
                    meta.Pdata = LoadPdata(mod, readMemory);
                    meta.PdataLoaded = true;
                }
            }
        }
        return meta;
    }

    private static int BinarySearchNearestExport(List<ExportEntry> exports, uint targetRva)
    {
        int lo = 0;
        int hi = exports.Count - 1;
        int best = -1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) / 2);
            if (exports[mid].Rva <= targetRva)
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
        return best;
    }

    private static List<ExportEntry> LoadExports(ModuleRange mod, Func<ulong, int, byte[]?>? readMemory)
    {
        var result = new List<ExportEntry>();
        if (readMemory == null || mod.BaseAddress == 0)
        {
            return result;
        }

        try
        {
            if (!TryReadPeDataDirectory(mod.BaseAddress, readMemory, 0, out var exportRva, out var exportSize) ||
                exportRva == 0 || exportSize < 40)
            {
                return result;
            }

            var dirBytes = readMemory(mod.BaseAddress + exportRva, 40);
            if (dirBytes == null || dirBytes.Length < 40)
            {
                return result;
            }

            uint numberOfFunctions = BitConverter.ToUInt32(dirBytes, 20);
            uint numberOfNames = BitConverter.ToUInt32(dirBytes, 24);
            uint addressOfFunctionsRva = BitConverter.ToUInt32(dirBytes, 28);
            uint addressOfNamesRva = BitConverter.ToUInt32(dirBytes, 32);
            uint addressOfOrdinalsRva = BitConverter.ToUInt32(dirBytes, 36);

            if (numberOfFunctions == 0 || numberOfFunctions > MaxExportCount ||
                numberOfNames == 0 || numberOfNames > MaxExportCount ||
                addressOfFunctionsRva == 0 || addressOfNamesRva == 0 || addressOfOrdinalsRva == 0)
            {
                return result;
            }

            var funcTableBytes = readMemory(mod.BaseAddress + addressOfFunctionsRva, (int)(numberOfFunctions * 4));
            var nameTableBytes = readMemory(mod.BaseAddress + addressOfNamesRva, (int)(numberOfNames * 4));
            var ordTableBytes = readMemory(mod.BaseAddress + addressOfOrdinalsRva, (int)(numberOfNames * 2));

            if (funcTableBytes == null || nameTableBytes == null || ordTableBytes == null)
            {
                return result;
            }

            int count = Math.Min((int)numberOfNames, Math.Min(nameTableBytes.Length / 4, ordTableBytes.Length / 2));
            for (int i = 0; i < count; i++)
            {
                ushort ordinal = BitConverter.ToUInt16(ordTableBytes, i * 2);
                if (ordinal >= numberOfFunctions || (ordinal * 4) + 4 > funcTableBytes.Length)
                {
                    continue;
                }

                uint funcRva = BitConverter.ToUInt32(funcTableBytes, ordinal * 4);
                if (funcRva == 0)
                {
                    continue;
                }

                // Skip export forwarders pointing inside the export directory
                if (funcRva >= exportRva && funcRva < exportRva + exportSize)
                {
                    continue;
                }

                uint nameRva = BitConverter.ToUInt32(nameTableBytes, i * 4);
                if (nameRva == 0)
                {
                    continue;
                }

                var nameBytes = readMemory(mod.BaseAddress + nameRva, 256);
                if (nameBytes == null || nameBytes.Length == 0)
                {
                    continue;
                }

                int nul = Array.IndexOf(nameBytes, (byte)0);
                int nameLen = nul >= 0 ? nul : nameBytes.Length;
                if (nameLen == 0)
                {
                    continue;
                }

                var name = Encoding.ASCII.GetString(nameBytes, 0, nameLen);
                var demangled = DemangleName(name);
                result.Add(new ExportEntry(funcRva, name, demangled));
            }

            result.Sort((a, b) => a.Rva.CompareTo(b.Rva));
        }
        catch
        {
            // Ignore malformed PE export tables gracefully
        }

        return result;
    }

    private static List<RuntimeFunctionEntry> LoadPdata(ModuleRange mod, Func<ulong, int, byte[]?>? readMemory)
    {
        var result = new List<RuntimeFunctionEntry>();
        if (readMemory == null || mod.BaseAddress == 0)
        {
            return result;
        }

        try
        {
            // DataDirectory[3] = IMAGE_DIRECTORY_ENTRY_EXCEPTION (.pdata)
            if (!TryReadPeDataDirectory(mod.BaseAddress, readMemory, 3, out var pdataRva, out var pdataSize) ||
                pdataRva == 0 || pdataSize < 12)
            {
                return result;
            }

            int entryCount = (int)Math.Min(pdataSize / 12, MaxPdataEntries);
            int totalBytes = entryCount * 12;
            var pdataBytes = readMemory(mod.BaseAddress + pdataRva, totalBytes);
            if (pdataBytes == null || pdataBytes.Length < 12)
            {
                return result;
            }

            int actualCount = pdataBytes.Length / 12;
            result.Capacity = actualCount;
            for (int i = 0; i < actualCount; i++)
            {
                int off = i * 12;
                uint begin = BitConverter.ToUInt32(pdataBytes, off);
                uint end = BitConverter.ToUInt32(pdataBytes, off + 4);
                uint unwind = BitConverter.ToUInt32(pdataBytes, off + 8);
                if (begin == 0 && end == 0)
                {
                    continue;
                }
                if (end > begin)
                {
                    result.Add(new RuntimeFunctionEntry(begin, end, unwind));
                }
            }

            result.Sort((a, b) => a.BeginRva.CompareTo(b.BeginRva));
        }
        catch
        {
            // Ignore malformed .pdata gracefully
        }

        return result;
    }

    private static bool TryReadPeDataDirectory(
        ulong moduleBase,
        Func<ulong, int, byte[]?> readMemory,
        int directoryIndex,
        out uint rva,
        out uint size)
    {
        rva = 0;
        size = 0;

        var dosBytes = readMemory(moduleBase, 0x40);
        if (dosBytes == null || dosBytes.Length < 0x40 || BitConverter.ToUInt16(dosBytes, 0) != 0x5A4D)
        {
            return false;
        }

        int peOffset = BitConverter.ToInt32(dosBytes, 0x3C);
        if (peOffset <= 0 || peOffset > 0x10000)
        {
            return false;
        }

        var peHeader = readMemory(moduleBase + (ulong)peOffset, 0x118);
        if (peHeader == null || peHeader.Length < 0x90 || BitConverter.ToUInt32(peHeader, 0) != 0x00004550)
        {
            return false;
        }

        ushort magic = BitConverter.ToUInt16(peHeader, 24);
        int dataDirOffset;
        int numRvaOffset;
        if (magic == 0x20B) // PE32+
        {
            numRvaOffset = 24 + 108;
            dataDirOffset = 24 + 112;
        }
        else if (magic == 0x10B) // PE32
        {
            numRvaOffset = 24 + 92;
            dataDirOffset = 24 + 96;
        }
        else
        {
            return false;
        }

        if (peHeader.Length < dataDirOffset + ((directoryIndex + 1) * 8))
        {
            return false;
        }

        uint numDirs = BitConverter.ToUInt32(peHeader, numRvaOffset);
        if ((uint)directoryIndex >= numDirs)
        {
            return false;
        }

        int entryOffset = dataDirOffset + (directoryIndex * 8);
        rva = BitConverter.ToUInt32(peHeader, entryOffset);
        size = BitConverter.ToUInt32(peHeader, entryOffset + 4);
        return true;
    }

    public sealed class PeDebugInfo
    {
        public uint TimeDateStamp { get; set; }
        public string TimestampUtc { get; set; } = string.Empty;
        public string? PdbGuid { get; set; }
        public int? PdbAge { get; set; }
        public string? PdbName { get; set; }
    }

    public static bool TryReadPeDebugInfo(
        ulong moduleBase,
        Func<ulong, int, byte[]?> readMemory,
        out PeDebugInfo? info)
    {
        info = null;
        if (moduleBase == 0 || readMemory == null)
        {
            return false;
        }

        try
        {
            var dosBytes = readMemory(moduleBase, 0x40);
            if (dosBytes == null || dosBytes.Length < 0x40 || BitConverter.ToUInt16(dosBytes, 0) != 0x5A4D)
            {
                return false;
            }

            int peOffset = BitConverter.ToInt32(dosBytes, 0x3C);
            if (peOffset <= 0 || peOffset > 0x10000)
            {
                return false;
            }

            var peHeader = readMemory(moduleBase + (ulong)peOffset, 0x118);
            if (peHeader == null || peHeader.Length < 0x90 || BitConverter.ToUInt32(peHeader, 0) != 0x00004550)
            {
                return false;
            }

            uint timeDateStamp = BitConverter.ToUInt32(peHeader, 8);
            var tsUtc = DateTimeOffset.FromUnixTimeSeconds(timeDateStamp).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
            info = new PeDebugInfo
            {
                TimeDateStamp = timeDateStamp,
                TimestampUtc = tsUtc
            };

            if (TryReadPeDataDirectory(moduleBase, readMemory, 6, out var dbgRva, out var dbgSize) &&
                dbgRva != 0 &&
                dbgSize >= 28 &&
                dbgSize <= 4096)
            {
                var dbgBytes = readMemory(moduleBase + dbgRva, (int)dbgSize);
                if (dbgBytes != null)
                {
                    var count = dbgBytes.Length / 28;
                    for (var i = 0; i < count; i++)
                    {
                        var off = i * 28;
                        uint dbgType = BitConverter.ToUInt32(dbgBytes, off + 12);
                        uint dataSize = BitConverter.ToUInt32(dbgBytes, off + 16);
                        uint dataRva = BitConverter.ToUInt32(dbgBytes, off + 20);
                        if (dbgType == 2 && dataRva != 0 && dataSize >= 24 && dataSize <= 1024)
                        {
                            var cv = readMemory(moduleBase + dataRva, (int)dataSize);
                            if (cv != null && cv.Length >= 24 && BitConverter.ToUInt32(cv, 0) == 0x53445352) // 'RSDS'
                            {
                                var guidBytes = new byte[16];
                                Buffer.BlockCopy(cv, 4, guidBytes, 0, 16);
                                info.PdbGuid = new Guid(guidBytes).ToString("D").ToUpperInvariant();
                                info.PdbAge = BitConverter.ToInt32(cv, 20);
                                var nameLen = 0;
                                while (24 + nameLen < cv.Length && cv[24 + nameLen] != 0)
                                {
                                    nameLen++;
                                }
                                if (nameLen > 0)
                                {
                                    info.PdbName = Encoding.UTF8.GetString(cv, 24, nameLen);
                                }
                                break;
                            }
                        }
                    }
                }
            }

            return true;
        }
        catch
        {
            return info != null;
        }
    }

    public static bool TryResolveExportAddress(
        string expression,
        IReadOnlyList<ModuleRange> modules,
        Func<ulong, int, byte[]?> readMemory,
        out ulong address,
        out ResolvedAddressInfo? resolvedInfo)
    {
        address = 0;
        resolvedInfo = null;
        if (string.IsNullOrWhiteSpace(expression) || modules == null || modules.Count == 0 || readMemory == null)
        {
            return false;
        }

        var trimmed = expression.Trim();
        var bangIdx = trimmed.IndexOf('!');
        if (bangIdx <= 0 || bangIdx >= trimmed.Length - 1)
        {
            return false;
        }

        var modPart = trimmed.Substring(0, bangIdx).Trim();
        var symPart = trimmed.Substring(bangIdx + 1).Trim();
        if (string.IsNullOrEmpty(modPart) || string.IsNullOrEmpty(symPart))
        {
            return false;
        }

        ModuleRange? targetMod = null;
        for (var i = 0; i < modules.Count; i++)
        {
            var m = modules[i];
            var baseName = Path.GetFileName(m.Name);
            var noExt = Path.GetFileNameWithoutExtension(baseName);
            if (string.Equals(baseName, modPart, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(noExt, modPart, StringComparison.OrdinalIgnoreCase))
            {
                targetMod = m;
                break;
            }
        }

        if (targetMod == null || targetMod.BaseAddress == 0)
        {
            return false;
        }

        var meta = GetOrLoadMetadata(targetMod, readMemory);
        if (meta.Exports.Count == 0)
        {
            return false;
        }

        ExportEntry? bestMatch = null;
        // Pass 1: exact match on Name or DemangledName
        for (var i = 0; i < meta.Exports.Count; i++)
        {
            var e = meta.Exports[i];
            if (string.Equals(e.Name, symPart, StringComparison.Ordinal) ||
                (!string.IsNullOrEmpty(e.DemangledName) && string.Equals(e.DemangledName, symPart, StringComparison.Ordinal)))
            {
                bestMatch = e;
                break;
            }
        }

        // Pass 2: case-insensitive match
        if (!bestMatch.HasValue)
        {
            for (var i = 0; i < meta.Exports.Count; i++)
            {
                var e = meta.Exports[i];
                if (string.Equals(e.Name, symPart, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(e.DemangledName) && string.Equals(e.DemangledName, symPart, StringComparison.OrdinalIgnoreCase)))
                {
                    bestMatch = e;
                    break;
                }
            }
        }

        // Pass 3: suffix match (e.g. 'SetCallback' matching 'CClass::SetCallback')
        if (!bestMatch.HasValue)
        {
            var suffix = "::" + symPart;
            for (var i = 0; i < meta.Exports.Count; i++)
            {
                var e = meta.Exports[i];
                if ((!string.IsNullOrEmpty(e.DemangledName) && e.DemangledName!.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) ||
                    e.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    bestMatch = e;
                    break;
                }
            }
        }

        if (!bestMatch.HasValue)
        {
            return false;
        }

        var match = bestMatch.Value;
        address = targetMod.BaseAddress + match.Rva;
        var modShort = Path.GetFileName(targetMod.Name);
        var displayName = !string.IsNullOrEmpty(match.DemangledName) ? match.DemangledName! : match.Name;
        resolvedInfo = new ResolvedAddressInfo
        {
            ModuleName = modShort,
            ModulePath = targetMod.Path,
            ModuleBase = targetMod.BaseAddress,
            ModuleOffset = match.Rva,
            NearestExportSymbol = displayName,
            MangledExportSymbol = !string.Equals(displayName, match.Name, StringComparison.Ordinal) ? match.Name : null,
            SymbolOffset = 0,
            Source = "pe_export_table",
            FormattedSymbol = $"{modShort}!{displayName}"
        };
        return true;
    }
}
