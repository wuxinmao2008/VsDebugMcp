using System.Collections.Generic;
using VsDebugMcp.Protocol;
using Xunit;

namespace VsDebugMcp.Protocol.Tests;

public sealed class MixedStackAlignerTests
{
    [Theory]
    [InlineData("[Inline Frame] Qt5Core.dll!QObject::connect", "C++", true)]
    [InlineData("[内联框架] Qt5Core.dll!QObject::connect", "C++", true)]
    [InlineData("[Managed to Native Transition]", null, true)]
    [InlineData("[托管到本机的转换]", null, true)]
    [InlineData("[External Code]", null, true)]
    [InlineData("ColoursPrinting.App.Main()", "C#", true)]
    [InlineData("Qt5Core.dll!QEventLoop::exec()", "C++", false)]
    [InlineData("user32.dll!MessageBoxW", null, false)]
    public void IsPseudoOrManagedFrame_DetectsNonNativeFrames(string fn, string? lang, bool expected)
    {
        var frame = new StackFrameInfo { FunctionName = fn, Language = lang };
        Assert.Equal(expected, MixedStackAligner.IsPseudoOrManagedFrame(frame));
    }

    [Fact]
    public void FindMatchingUnwoundIndex_SkipsPseudoAndManagedFramesWithoutDrifting()
    {
        var modules = new List<ModuleRange>
        {
            new() { Name = "user32.dll", BaseAddress = 0x7FF810000000, EndAddress = 0x7FF810100000 },
            new() { Name = "Qt5Core.dll", BaseAddress = 0x7FF820000000, EndAddress = 0x7FF820500000 },
        };

        var unwound = new List<UnwoundFrameInfo>
        {
            new() { FrameIndex = 0, InstructionPointer = 0x7FF810001234, StackPointer = 0x1000 },
            new() { FrameIndex = 1, InstructionPointer = 0x7FF820005678, StackPointer = 0x1080 },
        };

        // Frame 0: native user32.dll -> matches unwound[0]
        var f0 = new StackFrameInfo { FunctionName = "MessageBoxW", Module = "user32.dll" };
        Assert.Equal(0, MixedStackAligner.FindMatchingUnwoundIndex(f0, unwound, modules, 0));

        // Frame 1: managed frame -> must NOT match unwound[1]
        var f1 = new StackFrameInfo { FunctionName = "ColoursCore.MsgBox", Language = "C#", Module = "ColoursCore.dll" };
        Assert.Equal(-1, MixedStackAligner.FindMatchingUnwoundIndex(f1, unwound, modules, 1));

        // Frame 2: inline pseudo frame -> must NOT match unwound[1]
        var f2 = new StackFrameInfo { FunctionName = "[Inline Frame] Qt5Core.dll!foo", Module = "Qt5Core.dll" };
        Assert.Equal(-1, MixedStackAligner.FindMatchingUnwoundIndex(f2, unwound, modules, 1));

        // Frame 3: native Qt5Core.dll -> still aligns to unwound[1]!
        var f3 = new StackFrameInfo { FunctionName = "QEventLoop::exec", Module = @"C:\app\Qt5Core.dll", Language = "C++" };
        Assert.Equal(1, MixedStackAligner.FindMatchingUnwoundIndex(f3, unwound, modules, 1));
    }

    [Fact]
    public void FindMatchingUnwoundIndex_ReturnsMinusOneWhenModuleDoesNotMatch()
    {
        var modules = new List<ModuleRange>
        {
            new() { Name = "kernel32.dll", BaseAddress = 0x7FF830000000, EndAddress = 0x7FF830100000 },
        };
        var unwound = new List<UnwoundFrameInfo>
        {
            new() { FrameIndex = 0, InstructionPointer = 0x7FF830001000, StackPointer = 0x2000 },
        };

        var f = new StackFrameInfo { FunctionName = "UnknownFunc", Module = "ntdll.dll" };
        Assert.Equal(-1, MixedStackAligner.FindMatchingUnwoundIndex(f, unwound, modules, 0));
    }
}
