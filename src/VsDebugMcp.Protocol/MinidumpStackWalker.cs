using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VsDebugMcp.Protocol;

public sealed class UnwoundFrameInfo
{
    public int FrameIndex { get; set; }
    public ulong InstructionPointer { get; set; }
    public ulong StackPointer { get; set; }
    public ulong ReturnAddress { get; set; }
    public ulong FramePointer { get; set; }
    public CpuContextInfo? Context { get; set; }
}

public static class MinidumpStackWalker
{
    private const ushort ImageFileMachineAmd64 = 0x8664;
    private const int Amd64ContextSize = 1232;
    private const uint AddrModeFlat = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct ADDRESS64
    {
        public ulong Offset;
        public ushort Segment;
        public uint Mode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KDHELP64
    {
        public ulong Thread;
        public uint ThCallbackStack;
        public uint ThCallbackBStore;
        public uint NextCallback;
        public uint FramePointer;
        public ulong KiCallUserMode;
        public ulong KeUserCallbackDispatcher;
        public ulong SystemRangeStart;
        public ulong KiUserExceptionDispatcher;
        public ulong StackBase;
        public ulong StackLimit;
        public uint BuildVersion;
        public uint RetpolineStubFunctionTableSize;
        public ulong RetpolineStubFunctionTable;
        public uint RetpolineStubOffset;
        public uint RetpolineStubSize;
        public ulong Reserved0_0;
        public ulong Reserved0_1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STACKFRAME64
    {
        public ADDRESS64 AddrPC;
        public ADDRESS64 AddrReturn;
        public ADDRESS64 AddrFrame;
        public ADDRESS64 AddrStack;
        public ADDRESS64 AddrBStore;
        public IntPtr FuncTableEntry;
        public ulong Params0;
        public ulong Params1;
        public ulong Params2;
        public ulong Params3;
        public int Far;
        public int Virtual;
        public ulong Reserved0;
        public ulong Reserved1;
        public ulong Reserved2;
        public KDHELP64 KdHelp;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate bool ReadProcessMemoryProc64(
        IntPtr hProcess,
        ulong lpBaseAddress,
        IntPtr lpBuffer,
        uint nSize,
        out uint lpNumberOfBytesRead);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr FunctionTableAccessProc64(
        IntPtr hProcess,
        ulong addrBase);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate ulong GetModuleBaseProc64(
        IntPtr hProcess,
        ulong address);

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern bool StackWalk64(
        ushort machineType,
        IntPtr hProcess,
        IntPtr hThread,
        ref STACKFRAME64 stackFrame,
        IntPtr contextRecord,
        ReadProcessMemoryProc64 readMemoryRoutine,
        FunctionTableAccessProc64 functionTableAccessRoutine,
        GetModuleBaseProc64 getModuleBaseRoutine,
        IntPtr translateAddress);

    public static List<UnwoundFrameInfo> UnwindX64(
        byte[] initialContextBytes,
        int threadId,
        IReadOnlyList<ModuleRange> modules,
        Func<ulong, int, byte[]?> readMemory,
        int maxFrames = 100)
    {
        var frames = new List<UnwoundFrameInfo>();
        if (initialContextBytes == null || initialContextBytes.Length < Amd64ContextSize || maxFrames <= 0)
        {
            return frames;
        }

        IntPtr rawAlloc = IntPtr.Zero;
        IntPtr runtimeFuncPtr = IntPtr.Zero;

        try
        {
            // Allocate 16-byte aligned AMD64 CONTEXT buffer
            rawAlloc = Marshal.AllocHGlobal(Amd64ContextSize + 16);
            long alignedAddr = (rawAlloc.ToInt64() + 15) & ~15L;
            IntPtr ctxPtr = new IntPtr(alignedAddr);
            Marshal.Copy(initialContextBytes, 0, ctxPtr, Amd64ContextSize);

            // Reusable 12-byte buffer for IMAGE_RUNTIME_FUNCTION_ENTRY
            runtimeFuncPtr = Marshal.AllocHGlobal(12);

            ulong initialRip = (ulong)Marshal.ReadInt64(ctxPtr, 0xF8);
            ulong initialRsp = (ulong)Marshal.ReadInt64(ctxPtr, 0x98);
            ulong initialRbp = (ulong)Marshal.ReadInt64(ctxPtr, 0xA0);

            var stackFrame = new STACKFRAME64
            {
                AddrPC = new ADDRESS64 { Offset = initialRip, Mode = AddrModeFlat },
                AddrStack = new ADDRESS64 { Offset = initialRsp, Mode = AddrModeFlat },
                AddrFrame = new ADDRESS64 { Offset = initialRbp, Mode = AddrModeFlat }
            };

            ReadProcessMemoryProc64 readMemCb = (IntPtr _, ulong baseAddr, IntPtr buf, uint size, out uint bytesRead) =>
            {
                bytesRead = 0;
                if (size == 0 || size > 1024 * 1024)
                {
                    return false;
                }

                var data = readMemory(baseAddr, (int)size);
                if (data == null || data.Length == 0)
                {
                    return false;
                }

                int copyLen = Math.Min((int)size, data.Length);
                Marshal.Copy(data, 0, buf, copyLen);
                bytesRead = (uint)copyLen;
                return copyLen > 0;
            };

            GetModuleBaseProc64 getModBaseCb = (IntPtr _, ulong addr) =>
            {
                var mod = PeExportResolver.FindContainingModule(addr, modules);
                return mod?.BaseAddress ?? 0;
            };

            FunctionTableAccessProc64 funcTableCb = (IntPtr _, ulong addr) =>
            {
                var mod = PeExportResolver.FindContainingModule(addr, modules);
                if (mod == null || addr < mod.BaseAddress)
                {
                    return IntPtr.Zero;
                }

                ulong offset = addr - mod.BaseAddress;
                if (offset > uint.MaxValue)
                {
                    return IntPtr.Zero;
                }

                if (!PeExportResolver.TryFindRuntimeFunction(
                    mod.BaseAddress,
                    (uint)offset,
                    modules,
                    readMemory,
                    out uint beginRva,
                    out uint endRva,
                    out uint unwindRva))
                {
                    return IntPtr.Zero;
                }

                Marshal.WriteInt32(runtimeFuncPtr, 0, (int)beginRva);
                Marshal.WriteInt32(runtimeFuncPtr, 4, (int)endRva);
                Marshal.WriteInt32(runtimeFuncPtr, 8, (int)unwindRva);
                return runtimeFuncPtr;
            };

            var dummyProc = new IntPtr(1);
            var dummyThread = new IntPtr(threadId == 0 ? 1 : threadId);

            for (int i = 0; i < maxFrames; i++)
            {
                bool ok = StackWalk64(
                    ImageFileMachineAmd64,
                    dummyProc,
                    dummyThread,
                    ref stackFrame,
                    ctxPtr,
                    readMemCb,
                    funcTableCb,
                    getModBaseCb,
                    IntPtr.Zero);

                if (!ok || stackFrame.AddrPC.Offset == 0)
                {
                    break;
                }

                // Prevent infinite loop if SP/PC don't advance
                if (frames.Count > 0)
                {
                    var prev = frames[frames.Count - 1];
                    if (prev.InstructionPointer == stackFrame.AddrPC.Offset &&
                        prev.StackPointer == stackFrame.AddrStack.Offset)
                    {
                        break;
                    }
                }

                // Snapshot context AFTER StackWalk64 has unwound ctxPtr to this frame
                var frameCtxBytes = new byte[Amd64ContextSize];
                Marshal.Copy(ctxPtr, frameCtxBytes, 0, Amd64ContextSize);
                var parsedCtx = MinidumpParser.ParseX64ContextBytes(frameCtxBytes, threadId);
                if (parsedCtx != null)
                {
                    // Ensure RIP/RSP match stackFrame even when StackWalk64 advances via frame-pointer/leaf fallback
                    parsedCtx.InstructionPointer64 = stackFrame.AddrPC.Offset;
                    parsedCtx.InstructionPointer = $"0x{stackFrame.AddrPC.Offset:X16}";
                    parsedCtx.Registers["RIP"] = parsedCtx.InstructionPointer;
                    parsedCtx.StackPointer64 = stackFrame.AddrStack.Offset;
                    parsedCtx.StackPointer = $"0x{stackFrame.AddrStack.Offset:X16}";
                    parsedCtx.Registers["RSP"] = parsedCtx.StackPointer;
                }
                frames.Add(new UnwoundFrameInfo
                {
                    FrameIndex = frames.Count,
                    InstructionPointer = stackFrame.AddrPC.Offset,
                    StackPointer = stackFrame.AddrStack.Offset,
                    ReturnAddress = stackFrame.AddrReturn.Offset,
                    FramePointer = stackFrame.AddrFrame.Offset,
                    Context = parsedCtx
                });

                if (stackFrame.AddrReturn.Offset == 0)
                {
                    break;
                }
            }

            GC.KeepAlive(readMemCb);
            GC.KeepAlive(getModBaseCb);
            GC.KeepAlive(funcTableCb);
        }
        catch
        {
            // Gracefully return whatever frames were unwound so far
        }
        finally
        {
            if (runtimeFuncPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(runtimeFuncPtr);
            }
            if (rawAlloc != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(rawAlloc);
            }
        }

        return frames;
    }
}
