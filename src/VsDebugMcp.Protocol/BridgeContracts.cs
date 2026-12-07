using System.Collections.Generic;
using System.Runtime.Serialization;

namespace VsDebugMcp.Protocol;

[DataContract]
public sealed class HandshakeRequest
{
    [DataMember(Name = "hostVersion", Order = 1)]
    public string HostVersion { get; set; } = string.Empty;

    [DataMember(Name = "hostProcessId", Order = 2)]
    public int HostProcessId { get; set; }
}

[DataContract]
public sealed class HandshakeResponse
{
    [DataMember(Name = "protocolVersion", Order = 1)]
    public string ProtocolVersion { get; set; } = BridgeProtocol.Version;

    [DataMember(Name = "bridgeVersion", Order = 2)]
    public string BridgeVersion { get; set; } = string.Empty;

    [DataMember(Name = "visualStudioVersion", Order = 3)]
    public string VisualStudioVersion { get; set; } = string.Empty;

    [DataMember(Name = "visualStudioProcessId", Order = 4)]
    public int VisualStudioProcessId { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 5)]
    public string VsInstanceId { get; set; } = string.Empty;
}

[DataContract]
public sealed class HealthResponse
{
    [DataMember(Name = "status", Order = 1)]
    public string Status { get; set; } = "ok";

    [DataMember(Name = "utcTimestamp", Order = 2)]
    public string UtcTimestamp { get; set; } = string.Empty;
}

[DataContract]
public sealed class CapabilityDescriptor
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "version", Order = 2)]
    public string Version { get; set; } = string.Empty;

    [DataMember(Name = "isStub", Order = 3)]
    public bool IsStub { get; set; }
}

[DataContract]
public sealed class CapabilitiesResponse
{
    [DataMember(Name = "bridgeVersion", Order = 1)]
    public string BridgeVersion { get; set; } = string.Empty;

    [DataMember(Name = "visualStudioVersion", Order = 2)]
    public string VisualStudioVersion { get; set; } = string.Empty;

    [DataMember(Name = "protocolVersion", Order = 3)]
    public string ProtocolVersion { get; set; } = BridgeProtocol.Version;

    [DataMember(Name = "capabilities", Order = 4)]
    public List<CapabilityDescriptor> Capabilities { get; set; } = new();
}

[DataContract]
public sealed class ShutdownResponse
{
    [DataMember(Name = "accepted", Order = 1)]
    public bool Accepted { get; set; }
}

[DataContract]
public sealed class GetProjectsInSolutionResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "solution", Order = 2)]
    public SolutionInfo Solution { get; set; } = new();

    [DataMember(Name = "projects", Order = 3)]
    public List<SolutionProjectInfo> Projects { get; set; } = new();

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class SolutionInfo
{
    [DataMember(Name = "isOpen", Order = 1)]
    public bool IsOpen { get; set; }

    [DataMember(Name = "name", Order = 2)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 3)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "directory", Order = 4)]
    public string Directory { get; set; } = string.Empty;

    [DataMember(Name = "projectCount", Order = 5)]
    public int ProjectCount { get; set; }
}

[DataContract]
public sealed class SolutionProjectInfo
{
    [DataMember(Name = "id", Order = 1)]
    public string Id { get; set; } = string.Empty;

    [DataMember(Name = "name", Order = 2)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "projectFilePath", Order = 3)]
    public string ProjectFilePath { get; set; } = string.Empty;

    [DataMember(Name = "projectDirectory", Order = 4)]
    public string ProjectDirectory { get; set; } = string.Empty;

    [DataMember(Name = "projectGuid", Order = 5)]
    public string ProjectGuid { get; set; } = string.Empty;

    [DataMember(Name = "typeGuid", Order = 6)]
    public string TypeGuid { get; set; } = string.Empty;

    [DataMember(Name = "kind", Order = 7)]
    public string Kind { get; set; } = "project";

    [DataMember(Name = "isLoaded", Order = 8)]
    public bool IsLoaded { get; set; } = true;

    [DataMember(Name = "isUnsupported", Order = 9)]
    public bool IsUnsupported { get; set; }
}

[DataContract]
public sealed class BridgeWarning
{
    [DataMember(Name = "code", Order = 1)]
    public string Code { get; set; } = string.Empty;

    [DataMember(Name = "message", Order = 2)]
    public string Message { get; set; } = string.Empty;

    [DataMember(Name = "projectId", Order = 3, EmitDefaultValue = false)]
    public string? ProjectId { get; set; }
}

[DataContract]
public sealed class GetFilesInProjectRequest
{
    [DataMember(Name = "projectId", Order = 1, EmitDefaultValue = false)]
    public string? ProjectId { get; set; }

    [DataMember(Name = "extensionFilter", Order = 2, EmitDefaultValue = false)]
    public string? ExtensionFilter { get; set; }
}

[DataContract]
public sealed class ProjectFileInfo
{
    [DataMember(Name = "filePath", Order = 1)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "relativePath", Order = 2)]
    public string RelativePath { get; set; } = string.Empty;

    [DataMember(Name = "filterPath", Order = 3, EmitDefaultValue = false)]
    public string? FilterPath { get; set; }

    [DataMember(Name = "extension", Order = 4)]
    public string Extension { get; set; } = string.Empty;
}

[DataContract]
public sealed class ProjectFilesGroup
{
    [DataMember(Name = "projectId", Order = 1)]
    public string ProjectId { get; set; } = string.Empty;

    [DataMember(Name = "projectName", Order = 2)]
    public string ProjectName { get; set; } = string.Empty;

    [DataMember(Name = "projectFilePath", Order = 3)]
    public string ProjectFilePath { get; set; } = string.Empty;

    [DataMember(Name = "files", Order = 4)]
    public List<ProjectFileInfo> Files { get; set; } = new();

    [DataMember(Name = "fileCount", Order = 5)]
    public int FileCount { get; set; }
}

[DataContract]
public sealed class GetFilesInProjectResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "projects", Order = 2)]
    public List<ProjectFilesGroup> Projects { get; set; } = new();

    [DataMember(Name = "totalFileCount", Order = 3)]
    public int TotalFileCount { get; set; }

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetInfoRequest
{
}

[DataContract]
public sealed class DebuggerGetInfoResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "mode", Order = 2)]
    public string Mode { get; set; } = "design";

    [DataMember(Name = "isDebugging", Order = 3)]
    public bool IsDebugging { get; set; }

    [DataMember(Name = "currentProcessId", Order = 4, EmitDefaultValue = false)]
    public int? CurrentProcessId { get; set; }

    [DataMember(Name = "currentProcessName", Order = 5, EmitDefaultValue = false)]
    public string? CurrentProcessName { get; set; }

    [DataMember(Name = "currentThreadId", Order = 6, EmitDefaultValue = false)]
    public int? CurrentThreadId { get; set; }

    [DataMember(Name = "currentThreadName", Order = 7, EmitDefaultValue = false)]
    public string? CurrentThreadName { get; set; }

    [DataMember(Name = "breakpointCount", Order = 8)]
    public int BreakpointCount { get; set; }

    [DataMember(Name = "lastBreakReason", Order = 9, EmitDefaultValue = false)]
    public string? LastBreakReason { get; set; }

    [DataMember(Name = "isDump", Order = 10, EmitDefaultValue = false)]
    public bool IsDump { get; set; }

    [DataMember(Name = "dumpFilePath", Order = 11, EmitDefaultValue = false)]
    public string? DumpFilePath { get; set; }
}

[DataContract]
public sealed class BreakpointSpec
{
    [DataMember(Name = "line", Order = 1)]
    public int Line { get; set; }

    [DataMember(Name = "column", Order = 2, EmitDefaultValue = false)]
    public int? Column { get; set; }

    [DataMember(Name = "condition", Order = 3, EmitDefaultValue = false)]
    public string? Condition { get; set; }

    [DataMember(Name = "enabled", Order = 4)]
    public bool Enabled { get; set; } = true;

    [DataMember(Name = "conditionType", Order = 5, EmitDefaultValue = false)]
    public string? ConditionType { get; set; }

    [DataMember(Name = "hitCountTarget", Order = 6, EmitDefaultValue = false)]
    public int? HitCountTarget { get; set; }

    [DataMember(Name = "hitCountType", Order = 7, EmitDefaultValue = false)]
    public string? HitCountType { get; set; }
}

[DataContract]
public sealed class BreakpointInfo
{
    [DataMember(Name = "id", Order = 1)]
    public string Id { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 2)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "line", Order = 3)]
    public int Line { get; set; }

    [DataMember(Name = "column", Order = 4)]
    public int Column { get; set; } = 1;

    [DataMember(Name = "condition", Order = 5, EmitDefaultValue = false)]
    public string? Condition { get; set; }

    [DataMember(Name = "enabled", Order = 6)]
    public bool Enabled { get; set; } = true;

    [DataMember(Name = "isBound", Order = 7)]
    public bool IsBound { get; set; }

    [DataMember(Name = "conditionType", Order = 8, EmitDefaultValue = false)]
    public string? ConditionType { get; set; }

    [DataMember(Name = "hitCountTarget", Order = 9, EmitDefaultValue = false)]
    public int? HitCountTarget { get; set; }

    [DataMember(Name = "hitCountType", Order = 10, EmitDefaultValue = false)]
    public string? HitCountType { get; set; }

    [DataMember(Name = "currentHitCount", Order = 11, EmitDefaultValue = false)]
    public int? CurrentHitCount { get; set; }
}

[DataContract]
public sealed class DebuggerSetBreakpointsRequest
{
    [DataMember(Name = "filePath", Order = 1)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "breakpoints", Order = 2)]
    public List<BreakpointSpec> Breakpoints { get; set; } = new();

    [DataMember(Name = "clearExisting", Order = 3)]
    public bool ClearExisting { get; set; }
}

[DataContract]
public sealed class DebuggerSetBreakpointsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 2)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "breakpoints", Order = 3)]
    public List<BreakpointInfo> Breakpoints { get; set; } = new();

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class StackFrameInfo
{
    [DataMember(Name = "frameIndex", Order = 1)]
    public int FrameIndex { get; set; }

    [DataMember(Name = "functionName", Order = 2)]
    public string FunctionName { get; set; } = string.Empty;

    [DataMember(Name = "fileName", Order = 3, EmitDefaultValue = false)]
    public string? FileName { get; set; }

    [DataMember(Name = "lineNumber", Order = 4, EmitDefaultValue = false)]
    public int? LineNumber { get; set; }

    [DataMember(Name = "language", Order = 5, EmitDefaultValue = false)]
    public string? Language { get; set; }

    [DataMember(Name = "module", Order = 6, EmitDefaultValue = false)]
    public string? Module { get; set; }

    [DataMember(Name = "columnNumber", Order = 7, EmitDefaultValue = false)]
    public int? ColumnNumber { get; set; }

    [DataMember(Name = "userCode", Order = 8, EmitDefaultValue = false)]
    public bool? UserCode { get; set; }

    [DataMember(Name = "instructionPointer", Order = 9, EmitDefaultValue = false)]
    public string? InstructionPointer { get; set; }

    [DataMember(Name = "stackPointer", Order = 10, EmitDefaultValue = false)]
    public string? StackPointer { get; set; }

    [DataMember(Name = "returnAddress", Order = 11, EmitDefaultValue = false)]
    public string? ReturnAddress { get; set; }
}

[DataContract]
public sealed class DebuggerGetCallStackRequest
{
    [DataMember(Name = "threadId", Order = 1, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }

    [DataMember(Name = "maxFrames", Order = 2, EmitDefaultValue = false)]
    public int? MaxFrames { get; set; }

    [DataMember(Name = "userCodeOnly", Order = 3, EmitDefaultValue = false)]
    public bool? UserCodeOnly { get; set; }

    [DataMember(Name = "collapseExternal", Order = 4, EmitDefaultValue = false)]
    public bool? CollapseExternal { get; set; }

    [DataMember(Name = "compact", Order = 5, EmitDefaultValue = false)]
    public bool? Compact { get; set; }
}

[DataContract]
public sealed class DebuggerGetCallStackResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "threadId", Order = 2)]
    public int ThreadId { get; set; }

    [DataMember(Name = "threadName", Order = 3, EmitDefaultValue = false)]
    public string? ThreadName { get; set; }

    [DataMember(Name = "frames", Order = 4)]
    public List<StackFrameInfo> Frames { get; set; } = new();

    [DataMember(Name = "totalFrames", Order = 5)]
    public int TotalFrames { get; set; }

    [DataMember(Name = "truncated", Order = 6)]
    public bool Truncated { get; set; }

    [DataMember(Name = "firstUserFrameIndex", Order = 7, EmitDefaultValue = false)]
    public int? FirstUserFrameIndex { get; set; }

    [DataMember(Name = "userCodeFramesCount", Order = 8, EmitDefaultValue = false)]
    public int? UserCodeFramesCount { get; set; }
}

[DataContract]
public sealed class DebuggerEvaluateExprRequest
{
    [DataMember(Name = "expression", Order = 1)]
    public string Expression { get; set; } = string.Empty;

    [DataMember(Name = "frameIndex", Order = 2, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }

    [DataMember(Name = "timeoutMs", Order = 3, EmitDefaultValue = false)]
    public int? TimeoutMs { get; set; }

    [DataMember(Name = "allowSideEffects", Order = 4)]
    public bool AllowSideEffects { get; set; }

    [DataMember(Name = "threadId", Order = 5, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }
}

[DataContract]
public sealed class DebuggerEvaluateExprResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "expression", Order = 2)]
    public string Expression { get; set; } = string.Empty;

    [DataMember(Name = "value", Order = 3)]
    public string Value { get; set; } = string.Empty;

    [DataMember(Name = "type", Order = 4)]
    public string Type { get; set; } = string.Empty;

    [DataMember(Name = "isValid", Order = 5)]
    public bool IsValid { get; set; }

    [DataMember(Name = "frameIndex", Order = 6)]
    public int FrameIndex { get; set; }

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerStepRequest
{
    [DataMember(Name = "waitForBreak", Order = 1)]
    public bool WaitForBreak { get; set; } = true;
}

[DataContract]
public sealed class DebuggerContinueRequest
{
    [DataMember(Name = "waitForBreak", Order = 1)]
    public bool WaitForBreak { get; set; }
}

[DataContract]
public sealed class DebuggerPauseRequest
{
    [DataMember(Name = "waitForBreak", Order = 1)]
    public bool WaitForBreak { get; set; } = true;
}

[DataContract]
public sealed class DebuggerStopRequest
{
    [DataMember(Name = "waitForStop", Order = 1)]
    public bool WaitForStop { get; set; }
}

[DataContract]
public sealed class DebuggerExecutionResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "action", Order = 2)]
    public string Action { get; set; } = string.Empty;

    [DataMember(Name = "previousMode", Order = 3)]
    public string PreviousMode { get; set; } = string.Empty;

    [DataMember(Name = "currentMode", Order = 4)]
    public string CurrentMode { get; set; } = string.Empty;

    [DataMember(Name = "isDebugging", Order = 5)]
    public bool IsDebugging { get; set; }

    [DataMember(Name = "lastBreakReason", Order = 6, EmitDefaultValue = false)]
    public string? LastBreakReason { get; set; }

    [DataMember(Name = "currentProcessId", Order = 7, EmitDefaultValue = false)]
    public int? CurrentProcessId { get; set; }

    [DataMember(Name = "currentThreadId", Order = 8, EmitDefaultValue = false)]
    public int? CurrentThreadId { get; set; }

    [DataMember(Name = "topFrame", Order = 9, EmitDefaultValue = false)]
    public StackFrameInfo? TopFrame { get; set; }

    [DataMember(Name = "warnings", Order = 10)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerStartRequest
{
    [DataMember(Name = "waitForBreak", Order = 1)]
    public bool WaitForBreak { get; set; } = true;

    [DataMember(Name = "timeoutMs", Order = 2, EmitDefaultValue = false)]
    public int? TimeoutMs { get; set; }

    [DataMember(Name = "target", Order = 3, EmitDefaultValue = false)]
    public string? Target { get; set; }

    [DataMember(Name = "arguments", Order = 4, EmitDefaultValue = false)]
    public string? Arguments { get; set; }

    [DataMember(Name = "workingDirectory", Order = 5, EmitDefaultValue = false)]
    public string? WorkingDirectory { get; set; }

    [DataMember(Name = "environment", Order = 6, EmitDefaultValue = false)]
    public Dictionary<string, string>? Environment { get; set; }
}

[DataContract]
public sealed class DebuggerEvaluateExpressionsRequest
{
    [DataMember(Name = "expressions", Order = 1)]
    public List<string> Expressions { get; set; } = new();

    [DataMember(Name = "frameIndex", Order = 2, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }

    [DataMember(Name = "timeoutMs", Order = 3, EmitDefaultValue = false)]
    public int? TimeoutMs { get; set; }

    [DataMember(Name = "allowSideEffects", Order = 4)]
    public bool AllowSideEffects { get; set; }

    [DataMember(Name = "threadId", Order = 5, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }
}

[DataContract]
public sealed class DebuggerExpressionItemResult
{
    [DataMember(Name = "expression", Order = 1)]
    public string Expression { get; set; } = string.Empty;

    [DataMember(Name = "value", Order = 2)]
    public string Value { get; set; } = string.Empty;

    [DataMember(Name = "type", Order = 3)]
    public string Type { get; set; } = string.Empty;

    [DataMember(Name = "isValid", Order = 4)]
    public bool IsValid { get; set; }

    [DataMember(Name = "error", Order = 5, EmitDefaultValue = false)]
    public string? Error { get; set; }
}

[DataContract]
public sealed class DebuggerEvaluateExpressionsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "frameIndex", Order = 2)]
    public int FrameIndex { get; set; }

    [DataMember(Name = "results", Order = 3)]
    public List<DebuggerExpressionItemResult> Results { get; set; } = new();

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetLocalsRequest
{
    [DataMember(Name = "frameIndex", Order = 1, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }

    [DataMember(Name = "maxCount", Order = 2, EmitDefaultValue = false)]
    public int? MaxCount { get; set; }

    [DataMember(Name = "threadId", Order = 3, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }
}

[DataContract]
public sealed class DebuggerVariableInfo
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "value", Order = 2)]
    public string Value { get; set; } = string.Empty;

    [DataMember(Name = "type", Order = 3)]
    public string Type { get; set; } = string.Empty;

    [DataMember(Name = "isArgument", Order = 4)]
    public bool IsArgument { get; set; }
}

[DataContract]
public sealed class DebuggerGetLocalsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "frameIndex", Order = 2)]
    public int FrameIndex { get; set; }

    [DataMember(Name = "variables", Order = 3)]
    public List<DebuggerVariableInfo> Variables { get; set; } = new();

    [DataMember(Name = "totalCount", Order = 4)]
    public int TotalCount { get; set; }

    [DataMember(Name = "truncated", Order = 5)]
    public bool Truncated { get; set; }

    [DataMember(Name = "warnings", Order = 6)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class RunBuildRequest
{
    [DataMember(Name = "configuration", Order = 1, EmitDefaultValue = false)]
    public string? Configuration { get; set; }

    [DataMember(Name = "platform", Order = 2, EmitDefaultValue = false)]
    public string? Platform { get; set; }

    [DataMember(Name = "projectName", Order = 3, EmitDefaultValue = false)]
    public string? ProjectName { get; set; }

    [DataMember(Name = "action", Order = 4, EmitDefaultValue = false)]
    public string? Action { get; set; }
}

[DataContract]
public sealed class GetBuildStatusRequest
{
    [DataMember(Name = "buildTaskId", Order = 1, EmitDefaultValue = false)]
    public string? BuildTaskId { get; set; }
}

[DataContract]
public sealed class CancelBuildRequest
{
    [DataMember(Name = "buildTaskId", Order = 1)]
    public string BuildTaskId { get; set; } = string.Empty;
}

[DataContract]
public sealed class BuildTaskResponse
{
    [DataMember(Name = "buildTaskId", Order = 1)]
    public string BuildTaskId { get; set; } = string.Empty;

    [DataMember(Name = "vsInstanceId", Order = 2)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "state", Order = 3)]
    public string State { get; set; } = BuildStates.Starting;

    [DataMember(Name = "configuration", Order = 4)]
    public string Configuration { get; set; } = string.Empty;

    [DataMember(Name = "platform", Order = 5)]
    public string Platform { get; set; } = string.Empty;

    [DataMember(Name = "requestedAtUtc", Order = 6)]
    public string RequestedAtUtc { get; set; } = string.Empty;

    [DataMember(Name = "startedAtUtc", Order = 7, EmitDefaultValue = false)]
    public string? StartedAtUtc { get; set; }

    [DataMember(Name = "completedAtUtc", Order = 8, EmitDefaultValue = false)]
    public string? CompletedAtUtc { get; set; }

    [DataMember(Name = "succeeded", Order = 9, EmitDefaultValue = false)]
    public bool? Succeeded { get; set; }

    [DataMember(Name = "cancelRequested", Order = 10)]
    public bool CancelRequested { get; set; }

    [DataMember(Name = "durationSeconds", Order = 11, EmitDefaultValue = false)]
    public double? DurationSeconds { get; set; }

    [DataMember(Name = "errorCount", Order = 12, EmitDefaultValue = false)]
    public int? ErrorCount { get; set; }

    [DataMember(Name = "topErrors", Order = 13, EmitDefaultValue = false)]
    public List<string>? TopErrors { get; set; }

    [DataMember(Name = "projectName", Order = 14, EmitDefaultValue = false)]
    public string? ProjectName { get; set; }

    [DataMember(Name = "action", Order = 15, EmitDefaultValue = false)]
    public string? Action { get; set; }
}

[DataContract]
public sealed class CancelBuildResponse
{
    [DataMember(Name = "accepted", Order = 1)]
    public bool Accepted { get; set; }

    [DataMember(Name = "build", Order = 2)]
    public BuildTaskResponse Build { get; set; } = new();
}

[DataContract]
public sealed class GetErrorsRequest
{
    [DataMember(Name = "buildTaskId", Order = 1, EmitDefaultValue = false)]
    public string? BuildTaskId { get; set; }

    [DataMember(Name = "severities", Order = 2, EmitDefaultValue = false)]
    public List<string>? Severities { get; set; }

    [DataMember(Name = "project", Order = 3, EmitDefaultValue = false)]
    public string? Project { get; set; }

    [DataMember(Name = "file", Order = 4, EmitDefaultValue = false)]
    public string? File { get; set; }

    [DataMember(Name = "maxCount", Order = 5, EmitDefaultValue = false)]
    public int? MaxCount { get; set; }
}

[DataContract]
public sealed class GetErrorsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "buildTaskId", Order = 2, EmitDefaultValue = false)]
    public string? BuildTaskId { get; set; }

    [DataMember(Name = "snapshotAtUtc", Order = 3)]
    public string SnapshotAtUtc { get; set; } = string.Empty;

    [DataMember(Name = "totalCount", Order = 4)]
    public int TotalCount { get; set; }

    [DataMember(Name = "returnedCount", Order = 5)]
    public int ReturnedCount { get; set; }

    [DataMember(Name = "truncated", Order = 6)]
    public bool Truncated { get; set; }

    [DataMember(Name = "items", Order = 7)]
    public List<VisualStudioDiagnostic> Items { get; set; } = new();
}

[DataContract]
public sealed class VisualStudioDiagnostic
{
    [DataMember(Name = "severity", Order = 1)]
    public string Severity { get; set; } = string.Empty;

    [DataMember(Name = "code", Order = 2)]
    public string Code { get; set; } = string.Empty;

    [DataMember(Name = "message", Order = 3)]
    public string Message { get; set; } = string.Empty;

    [DataMember(Name = "project", Order = 4)]
    public string Project { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 5)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "line", Order = 6, EmitDefaultValue = false)]
    public int? Line { get; set; }

    [DataMember(Name = "column", Order = 7, EmitDefaultValue = false)]
    public int? Column { get; set; }

    [DataMember(Name = "buildTool", Order = 8)]
    public string BuildTool { get; set; } = string.Empty;
}

[DataContract]
public sealed class GetOutputWindowLogsRequest
{
    [DataMember(Name = "source", Order = 1, EmitDefaultValue = false)]
    public string? Source { get; set; }

    [DataMember(Name = "maxChars", Order = 2, EmitDefaultValue = false)]
    public int? MaxChars { get; set; }
}

[DataContract]
public sealed class GetOutputWindowLogsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "source", Order = 2)]
    public string Source { get; set; } = string.Empty;

    [DataMember(Name = "capturedAtUtc", Order = 3)]
    public string CapturedAtUtc { get; set; } = string.Empty;

    [DataMember(Name = "totalChars", Order = 4)]
    public int TotalChars { get; set; }

    [DataMember(Name = "returnedChars", Order = 5)]
    public int ReturnedChars { get; set; }

    [DataMember(Name = "truncated", Order = 6)]
    public bool Truncated { get; set; }

    [DataMember(Name = "text", Order = 7)]
    public string Text { get; set; } = string.Empty;
}

[DataContract]
public sealed class VisualStudioInstanceDescriptor
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "visualStudioProcessId", Order = 2)]
    public int VisualStudioProcessId { get; set; }

    [DataMember(Name = "processStartTimeUtcTicks", Order = 3)]
    public long ProcessStartTimeUtcTicks { get; set; }

    [DataMember(Name = "visualStudioVersion", Order = 4)]
    public string VisualStudioVersion { get; set; } = string.Empty;

    [DataMember(Name = "solutionName", Order = 5)]
    public string SolutionName { get; set; } = string.Empty;

    [DataMember(Name = "solutionFilePath", Order = 6)]
    public string SolutionFilePath { get; set; } = string.Empty;

    [DataMember(Name = "bridgePipeName", Order = 7)]
    public string BridgePipeName { get; set; } = string.Empty;

    [DataMember(Name = "registeredAtUtc", Order = 8)]
    public string RegisteredAtUtc { get; set; } = string.Empty;

    [DataMember(Name = "lastHeartbeatUtc", Order = 9)]
    public string LastHeartbeatUtc { get; set; } = string.Empty;

    [DataMember(Name = "isDebugging", Order = 10, EmitDefaultValue = false)]
    public bool IsDebugging { get; set; }

    [DataMember(Name = "debugMode", Order = 11, EmitDefaultValue = false)]
    public string? DebugMode { get; set; }

    [DataMember(Name = "debugTarget", Order = 12, EmitDefaultValue = false)]
    public string? DebugTarget { get; set; }
}

[DataContract]
public sealed class HostStatusResponse
{
    [DataMember(Name = "hostVersion", Order = 1)]
    public string HostVersion { get; set; } = string.Empty;

    [DataMember(Name = "protocolVersion", Order = 2)]
    public string ProtocolVersion { get; set; } = BridgeProtocol.Version;

    [DataMember(Name = "instances", Order = 3)]
    public List<VisualStudioInstanceDescriptor> Instances { get; set; } = new();
}

[DataContract]
public sealed class RegisterInstanceRequest
{
    [DataMember(Name = "instance", Order = 1)]
    public VisualStudioInstanceDescriptor Instance { get; set; } = new();
}

[DataContract]
public sealed class RegisterInstanceResponse
{
    [DataMember(Name = "accepted", Order = 1)]
    public bool Accepted { get; set; }

    [DataMember(Name = "heartbeatIntervalSeconds", Order = 2)]
    public int HeartbeatIntervalSeconds { get; set; }
}

[DataContract]
public sealed class HeartbeatInstanceRequest
{
    [DataMember(Name = "instance", Order = 1)]
    public VisualStudioInstanceDescriptor Instance { get; set; } = new();
}

[DataContract]
public sealed class HeartbeatInstanceResponse
{
    [DataMember(Name = "accepted", Order = 1)]
    public bool Accepted { get; set; }
}

[DataContract]
public sealed class UnregisterInstanceRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;
}

[DataContract]
public sealed class UnregisterInstanceResponse
{
    [DataMember(Name = "removed", Order = 1)]
    public bool Removed { get; set; }
}

[DataContract]
public sealed class GetTestsRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "projectName", Order = 2, EmitDefaultValue = false)]
    public string? ProjectName { get; set; }

    [DataMember(Name = "filter", Order = 3, EmitDefaultValue = false)]
    public string? Filter { get; set; }
}

[DataContract]
public sealed class VsTestItem
{
    [DataMember(Name = "testId", Order = 1)]
    public string TestId { get; set; } = string.Empty;

    [DataMember(Name = "displayName", Order = 2)]
    public string DisplayName { get; set; } = string.Empty;

    [DataMember(Name = "fullyQualifiedName", Order = 3)]
    public string FullyQualifiedName { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 4, EmitDefaultValue = false)]
    public string? FilePath { get; set; }

    [DataMember(Name = "lineNumber", Order = 5, EmitDefaultValue = false)]
    public int? LineNumber { get; set; }

    [DataMember(Name = "projectId", Order = 6, EmitDefaultValue = false)]
    public string? ProjectId { get; set; }

    [DataMember(Name = "source", Order = 7, EmitDefaultValue = false)]
    public string? Source { get; set; }

    [DataMember(Name = "state", Order = 8)]
    public string State { get; set; } = "NotRun";

    [DataMember(Name = "durationMs", Order = 9, EmitDefaultValue = false)]
    public double? DurationMs { get; set; }

    [DataMember(Name = "lastErrorMessage", Order = 10, EmitDefaultValue = false)]
    public string? LastErrorMessage { get; set; }
}

[DataContract]
public sealed class GetTestsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "tests", Order = 2)]
    public List<VsTestItem> Tests { get; set; } = new();

    [DataMember(Name = "totalCount", Order = 3)]
    public int TotalCount { get; set; }
}

[DataContract]
public sealed class RunTestsRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "testIds", Order = 2, EmitDefaultValue = false)]
    public List<string>? TestIds { get; set; }
}

[DataContract]
public sealed class RunTestsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "testRunId", Order = 2)]
    public string TestRunId { get; set; } = string.Empty;

    [DataMember(Name = "state", Order = 3)]
    public string State { get; set; } = TestRunStates.Starting;

    [DataMember(Name = "totalCount", Order = 4)]
    public int TotalCount { get; set; }

    [DataMember(Name = "startedAt", Order = 5)]
    public string StartedAt { get; set; } = string.Empty;

    [DataMember(Name = "completedAt", Order = 6, EmitDefaultValue = false)]
    public string? CompletedAt { get; set; }

    [DataMember(Name = "passedCount", Order = 7, EmitDefaultValue = false)]
    public int? PassedCount { get; set; }

    [DataMember(Name = "failedCount", Order = 8, EmitDefaultValue = false)]
    public int? FailedCount { get; set; }

    [DataMember(Name = "skippedCount", Order = 9, EmitDefaultValue = false)]
    public int? SkippedCount { get; set; }

    [DataMember(Name = "durationSeconds", Order = 10, EmitDefaultValue = false)]
    public double? DurationSeconds { get; set; }

    [DataMember(Name = "failedTestNames", Order = 11, EmitDefaultValue = false)]
    public List<string>? FailedTestNames { get; set; }

    [DataMember(Name = "consoleOutput", Order = 12, EmitDefaultValue = false)]
    public string? ConsoleOutput { get; set; }
}

[DataContract]
public sealed class GetTestRunStatusRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "testRunId", Order = 2, EmitDefaultValue = false)]
    public string? TestRunId { get; set; }
}

[DataContract]
public sealed class VsTestResult
{
    [DataMember(Name = "testId", Order = 1)]
    public string TestId { get; set; } = string.Empty;

    [DataMember(Name = "displayName", Order = 2)]
    public string DisplayName { get; set; } = string.Empty;

    [DataMember(Name = "outcome", Order = 3)]
    public string Outcome { get; set; } = "None";

    [DataMember(Name = "durationMs", Order = 4)]
    public double DurationMs { get; set; }

    [DataMember(Name = "errorMessage", Order = 5, EmitDefaultValue = false)]
    public string? ErrorMessage { get; set; }

    [DataMember(Name = "stackTrace", Order = 6, EmitDefaultValue = false)]
    public string? StackTrace { get; set; }

    [DataMember(Name = "standardOutput", Order = 7, EmitDefaultValue = false)]
    public string? StandardOutput { get; set; }

    [DataMember(Name = "standardError", Order = 8, EmitDefaultValue = false)]
    public string? StandardError { get; set; }
}

[DataContract]
public sealed class TestRunStatusResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "testRunId", Order = 2)]
    public string TestRunId { get; set; } = string.Empty;

    [DataMember(Name = "state", Order = 3)]
    public string State { get; set; } = TestRunStates.Running;

    [DataMember(Name = "totalCount", Order = 4)]
    public int TotalCount { get; set; }

    [DataMember(Name = "passedCount", Order = 5)]
    public int PassedCount { get; set; }

    [DataMember(Name = "failedCount", Order = 6)]
    public int FailedCount { get; set; }

    [DataMember(Name = "skippedCount", Order = 7)]
    public int SkippedCount { get; set; }

    [DataMember(Name = "durationMs", Order = 8)]
    public double DurationMs { get; set; }

    [DataMember(Name = "results", Order = 9)]
    public List<VsTestResult> Results { get; set; } = new();

    [DataMember(Name = "consoleOutput", Order = 10, EmitDefaultValue = false)]
    public string? ConsoleOutput { get; set; }
}

[DataContract]
public sealed class CancelTestRunRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "testRunId", Order = 2, EmitDefaultValue = false)]
    public string? TestRunId { get; set; }
}

[DataContract]
public sealed class CancelTestRunResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "testRunId", Order = 2)]
    public string TestRunId { get; set; } = string.Empty;

    [DataMember(Name = "state", Order = 3)]
    public string State { get; set; } = TestRunStates.Cancelled;

    [DataMember(Name = "cancelRequested", Order = 4)]
    public bool CancelRequested { get; set; }
}

[DataContract]
public sealed class DebugTestRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "testId", Order = 2)]
    public string TestId { get; set; } = string.Empty;

    [DataMember(Name = "waitForBreak", Order = 3, EmitDefaultValue = false)]
    public bool? WaitForBreak { get; set; }

    [DataMember(Name = "timeoutMs", Order = 4, EmitDefaultValue = false)]
    public int? TimeoutMs { get; set; }
}

[DataContract]
public sealed class DebugTestResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "testRunId", Order = 2)]
    public string TestRunId { get; set; } = string.Empty;

    [DataMember(Name = "testId", Order = 3)]
    public string TestId { get; set; } = string.Empty;

    [DataMember(Name = "testDisplayName", Order = 4)]
    public string TestDisplayName { get; set; } = string.Empty;

    [DataMember(Name = "isDebugging", Order = 5)]
    public bool IsDebugging { get; set; }

    [DataMember(Name = "debuggerMode", Order = 6)]
    public string DebuggerMode { get; set; } = "design";

    [DataMember(Name = "lastBreakReason", Order = 7, EmitDefaultValue = false)]
    public string? LastBreakReason { get; set; }

    [DataMember(Name = "topFrame", Order = 8, EmitDefaultValue = false)]
    public StackFrameInfo? TopFrame { get; set; }

    [DataMember(Name = "currentProcessId", Order = 9, EmitDefaultValue = false)]
    public int? CurrentProcessId { get; set; }

    [DataMember(Name = "currentThreadId", Order = 10, EmitDefaultValue = false)]
    public int? CurrentThreadId { get; set; }

    [DataMember(Name = "startedAt", Order = 11)]
    public string StartedAt { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 12, EmitDefaultValue = false)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetThreadsRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class ThreadInfo
{
    [DataMember(Name = "id", Order = 1)]
    public int Id { get; set; }

    [DataMember(Name = "name", Order = 2)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "isAlive", Order = 3)]
    public bool IsAlive { get; set; }

    [DataMember(Name = "isCurrent", Order = 4)]
    public bool IsCurrent { get; set; }

    [DataMember(Name = "suspendedCount", Order = 5)]
    public int SuspendedCount { get; set; }

    [DataMember(Name = "priority", Order = 6, EmitDefaultValue = false)]
    public string? Priority { get; set; }

    [DataMember(Name = "topFrame", Order = 7, EmitDefaultValue = false)]
    public StackFrameInfo? TopFrame { get; set; }

    [DataMember(Name = "isFrozen", Order = 8)]
    public bool IsFrozen { get; set; }
}

[DataContract]
public sealed class DebuggerGetThreadsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "currentThreadId", Order = 2, EmitDefaultValue = false)]
    public int? CurrentThreadId { get; set; }

    [DataMember(Name = "totalCount", Order = 3)]
    public int TotalCount { get; set; }

    [DataMember(Name = "threads", Order = 4)]
    public List<ThreadInfo> Threads { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetExceptionInfoRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerGetExceptionInfoResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "hasException", Order = 2)]
    public bool HasException { get; set; }

    [DataMember(Name = "exceptionType", Order = 3, EmitDefaultValue = false)]
    public string? ExceptionType { get; set; }

    [DataMember(Name = "message", Order = 4, EmitDefaultValue = false)]
    public string? Message { get; set; }

    [DataMember(Name = "hresult", Order = 5, EmitDefaultValue = false)]
    public string? HResult { get; set; }

    [DataMember(Name = "source", Order = 6, EmitDefaultValue = false)]
    public string? Source { get; set; }

    [DataMember(Name = "stackTrace", Order = 7, EmitDefaultValue = false)]
    public string? StackTrace { get; set; }

    [DataMember(Name = "innerException", Order = 8, EmitDefaultValue = false)]
    public string? InnerException { get; set; }

    [DataMember(Name = "rawDetails", Order = 9, EmitDefaultValue = false)]
    public string? RawDetails { get; set; }

    [DataMember(Name = "assertionFailed", Order = 10, EmitDefaultValue = false)]
    public bool? AssertionFailed { get; set; }

    [DataMember(Name = "assertionExpression", Order = 11, EmitDefaultValue = false)]
    public string? AssertionExpression { get; set; }

    [DataMember(Name = "assertionFile", Order = 12, EmitDefaultValue = false)]
    public string? AssertionFile { get; set; }

    [DataMember(Name = "assertionLine", Order = 13, EmitDefaultValue = false)]
    public int? AssertionLine { get; set; }

    [DataMember(Name = "exceptionCode", Order = 14, EmitDefaultValue = false)]
    public string? ExceptionCode { get; set; }

    [DataMember(Name = "exceptionAddress", Order = 15, EmitDefaultValue = false)]
    public string? ExceptionAddress { get; set; }

    [DataMember(Name = "faultingThreadId", Order = 16, EmitDefaultValue = false)]
    public int? FaultingThreadId { get; set; }

    [DataMember(Name = "accessOperation", Order = 17, EmitDefaultValue = false)]
    public string? AccessOperation { get; set; }

    [DataMember(Name = "faultingAddress", Order = 18, EmitDefaultValue = false)]
    public string? FaultingAddress { get; set; }
}

[DataContract]
public sealed class ProcessInfo
{
    [DataMember(Name = "processId", Order = 1)]
    public int ProcessId { get; set; }

    [DataMember(Name = "name", Order = 2)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "userName", Order = 3, EmitDefaultValue = false)]
    public string? UserName { get; set; }

    [DataMember(Name = "isBeingDebugged", Order = 4)]
    public bool IsBeingDebugged { get; set; }

    [DataMember(Name = "transportQualifier", Order = 5, EmitDefaultValue = false)]
    public string? TransportQualifier { get; set; }
}

[DataContract]
public sealed class DebuggerGetProcessesRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "processName", Order = 2, EmitDefaultValue = false)]
    public string? ProcessName { get; set; }

    [DataMember(Name = "processId", Order = 3, EmitDefaultValue = false)]
    public int? ProcessId { get; set; }

    [DataMember(Name = "onlyDebugged", Order = 4, EmitDefaultValue = false)]
    public bool OnlyDebugged { get; set; }

    [DataMember(Name = "maxCount", Order = 5, EmitDefaultValue = false)]
    public int? MaxCount { get; set; }
}

[DataContract]
public sealed class DebuggerGetProcessesResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "totalCount", Order = 2)]
    public int TotalCount { get; set; }

    [DataMember(Name = "returnedCount", Order = 3)]
    public int ReturnedCount { get; set; }

    [DataMember(Name = "processes", Order = 4)]
    public List<ProcessInfo> Processes { get; set; } = new();
}

[DataContract]
public sealed class DebuggerAttachRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "processId", Order = 2, EmitDefaultValue = false)]
    public int? ProcessId { get; set; }

    [DataMember(Name = "processName", Order = 3, EmitDefaultValue = false)]
    public string? ProcessName { get; set; }

    [DataMember(Name = "waitForBreak", Order = 4, EmitDefaultValue = false)]
    public bool WaitForBreak { get; set; }

    [DataMember(Name = "breakTimeoutMs", Order = 5, EmitDefaultValue = false)]
    public int? BreakTimeoutMs { get; set; }

    [DataMember(Name = "engines", Order = 6, EmitDefaultValue = false)]
    public List<string>? Engines { get; set; }
}

[DataContract]
public sealed class DebuggerAttachResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "processId", Order = 2)]
    public int ProcessId { get; set; }

    [DataMember(Name = "processName", Order = 3)]
    public string ProcessName { get; set; } = string.Empty;

    [DataMember(Name = "currentMode", Order = 4)]
    public string CurrentMode { get; set; } = string.Empty;

    [DataMember(Name = "isDebugging", Order = 5)]
    public bool IsDebugging { get; set; }

    [DataMember(Name = "lastBreakReason", Order = 6, EmitDefaultValue = false)]
    public string? LastBreakReason { get; set; }

    [DataMember(Name = "topFrame", Order = 7, EmitDefaultValue = false)]
    public StackFrameInfo? TopFrame { get; set; }

    [DataMember(Name = "warnings", Order = 8, EmitDefaultValue = false)]
    public List<BridgeWarning> Warnings { get; set; } = new();

    [DataMember(Name = "attachedEngines", Order = 9, EmitDefaultValue = false)]
    public List<string> AttachedEngines { get; set; } = new();
}

[DataContract]
public sealed class DebuggerDetachRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "processId", Order = 2, EmitDefaultValue = false)]
    public int? ProcessId { get; set; }
}

[DataContract]
public sealed class DebuggerDetachResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "detachedProcessId", Order = 2, EmitDefaultValue = false)]
    public int? DetachedProcessId { get; set; }

    [DataMember(Name = "currentMode", Order = 3)]
    public string CurrentMode { get; set; } = string.Empty;

    [DataMember(Name = "isDebugging", Order = 4)]
    public bool IsDebugging { get; set; }
}

[DataContract]
public sealed class ModuleInfo
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "path", Order = 2, EmitDefaultValue = false)]
    public string? Path { get; set; }

    [DataMember(Name = "order", Order = 3)]
    public uint Order { get; set; }

    [DataMember(Name = "version", Order = 4, EmitDefaultValue = false)]
    public string? Version { get; set; }

    [DataMember(Name = "loadAddress", Order = 5, EmitDefaultValue = false)]
    public string? LoadAddress { get; set; }

    [DataMember(Name = "endAddress", Order = 6, EmitDefaultValue = false)]
    public string? EndAddress { get; set; }

    [DataMember(Name = "symbolFile", Order = 7, EmitDefaultValue = false)]
    public string? SymbolFile { get; set; }

    [DataMember(Name = "symbolsLoaded", Order = 8)]
    public bool SymbolsLoaded { get; set; }

    [DataMember(Name = "optimized", Order = 9)]
    public bool Optimized { get; set; }

    [DataMember(Name = "userCode", Order = 10)]
    public bool UserCode { get; set; }

    [DataMember(Name = "is64Bit", Order = 11)]
    public bool Is64Bit { get; set; }

    [DataMember(Name = "peTimeDateStamp", Order = 12, EmitDefaultValue = false)]
    public uint? PeTimeDateStamp { get; set; }

    [DataMember(Name = "peTimestampUtc", Order = 13, EmitDefaultValue = false)]
    public string? PeTimestampUtc { get; set; }

    [DataMember(Name = "pdbGuid", Order = 14, EmitDefaultValue = false)]
    public string? PdbGuid { get; set; }

    [DataMember(Name = "pdbAge", Order = 15, EmitDefaultValue = false)]
    public int? PdbAge { get; set; }

    [DataMember(Name = "pdbName", Order = 16, EmitDefaultValue = false)]
    public string? PdbName { get; set; }

    [DataMember(Name = "symbolStatus", Order = 17, EmitDefaultValue = false)]
    public string? SymbolStatus { get; set; }

    [DataMember(Name = "symbolStatusDetail", Order = 18, EmitDefaultValue = false)]
    public string? SymbolStatusDetail { get; set; }
}

[DataContract]
public sealed class DebuggerGetModulesRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "processId", Order = 2, EmitDefaultValue = false)]
    public int? ProcessId { get; set; }

    [DataMember(Name = "nameFilter", Order = 3, EmitDefaultValue = false)]
    public string? NameFilter { get; set; }

    [DataMember(Name = "userCodeOnly", Order = 4, EmitDefaultValue = false)]
    public bool UserCodeOnly { get; set; }

    [DataMember(Name = "maxCount", Order = 5, EmitDefaultValue = false)]
    public int? MaxCount { get; set; }

    [DataMember(Name = "compact", Order = 6, EmitDefaultValue = false)]
    public bool? Compact { get; set; }
}

[DataContract]
public sealed class DebuggerGetModulesResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "processId", Order = 2)]
    public int ProcessId { get; set; }

    [DataMember(Name = "processName", Order = 3, EmitDefaultValue = false)]
    public string? ProcessName { get; set; }

    [DataMember(Name = "totalCount", Order = 4)]
    public int TotalCount { get; set; }

    [DataMember(Name = "returnedCount", Order = 5)]
    public int ReturnedCount { get; set; }

    [DataMember(Name = "modules", Order = 6)]
    public List<ModuleInfo> Modules { get; set; } = new();
}

[DataContract]
public sealed class GetActiveDocumentRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class GetActiveDocumentResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "hasActiveDocument", Order = 2)]
    public bool HasActiveDocument { get; set; }

    [DataMember(Name = "filePath", Order = 3, EmitDefaultValue = false)]
    public string? FilePath { get; set; }

    [DataMember(Name = "fileName", Order = 4, EmitDefaultValue = false)]
    public string? FileName { get; set; }

    [DataMember(Name = "isDirty", Order = 5)]
    public bool IsDirty { get; set; }

    [DataMember(Name = "isReadOnly", Order = 6)]
    public bool IsReadOnly { get; set; }

    [DataMember(Name = "language", Order = 7, EmitDefaultValue = false)]
    public string? Language { get; set; }

    [DataMember(Name = "cursorLine", Order = 8, EmitDefaultValue = false)]
    public int? CursorLine { get; set; }

    [DataMember(Name = "cursorColumn", Order = 9, EmitDefaultValue = false)]
    public int? CursorColumn { get; set; }

    [DataMember(Name = "lineCount", Order = 10, EmitDefaultValue = false)]
    public int? LineCount { get; set; }

    [DataMember(Name = "hasSelection", Order = 11)]
    public bool HasSelection { get; set; }

    [DataMember(Name = "selectionStartLine", Order = 12, EmitDefaultValue = false)]
    public int? SelectionStartLine { get; set; }

    [DataMember(Name = "selectionStartColumn", Order = 13, EmitDefaultValue = false)]
    public int? SelectionStartColumn { get; set; }

    [DataMember(Name = "selectionEndLine", Order = 14, EmitDefaultValue = false)]
    public int? SelectionEndLine { get; set; }

    [DataMember(Name = "selectionEndColumn", Order = 15, EmitDefaultValue = false)]
    public int? SelectionEndColumn { get; set; }

    [DataMember(Name = "selectedText", Order = 16, EmitDefaultValue = false)]
    public string? SelectedText { get; set; }
}

[DataContract]
public sealed class NavigateToRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "filePath", Order = 2)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "line", Order = 3, EmitDefaultValue = false)]
    public int? Line { get; set; }

    [DataMember(Name = "column", Order = 4, EmitDefaultValue = false)]
    public int? Column { get; set; }

    [DataMember(Name = "preview", Order = 5, EmitDefaultValue = false)]
    public bool Preview { get; set; }
}

[DataContract]
public sealed class NavigateToResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 2)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "line", Order = 3)]
    public int Line { get; set; } = 1;

    [DataMember(Name = "column", Order = 4)]
    public int Column { get; set; } = 1;

    [DataMember(Name = "success", Order = 5)]
    public bool Success { get; set; }
}

[DataContract]
public sealed class SolutionConfigurationInfo
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "platformName", Order = 2)]
    public string PlatformName { get; set; } = string.Empty;

    [DataMember(Name = "fullName", Order = 3)]
    public string FullName { get; set; } = string.Empty;

    [DataMember(Name = "isActive", Order = 4)]
    public bool IsActive { get; set; }
}

[DataContract]
public sealed class GetSolutionConfigurationsRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class GetSolutionConfigurationsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "solutionName", Order = 2)]
    public string SolutionName { get; set; } = string.Empty;

    [DataMember(Name = "solutionPath", Order = 3)]
    public string SolutionPath { get; set; } = string.Empty;

    [DataMember(Name = "activeConfigurationName", Order = 4)]
    public string ActiveConfigurationName { get; set; } = string.Empty;

    [DataMember(Name = "activePlatformName", Order = 5)]
    public string ActivePlatformName { get; set; } = string.Empty;

    [DataMember(Name = "configurations", Order = 6)]
    public List<SolutionConfigurationInfo> Configurations { get; set; } = new();
}

[DataContract]
public sealed class DebuggerThreadControlRequest
{
    [DataMember(Name = "threadId", Order = 1)]
    public int ThreadId { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerThreadControlResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "threadId", Order = 2)]
    public int ThreadId { get; set; }

    [DataMember(Name = "action", Order = 3)]
    public string Action { get; set; } = string.Empty;

    [DataMember(Name = "isFrozen", Order = 4)]
    public bool IsFrozen { get; set; }

    [DataMember(Name = "suspendedCount", Order = 5)]
    public int SuspendedCount { get; set; }

    [DataMember(Name = "success", Order = 6)]
    public bool Success { get; set; }
}

[DataContract]
public sealed class DebuggerSetNextStatementRequest
{
    [DataMember(Name = "filePath", Order = 1, EmitDefaultValue = false)]
    public string? FilePath { get; set; }

    [DataMember(Name = "line", Order = 2, EmitDefaultValue = false)]
    public int Line { get; set; }

    [DataMember(Name = "column", Order = 3, EmitDefaultValue = false)]
    public int? Column { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 4, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerSetNextStatementResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "filePath", Order = 2)]
    public string FilePath { get; set; } = string.Empty;

    [DataMember(Name = "line", Order = 3)]
    public int Line { get; set; }

    [DataMember(Name = "column", Order = 4)]
    public int Column { get; set; }

    [DataMember(Name = "success", Order = 5)]
    public bool Success { get; set; }

    [DataMember(Name = "topFrame", Order = 6, EmitDefaultValue = false)]
    public StackFrameInfo? TopFrame { get; set; }
}

[DataContract]
public sealed class DebuggerListBreakpointsRequest
{
    [DataMember(Name = "filePath", Order = 1, EmitDefaultValue = false)]
    public string? FilePath { get; set; }

    [DataMember(Name = "enabledOnly", Order = 2)]
    public bool EnabledOnly { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 3, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerListBreakpointsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "totalCount", Order = 2)]
    public int TotalCount { get; set; }

    [DataMember(Name = "breakpoints", Order = 3)]
    public List<BreakpointInfo> Breakpoints { get; set; } = new();
}

[DataContract]
public sealed class DebuggerClearBreakpointsRequest
{
    [DataMember(Name = "clearAll", Order = 1)]
    public bool ClearAll { get; set; }

    [DataMember(Name = "filePath", Order = 2, EmitDefaultValue = false)]
    public string? FilePath { get; set; }

    [DataMember(Name = "line", Order = 3, EmitDefaultValue = false)]
    public int? Line { get; set; }

    [DataMember(Name = "breakpointId", Order = 4, EmitDefaultValue = false)]
    public string? BreakpointId { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 5, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "sessionOnly", Order = 6, EmitDefaultValue = false)]
    public bool? SessionOnly { get; set; }
}

[DataContract]
public sealed class DebuggerClearBreakpointsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "clearedCount", Order = 2)]
    public int ClearedCount { get; set; }

    [DataMember(Name = "remainingCount", Order = 3)]
    public int RemainingCount { get; set; }

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerToggleBreakpointRequest
{
    [DataMember(Name = "breakpointId", Order = 1, EmitDefaultValue = false)]
    public string? BreakpointId { get; set; }

    [DataMember(Name = "filePath", Order = 2, EmitDefaultValue = false)]
    public string? FilePath { get; set; }

    [DataMember(Name = "line", Order = 3, EmitDefaultValue = false)]
    public int? Line { get; set; }

    [DataMember(Name = "enabled", Order = 4, EmitDefaultValue = false)]
    public bool? Enabled { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 5, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerToggleBreakpointResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "matchedCount", Order = 2)]
    public int MatchedCount { get; set; }

    [DataMember(Name = "breakpoints", Order = 3)]
    public List<BreakpointInfo> Breakpoints { get; set; } = new();

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class SetSolutionConfigurationRequest
{
    [DataMember(Name = "configuration", Order = 1)]
    public string Configuration { get; set; } = string.Empty;

    [DataMember(Name = "platform", Order = 2, EmitDefaultValue = false)]
    public string? Platform { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 3, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class SetSolutionConfigurationResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "success", Order = 2)]
    public bool Success { get; set; }

    [DataMember(Name = "previousConfiguration", Order = 3)]
    public string PreviousConfiguration { get; set; } = string.Empty;

    [DataMember(Name = "previousPlatform", Order = 4)]
    public string PreviousPlatform { get; set; } = string.Empty;

    [DataMember(Name = "activeConfiguration", Order = 5)]
    public string ActiveConfiguration { get; set; } = string.Empty;

    [DataMember(Name = "activePlatform", Order = 6)]
    public string ActivePlatform { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class OutputPaneInfo
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "guid", Order = 2)]
    public string Guid { get; set; } = string.Empty;

    [DataMember(Name = "isBuiltIn", Order = 3)]
    public bool IsBuiltIn { get; set; }
}

[DataContract]
public sealed class GetOutputPanesRequest
{
    [DataMember(Name = "vsInstanceId", Order = 1, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class GetOutputPanesResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "panes", Order = 2)]
    public List<OutputPaneInfo> Panes { get; set; } = new();

    [DataMember(Name = "totalCount", Order = 3)]
    public int TotalCount { get; set; }

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class SolutionProcessInfo
{
    [DataMember(Name = "processId", Order = 1)]
    public int ProcessId { get; set; }

    [DataMember(Name = "processName", Order = 2)]
    public string ProcessName { get; set; } = string.Empty;

    [DataMember(Name = "projectName", Order = 3)]
    public string ProjectName { get; set; } = string.Empty;

    [DataMember(Name = "projectFilePath", Order = 4, EmitDefaultValue = false)]
    public string? ProjectFilePath { get; set; }

    [DataMember(Name = "isStartupProject", Order = 5)]
    public bool IsStartupProject { get; set; }

    [DataMember(Name = "isBeingDebugged", Order = 6)]
    public bool IsBeingDebugged { get; set; }

    [DataMember(Name = "userName", Order = 7, EmitDefaultValue = false)]
    public string? UserName { get; set; }
}

[DataContract]
public sealed class DebuggerFindSolutionProcessesRequest
{
    [DataMember(Name = "startupOnly", Order = 1, EmitDefaultValue = false)]
    public bool StartupOnly { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerFindSolutionProcessesResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "processes", Order = 2)]
    public List<SolutionProcessInfo> Processes { get; set; } = new();

    [DataMember(Name = "totalCount", Order = 3)]
    public int TotalCount { get; set; }

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerAutoAttachRequest
{
    [DataMember(Name = "startupOnly", Order = 1, EmitDefaultValue = false)]
    public bool StartupOnly { get; set; }

    [DataMember(Name = "processNames", Order = 2, EmitDefaultValue = false)]
    public List<string>? ProcessNames { get; set; }

    [DataMember(Name = "engines", Order = 3, EmitDefaultValue = false)]
    public List<string>? Engines { get; set; }

    [DataMember(Name = "waitForBreak", Order = 4, EmitDefaultValue = false)]
    public bool WaitForBreak { get; set; }

    [DataMember(Name = "breakTimeoutMs", Order = 5, EmitDefaultValue = false)]
    public int? BreakTimeoutMs { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 6, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerAutoAttachResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "attachedCount", Order = 2)]
    public int AttachedCount { get; set; }

    [DataMember(Name = "processes", Order = 3)]
    public List<DebuggerAttachResponse> Processes { get; set; } = new();

    [DataMember(Name = "warnings", Order = 4)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetSnapshotRequest
{
    [DataMember(Name = "includeCallStack", Order = 1, EmitDefaultValue = false)]
    public bool IncludeCallStack { get; set; } = true;

    [DataMember(Name = "maxFrames", Order = 2, EmitDefaultValue = false)]
    public int? MaxFrames { get; set; }

    [DataMember(Name = "includeLocals", Order = 3, EmitDefaultValue = false)]
    public bool IncludeLocals { get; set; } = true;

    [DataMember(Name = "maxLocals", Order = 4, EmitDefaultValue = false)]
    public int? MaxLocals { get; set; }

    [DataMember(Name = "includeRecentLogs", Order = 5, EmitDefaultValue = false)]
    public bool IncludeRecentLogs { get; set; } = true;

    [DataMember(Name = "recentLogLines", Order = 6, EmitDefaultValue = false)]
    public int? RecentLogLines { get; set; }

    [DataMember(Name = "logSource", Order = 7, EmitDefaultValue = false)]
    public string? LogSource { get; set; }

    [DataMember(Name = "includeExceptionInfo", Order = 8, EmitDefaultValue = false)]
    public bool IncludeExceptionInfo { get; set; } = true;

    [DataMember(Name = "includeThreads", Order = 9, EmitDefaultValue = false)]
    public bool IncludeThreads { get; set; } = false;

    [DataMember(Name = "maxThreads", Order = 10, EmitDefaultValue = false)]
    public int? MaxThreads { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 11, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerGetSnapshotResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "mode", Order = 2)]
    public string Mode { get; set; } = string.Empty;

    [DataMember(Name = "isDebugging", Order = 3)]
    public bool IsDebugging { get; set; }

    [DataMember(Name = "currentProcessId", Order = 4, EmitDefaultValue = false)]
    public int? CurrentProcessId { get; set; }

    [DataMember(Name = "currentProcessName", Order = 5, EmitDefaultValue = false)]
    public string? CurrentProcessName { get; set; }

    [DataMember(Name = "currentThreadId", Order = 6, EmitDefaultValue = false)]
    public int? CurrentThreadId { get; set; }

    [DataMember(Name = "currentThreadName", Order = 7, EmitDefaultValue = false)]
    public string? CurrentThreadName { get; set; }

    [DataMember(Name = "lastBreakReason", Order = 8, EmitDefaultValue = false)]
    public string? LastBreakReason { get; set; }

    [DataMember(Name = "topFrame", Order = 9, EmitDefaultValue = false)]
    public StackFrameInfo? TopFrame { get; set; }

    [DataMember(Name = "callStack", Order = 10, EmitDefaultValue = false)]
    public List<StackFrameInfo> CallStack { get; set; } = new();

    [DataMember(Name = "locals", Order = 11, EmitDefaultValue = false)]
    public List<DebuggerVariableInfo> Locals { get; set; } = new();

    [DataMember(Name = "recentLogs", Order = 12, EmitDefaultValue = false)]
    public string? RecentLogs { get; set; }

    [DataMember(Name = "logSource", Order = 13, EmitDefaultValue = false)]
    public string? LogSource { get; set; }

    [DataMember(Name = "exceptionInfo", Order = 14, EmitDefaultValue = false)]
    public DebuggerGetExceptionInfoResponse? ExceptionInfo { get; set; }

    [DataMember(Name = "totalThreadCount", Order = 15, EmitDefaultValue = false)]
    public int? TotalThreadCount { get; set; }

    [DataMember(Name = "threads", Order = 16, EmitDefaultValue = false)]
    public List<ThreadInfo>? Threads { get; set; }

    [DataMember(Name = "warnings", Order = 17)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerReadMemoryRequest
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "byteCount", Order = 2, EmitDefaultValue = false)]
    public int ByteCount { get; set; } = 64;

    [DataMember(Name = "vsInstanceId", Order = 3, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "displayFormat", Order = 4, EmitDefaultValue = false)]
    public string? DisplayFormat { get; set; }
}

[DataContract]
public sealed class MemoryPointerEntry
{
    [DataMember(Name = "offset", Order = 1)]
    public string Offset { get; set; } = string.Empty;

    [DataMember(Name = "address", Order = 2)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "valueHex", Order = 3)]
    public string ValueHex { get; set; } = string.Empty;

    [DataMember(Name = "resolvedSymbol", Order = 4, EmitDefaultValue = false)]
    public string? ResolvedSymbol { get; set; }
}

[DataContract]
public sealed class MemoryUtf16StringEntry
{
    [DataMember(Name = "offset", Order = 1)]
    public string Offset { get; set; } = string.Empty;

    [DataMember(Name = "address", Order = 2)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "length", Order = 3)]
    public int Length { get; set; }

    [DataMember(Name = "text", Order = 4)]
    public string Text { get; set; } = string.Empty;
}

[DataContract]
public sealed class DebuggerReadMemoryResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "processId", Order = 2)]
    public int ProcessId { get; set; }

    [DataMember(Name = "resolvedAddress", Order = 3)]
    public string ResolvedAddress { get; set; } = string.Empty;

    [DataMember(Name = "byteCount", Order = 4)]
    public int ByteCount { get; set; }

    [DataMember(Name = "hexBytes", Order = 5, EmitDefaultValue = false)]
    public string HexBytes { get; set; } = string.Empty;

    [DataMember(Name = "hexDump", Order = 6, EmitDefaultValue = false)]
    public string HexDump { get; set; } = string.Empty;

    [DataMember(Name = "asciiRepresentation", Order = 7, EmitDefaultValue = false)]
    public string AsciiRepresentation { get; set; } = string.Empty;

    [DataMember(Name = "base64Data", Order = 8, EmitDefaultValue = false)]
    public string Base64Data { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 9)]
    public List<BridgeWarning> Warnings { get; set; } = new();

    [DataMember(Name = "utf16Preview", Order = 10, EmitDefaultValue = false)]
    public string? Utf16Preview { get; set; }

    [DataMember(Name = "readSource", Order = 11, EmitDefaultValue = false)]
    public string? ReadSource { get; set; }

    [DataMember(Name = "pointers", Order = 12, EmitDefaultValue = false)]
    public List<MemoryPointerEntry>? Pointers { get; set; }

    [DataMember(Name = "pointersFormattedText", Order = 13, EmitDefaultValue = false)]
    public string? PointersFormattedText { get; set; }

    [DataMember(Name = "utf16Strings", Order = 14, EmitDefaultValue = false)]
    public List<MemoryUtf16StringEntry>? Utf16Strings { get; set; }

    [DataMember(Name = "utf16FormattedText", Order = 15, EmitDefaultValue = false)]
    public string? Utf16FormattedText { get; set; }

    [DataMember(Name = "truncated", Order = 16, EmitDefaultValue = false)]
    public bool Truncated { get; set; }
}

[DataContract]
public sealed class ReportMcpIssueRequest
{
    [DataMember(Name = "targetTool", Order = 1)]
    public string TargetTool { get; set; } = string.Empty;

    [DataMember(Name = "issueType", Order = 2)]
    public string IssueType { get; set; } = string.Empty;

    [DataMember(Name = "agentSummary", Order = 3)]
    public string AgentSummary { get; set; } = string.Empty;

    [DataMember(Name = "suggestedImprovement", Order = 4, EmitDefaultValue = false)]
    public string? SuggestedImprovement { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 5, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class ReportMcpIssueResponse
{
    [DataMember(Name = "status", Order = 1)]
    public string Status { get; set; } = "ready_for_user_submission";

    [DataMember(Name = "reportId", Order = 2)]
    public string ReportId { get; set; } = string.Empty;

    [DataMember(Name = "githubIssueUrl", Order = 3, EmitDefaultValue = false)]
    public string? GithubIssueUrl { get; set; }

    [DataMember(Name = "localReportPath", Order = 4, EmitDefaultValue = false)]
    public string? LocalReportPath { get; set; }

    [DataMember(Name = "instructionsForAgent", Order = 5, EmitDefaultValue = false)]
    public string? InstructionsForAgent { get; set; }

    [DataMember(Name = "environmentSummary", Order = 6, EmitDefaultValue = false)]
    public Dictionary<string, string> EnvironmentSummary { get; set; } = new();

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetDisassemblyRequest
{
    [DataMember(Name = "address", Order = 1, EmitDefaultValue = false)]
    public string? Address { get; set; }

    [DataMember(Name = "frameIndex", Order = 2, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }

    [DataMember(Name = "instructionCount", Order = 3, EmitDefaultValue = false)]
    public int? InstructionCount { get; set; }

    [DataMember(Name = "instructionsBefore", Order = 4, EmitDefaultValue = false)]
    public int? InstructionsBefore { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 5, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "threadId", Order = 6, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }
}

[DataContract]
public sealed class DisassemblyInstruction
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "bytes", Order = 2, EmitDefaultValue = false)]
    public string? Bytes { get; set; }

    [DataMember(Name = "instruction", Order = 3)]
    public string Instruction { get; set; } = string.Empty;

    [DataMember(Name = "symbol", Order = 4, EmitDefaultValue = false)]
    public string? Symbol { get; set; }

    [DataMember(Name = "sourceFile", Order = 5, EmitDefaultValue = false)]
    public string? SourceFile { get; set; }

    [DataMember(Name = "sourceLine", Order = 6, EmitDefaultValue = false)]
    public int? SourceLine { get; set; }

    [DataMember(Name = "isCurrentInstruction", Order = 7)]
    public bool IsCurrentInstruction { get; set; }
}

[DataContract]
public sealed class DebuggerGetDisassemblyResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "targetAddress", Order = 2)]
    public string TargetAddress { get; set; } = string.Empty;

    [DataMember(Name = "frameIndex", Order = 3, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }

    [DataMember(Name = "moduleName", Order = 4, EmitDefaultValue = false)]
    public string? ModuleName { get; set; }

    [DataMember(Name = "modulePath", Order = 5, EmitDefaultValue = false)]
    public string? ModulePath { get; set; }

    [DataMember(Name = "functionName", Order = 6, EmitDefaultValue = false)]
    public string? FunctionName { get; set; }

    [DataMember(Name = "instructions", Order = 7)]
    public List<DisassemblyInstruction> Instructions { get; set; } = new();

    [DataMember(Name = "formattedText", Order = 8)]
    public string FormattedText { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 9)]
    public List<BridgeWarning> Warnings { get; set; } = new();

    [DataMember(Name = "readSource", Order = 10, EmitDefaultValue = false)]
    public string? ReadSource { get; set; }
}

[DataContract]
public sealed class DebuggerLoadSymbolsRequest
{
    [DataMember(Name = "symbolPath", Order = 1)]
    public string SymbolPath { get; set; } = string.Empty;

    [DataMember(Name = "moduleName", Order = 2, EmitDefaultValue = false)]
    public string? ModuleName { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 3, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerLoadSymbolsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "addedSymbolPaths", Order = 2)]
    public List<string> AddedSymbolPaths { get; set; } = new();

    [DataMember(Name = "allSymbolPaths", Order = 3)]
    public List<string> AllSymbolPaths { get; set; } = new();

    [DataMember(Name = "loadedModulesCount", Order = 4)]
    public int LoadedModulesCount { get; set; }

    [DataMember(Name = "modules", Order = 5)]
    public List<ModuleInfo> Modules { get; set; } = new();

    [DataMember(Name = "warnings", Order = 6)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetRegistersRequest
{
    [DataMember(Name = "threadId", Order = 1, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "frameIndex", Order = 3, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }
}

[DataContract]
public sealed class RegisterValueInfo
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "valueHex", Order = 2)]
    public string ValueHex { get; set; } = string.Empty;

    [DataMember(Name = "value64", Order = 3)]
    public ulong Value64 { get; set; }
}

[DataContract]
public sealed class DebuggerGetRegistersResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "threadId", Order = 2)]
    public int ThreadId { get; set; }

    [DataMember(Name = "architecture", Order = 3)]
    public string Architecture { get; set; } = "x64";

    [DataMember(Name = "registers", Order = 4)]
    public Dictionary<string, string> Registers { get; set; } = new();

    [DataMember(Name = "detailedRegisters", Order = 5)]
    public List<RegisterValueInfo> DetailedRegisters { get; set; } = new();

    [DataMember(Name = "instructionPointer", Order = 6)]
    public string InstructionPointer { get; set; } = string.Empty;

    [DataMember(Name = "stackPointer", Order = 7)]
    public string StackPointer { get; set; } = string.Empty;

    [DataMember(Name = "framePointer", Order = 8, EmitDefaultValue = false)]
    public string? FramePointer { get; set; }

    [DataMember(Name = "flagsHex", Order = 9)]
    public string FlagsHex { get; set; } = string.Empty;

    [DataMember(Name = "flagBits", Order = 10, EmitDefaultValue = false)]
    public Dictionary<string, bool> FlagBits { get; set; } = new();

    [DataMember(Name = "warnings", Order = 11)]
    public List<BridgeWarning> Warnings { get; set; } = new();

    [DataMember(Name = "frameIndex", Order = 12, EmitDefaultValue = false)]
    public int? FrameIndex { get; set; }
}

[DataContract]
public sealed class DebuggerResolveSymbolRequest
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerResolveSymbolResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "address", Order = 2)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "module", Order = 3, EmitDefaultValue = false)]
    public string? Module { get; set; }

    [DataMember(Name = "modulePath", Order = 4, EmitDefaultValue = false)]
    public string? ModulePath { get; set; }

    [DataMember(Name = "moduleBase", Order = 5, EmitDefaultValue = false)]
    public string? ModuleBase { get; set; }

    [DataMember(Name = "offset", Order = 6, EmitDefaultValue = false)]
    public string? Offset { get; set; }

    [DataMember(Name = "nearestExportSymbol", Order = 7, EmitDefaultValue = false)]
    public string? NearestExportSymbol { get; set; }

    [DataMember(Name = "mangledExportSymbol", Order = 8, EmitDefaultValue = false)]
    public string? MangledExportSymbol { get; set; }

    [DataMember(Name = "symbolOffset", Order = 9, EmitDefaultValue = false)]
    public string? SymbolOffset { get; set; }

    [DataMember(Name = "formattedSymbol", Order = 10, EmitDefaultValue = false)]
    public string? FormattedSymbol { get; set; }

    [DataMember(Name = "source", Order = 11, EmitDefaultValue = false)]
    public string? Source { get; set; }

    [DataMember(Name = "warnings", Order = 12)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerSearchSymbolsRequest
{
    [DataMember(Name = "pattern", Order = 1)]
    public string Pattern { get; set; } = string.Empty;

    [DataMember(Name = "moduleFilter", Order = 2, EmitDefaultValue = false)]
    public string? ModuleFilter { get; set; }

    [DataMember(Name = "symbolKind", Order = 3, EmitDefaultValue = false)]
    public string? SymbolKind { get; set; }

    [DataMember(Name = "maxResults", Order = 4, EmitDefaultValue = false)]
    public int? MaxResults { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 5, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerSearchSymbolsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "pattern", Order = 2)]
    public string Pattern { get; set; } = string.Empty;

    [DataMember(Name = "matches", Order = 3)]
    public List<SymbolSearchMatch> Matches { get; set; } = new();

    [DataMember(Name = "modulesSearched", Order = 4)]
    public int ModulesSearched { get; set; }

    [DataMember(Name = "modulesWithSymbols", Order = 5)]
    public int ModulesWithSymbols { get; set; }

    [DataMember(Name = "truncated", Order = 6)]
    public bool Truncated { get; set; }

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetCrashSummaryRequest
{
    [DataMember(Name = "dumpPath", Order = 1, EmitDefaultValue = false)]
    public string? DumpPath { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerGetCrashSummaryResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "dumpPath", Order = 2)]
    public string DumpPath { get; set; } = string.Empty;

    [DataMember(Name = "processName", Order = 3, EmitDefaultValue = false)]
    public string? ProcessName { get; set; }

    [DataMember(Name = "faultingThreadId", Order = 4)]
    public int FaultingThreadId { get; set; }

    [DataMember(Name = "exceptionCodeHex", Order = 5)]
    public string ExceptionCodeHex { get; set; } = string.Empty;

    [DataMember(Name = "exceptionName", Order = 6)]
    public string ExceptionName { get; set; } = string.Empty;

    [DataMember(Name = "exceptionAddressHex", Order = 7)]
    public string ExceptionAddressHex { get; set; } = string.Empty;

    [DataMember(Name = "accessOperation", Order = 8, EmitDefaultValue = false)]
    public string? AccessOperation { get; set; }

    [DataMember(Name = "faultingAddressHex", Order = 9, EmitDefaultValue = false)]
    public string? FaultingAddressHex { get; set; }

    [DataMember(Name = "faultingModule", Order = 10, EmitDefaultValue = false)]
    public string? FaultingModule { get; set; }

    [DataMember(Name = "faultingModuleOffsetHex", Order = 11, EmitDefaultValue = false)]
    public string? FaultingModuleOffsetHex { get; set; }

    [DataMember(Name = "formattedSummary", Order = 12)]
    public string FormattedSummary { get; set; } = string.Empty;

    [DataMember(Name = "faultingInstructionDisassembly", Order = 13, EmitDefaultValue = false)]
    public string? FaultingInstructionDisassembly { get; set; }

    [DataMember(Name = "registers", Order = 14, EmitDefaultValue = false)]
    public Dictionary<string, string> Registers { get; set; } = new();

    [DataMember(Name = "warnings", Order = 15)]
    public List<BridgeWarning> Warnings { get; set; } = new();

    [DataMember(Name = "hasException", Order = 16)]
    public bool HasException { get; set; } = true;

    [DataMember(Name = "summaryKind", Order = 17, EmitDefaultValue = false)]
    public string? SummaryKind { get; set; }

    [DataMember(Name = "uiOrBlockingThreads", Order = 18, EmitDefaultValue = false)]
    public List<BlockingThreadSummary>? UiOrBlockingThreads { get; set; }

    [DataMember(Name = "symbolLoadSummary", Order = 19, EmitDefaultValue = false)]
    public ModuleSymbolLoadSummary? SymbolLoadSummary { get; set; }

    [DataMember(Name = "managedExceptions", Order = 20, EmitDefaultValue = false)]
    public List<ManagedExceptionSummary>? ManagedExceptions { get; set; }
}

[DataContract]
public sealed class BlockingThreadSummary
{
    [DataMember(Name = "threadId", Order = 1)]
    public int ThreadId { get; set; }

    [DataMember(Name = "threadName", Order = 2, EmitDefaultValue = false)]
    public string? ThreadName { get; set; }

    [DataMember(Name = "category", Order = 3)]
    public string Category { get; set; } = string.Empty;

    [DataMember(Name = "matchedFrame", Order = 4)]
    public string MatchedFrame { get; set; } = string.Empty;

    [DataMember(Name = "topFrames", Order = 5)]
    public List<string> TopFrames { get; set; } = new();
}

[DataContract]
public sealed class ModuleSymbolLoadSummary
{
    [DataMember(Name = "totalUserModules", Order = 1)]
    public int TotalUserModules { get; set; }

    [DataMember(Name = "loadedUserModules", Order = 2)]
    public int LoadedUserModules { get; set; }

    [DataMember(Name = "missingOrMismatchedUserModules", Order = 3)]
    public int MissingOrMismatchedUserModules { get; set; }

    [DataMember(Name = "missingModules", Order = 4, EmitDefaultValue = false)]
    public List<string>? MissingModules { get; set; }
}

[DataContract]
public sealed class ManagedExceptionSummary
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "typeName", Order = 2)]
    public string TypeName { get; set; } = string.Empty;

    [DataMember(Name = "message", Order = 3, EmitDefaultValue = false)]
    public string? Message { get; set; }

    [DataMember(Name = "hResult", Order = 4, EmitDefaultValue = false)]
    public string? HResult { get; set; }

    [DataMember(Name = "threadId", Order = 5, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }

    [DataMember(Name = "stackTrace", Order = 6, EmitDefaultValue = false)]
    public List<string>? StackTrace { get; set; }
}

[DataContract]
public sealed class ClrDumpExceptionsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "source", Order = 2)]
    public string Source { get; set; } = string.Empty;

    [DataMember(Name = "clrVersion", Order = 3, EmitDefaultValue = false)]
    public string? ClrVersion { get; set; }

    [DataMember(Name = "totalFound", Order = 4)]
    public int TotalFound { get; set; }

    [DataMember(Name = "truncated", Order = 5)]
    public bool Truncated { get; set; }

    [DataMember(Name = "exceptions", Order = 6)]
    public List<ManagedExceptionSummary> Exceptions { get; set; } = new();

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class ClrFieldInfo
{
    [DataMember(Name = "name", Order = 1)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "typeName", Order = 2)]
    public string TypeName { get; set; } = string.Empty;

    [DataMember(Name = "value", Order = 3, EmitDefaultValue = false)]
    public string? Value { get; set; }

    [DataMember(Name = "objectAddress", Order = 4, EmitDefaultValue = false)]
    public string? ObjectAddress { get; set; }
}

[DataContract]
public sealed class ClrDumpObjectResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "source", Order = 2)]
    public string Source { get; set; } = string.Empty;

    [DataMember(Name = "address", Order = 3)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "typeName", Order = 4)]
    public string TypeName { get; set; } = string.Empty;

    [DataMember(Name = "methodTable", Order = 5, EmitDefaultValue = false)]
    public string? MethodTable { get; set; }

    [DataMember(Name = "size", Order = 6)]
    public ulong Size { get; set; }

    [DataMember(Name = "stringValue", Order = 7, EmitDefaultValue = false)]
    public string? StringValue { get; set; }

    [DataMember(Name = "arrayLength", Order = 8, EmitDefaultValue = false)]
    public int? ArrayLength { get; set; }

    [DataMember(Name = "fields", Order = 9)]
    public List<ClrFieldInfo> Fields { get; set; } = new();

    [DataMember(Name = "warnings", Order = 10)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class ClrHeapTypeStat
{
    [DataMember(Name = "typeName", Order = 1)]
    public string TypeName { get; set; } = string.Empty;

    [DataMember(Name = "methodTable", Order = 2)]
    public string MethodTable { get; set; } = string.Empty;

    [DataMember(Name = "count", Order = 3)]
    public long Count { get; set; }

    [DataMember(Name = "totalSize", Order = 4)]
    public ulong TotalSize { get; set; }
}

[DataContract]
public sealed class ClrDumpHeapStatsResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "source", Order = 2)]
    public string Source { get; set; } = string.Empty;

    [DataMember(Name = "clrVersion", Order = 3, EmitDefaultValue = false)]
    public string? ClrVersion { get; set; }

    [DataMember(Name = "totalObjects", Order = 4)]
    public long TotalObjects { get; set; }

    [DataMember(Name = "totalBytes", Order = 5)]
    public ulong TotalBytes { get; set; }

    [DataMember(Name = "types", Order = 6)]
    public List<ClrHeapTypeStat> Types { get; set; } = new();

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class ClrGcHandleEntry
{
    [DataMember(Name = "handleAddress", Order = 1)]
    public string HandleAddress { get; set; } = string.Empty;

    [DataMember(Name = "handleKind", Order = 2)]
    public string HandleKind { get; set; } = string.Empty;

    [DataMember(Name = "objectAddress", Order = 3)]
    public string ObjectAddress { get; set; } = string.Empty;

    [DataMember(Name = "typeName", Order = 4, EmitDefaultValue = false)]
    public string? TypeName { get; set; }
}

[DataContract]
public sealed class ClrGcHandlesResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "source", Order = 2)]
    public string Source { get; set; } = string.Empty;

    [DataMember(Name = "totalMatched", Order = 3)]
    public int TotalMatched { get; set; }

    [DataMember(Name = "truncated", Order = 4)]
    public bool Truncated { get; set; }

    [DataMember(Name = "handles", Order = 5)]
    public List<ClrGcHandleEntry> Handles { get; set; } = new();

    [DataMember(Name = "warnings", Order = 6)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerOpenDumpRequest
{
    [DataMember(Name = "dumpPath", Order = 1)]
    public string DumpPath { get; set; } = string.Empty;

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerOpenDumpResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "dumpPath", Order = 2)]
    public string DumpPath { get; set; } = string.Empty;

    [DataMember(Name = "success", Order = 3)]
    public bool Success { get; set; }

    [DataMember(Name = "message", Order = 4)]
    public string Message { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 5)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class PointerDumpEntry
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "pointerValue", Order = 2)]
    public string PointerValue { get; set; } = string.Empty;

    [DataMember(Name = "pointerValue64", Order = 3)]
    public ulong PointerValue64 { get; set; }

    [DataMember(Name = "resolvedSymbol", Order = 4, EmitDefaultValue = false)]
    public string? ResolvedSymbol { get; set; }

    [DataMember(Name = "moduleName", Order = 5, EmitDefaultValue = false)]
    public string? ModuleName { get; set; }

    [DataMember(Name = "regionTag", Order = 6, EmitDefaultValue = false)]
    public string? RegionTag { get; set; }

    [DataMember(Name = "asciiPreview", Order = 7, EmitDefaultValue = false)]
    public string? AsciiPreview { get; set; }
}

[DataContract]
public sealed class DebuggerDumpPointersRequest
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "count", Order = 2, EmitDefaultValue = false)]
    public int? Count { get; set; }

    [DataMember(Name = "pointerSize", Order = 3, EmitDefaultValue = false)]
    public int? PointerSize { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 4, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerDumpPointersResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "baseAddress", Order = 2)]
    public string BaseAddress { get; set; } = string.Empty;

    [DataMember(Name = "count", Order = 3)]
    public int Count { get; set; }

    [DataMember(Name = "pointerSize", Order = 4)]
    public int PointerSize { get; set; } = 8;

    [DataMember(Name = "pointers", Order = 5)]
    public List<PointerDumpEntry> Pointers { get; set; } = new();

    [DataMember(Name = "formattedText", Order = 6)]
    public string FormattedText { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 7)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerQueryMemoryRequest
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerQueryMemoryResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "address", Order = 2)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "isValid", Order = 3)]
    public bool IsValid { get; set; }

    [DataMember(Name = "state", Order = 4, EmitDefaultValue = false)]
    public string? State { get; set; }

    [DataMember(Name = "protect", Order = 5, EmitDefaultValue = false)]
    public string? Protect { get; set; }

    [DataMember(Name = "type", Order = 6, EmitDefaultValue = false)]
    public string? Type { get; set; }

    [DataMember(Name = "baseAddress", Order = 7, EmitDefaultValue = false)]
    public string? BaseAddress { get; set; }

    [DataMember(Name = "regionSizeHex", Order = 8, EmitDefaultValue = false)]
    public string? RegionSizeHex { get; set; }

    [DataMember(Name = "regionSizeBytes", Order = 9, EmitDefaultValue = false)]
    public ulong? RegionSizeBytes { get; set; }

    [DataMember(Name = "containingModule", Order = 10, EmitDefaultValue = false)]
    public string? ContainingModule { get; set; }

    [DataMember(Name = "moduleOffsetHex", Order = 11, EmitDefaultValue = false)]
    public string? ModuleOffsetHex { get; set; }

    [DataMember(Name = "isStack", Order = 12)]
    public bool IsStack { get; set; }

    [DataMember(Name = "description", Order = 13)]
    public string Description { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 14)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerSwitchThreadRequest
{
    [DataMember(Name = "threadId", Order = 1)]
    public int ThreadId { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 2, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerSwitchThreadResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "previousThreadId", Order = 2)]
    public int PreviousThreadId { get; set; }

    [DataMember(Name = "currentThreadId", Order = 3)]
    public int CurrentThreadId { get; set; }

    [DataMember(Name = "threadName", Order = 4)]
    public string ThreadName { get; set; } = string.Empty;

    [DataMember(Name = "isAlive", Order = 5)]
    public bool IsAlive { get; set; }

    [DataMember(Name = "suspendCount", Order = 6)]
    public int SuspendCount { get; set; }

    [DataMember(Name = "topFrame", Order = 7, EmitDefaultValue = false)]
    public string? TopFrame { get; set; }

    [DataMember(Name = "warnings", Order = 8)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetAllThreadsCallStacksRequest
{
    [DataMember(Name = "maxFramesPerThread", Order = 1, EmitDefaultValue = false)]
    public int? MaxFramesPerThread { get; set; }

    [DataMember(Name = "userCodeOnly", Order = 2, EmitDefaultValue = false)]
    public bool? UserCodeOnly { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 3, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }

    [DataMember(Name = "compact", Order = 4, EmitDefaultValue = false)]
    public bool? Compact { get; set; }

    [DataMember(Name = "collapseIdleSystemThreads", Order = 5, EmitDefaultValue = false)]
    public bool? CollapseIdleSystemThreads { get; set; }
}

[DataContract]
public sealed class CollapsedThreadGroup
{
    [DataMember(Name = "count", Order = 1)]
    public int Count { get; set; }

    [DataMember(Name = "threadIds", Order = 2)]
    public List<int> ThreadIds { get; set; } = new();

    [DataMember(Name = "waitingHeuristic", Order = 3, EmitDefaultValue = false)]
    public string? WaitingHeuristic { get; set; }

    [DataMember(Name = "topFrame", Order = 4, EmitDefaultValue = false)]
    public string? TopFrame { get; set; }
}

[DataContract]
public sealed class ThreadCallStackSummary
{
    [DataMember(Name = "threadId", Order = 1)]
    public int ThreadId { get; set; }

    [DataMember(Name = "name", Order = 2)]
    public string Name { get; set; } = string.Empty;

    [DataMember(Name = "isAlive", Order = 3)]
    public bool IsAlive { get; set; }

    [DataMember(Name = "isFrozen", Order = 4)]
    public bool IsFrozen { get; set; }

    [DataMember(Name = "priority", Order = 5, EmitDefaultValue = false)]
    public string? Priority { get; set; }

    [DataMember(Name = "suspendCount", Order = 6)]
    public int SuspendCount { get; set; }

    [DataMember(Name = "topFrame", Order = 7, EmitDefaultValue = false)]
    public string? TopFrame { get; set; }

    [DataMember(Name = "firstUserFrame", Order = 8, EmitDefaultValue = false)]
    public string? FirstUserFrame { get; set; }

    [DataMember(Name = "waitingHeuristic", Order = 9, EmitDefaultValue = false)]
    public string? WaitingHeuristic { get; set; }

    [DataMember(Name = "frames", Order = 10)]
    public List<StackFrameInfo> Frames { get; set; } = new();
}

[DataContract]
public sealed class DebuggerGetAllThreadsCallStacksResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "currentThreadId", Order = 2)]
    public int CurrentThreadId { get; set; }

    [DataMember(Name = "totalThreads", Order = 3)]
    public int TotalThreads { get; set; }

    [DataMember(Name = "threads", Order = 4)]
    public List<ThreadCallStackSummary> Threads { get; set; } = new();

    [DataMember(Name = "deadlockWarnings", Order = 5)]
    public List<string> DeadlockWarnings { get; set; } = new();

    [DataMember(Name = "warnings", Order = 6)]
    public List<BridgeWarning> Warnings { get; set; } = new();

    [DataMember(Name = "collapsedThreadsCount", Order = 7, EmitDefaultValue = false)]
    public int CollapsedThreadsCount { get; set; }

    [DataMember(Name = "collapsedThreadGroups", Order = 8, EmitDefaultValue = false)]
    public List<CollapsedThreadGroup>? CollapsedThreadGroups { get; set; }
}

[DataContract]
public sealed class DebuggerReadMemoryTypedRequest
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "type", Order = 2)]
    public string Type { get; set; } = "ascii_string";

    [DataMember(Name = "length", Order = 3, EmitDefaultValue = false)]
    public int? Length { get; set; }

    [DataMember(Name = "pointerSize", Order = 4, EmitDefaultValue = false)]
    public int? PointerSize { get; set; }

    [DataMember(Name = "threadId", Order = 5, EmitDefaultValue = false)]
    public int? ThreadId { get; set; }

    [DataMember(Name = "vsInstanceId", Order = 6, EmitDefaultValue = false)]
    public string? VsInstanceId { get; set; }
}

[DataContract]
public sealed class DebuggerReadMemoryTypedResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "address", Order = 2)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "resolvedAddress", Order = 3)]
    public string ResolvedAddress { get; set; } = string.Empty;

    [DataMember(Name = "type", Order = 4)]
    public string Type { get; set; } = string.Empty;

    [DataMember(Name = "stringValue", Order = 5, EmitDefaultValue = false)]
    public string? StringValue { get; set; }

    [DataMember(Name = "numericValue", Order = 6, EmitDefaultValue = false)]
    public string? NumericValue { get; set; }

    [DataMember(Name = "pointerChainValues", Order = 7, EmitDefaultValue = false)]
    public List<string>? PointerChainValues { get; set; }

    [DataMember(Name = "pointers", Order = 8, EmitDefaultValue = false)]
    public List<PointerDumpEntry>? Pointers { get; set; }

    [DataMember(Name = "bytesRead", Order = 9)]
    public int BytesRead { get; set; }

    [DataMember(Name = "readSource", Order = 10)]
    public string ReadSource { get; set; } = string.Empty;

    [DataMember(Name = "warnings", Order = 11)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}

[DataContract]
public sealed class MemorySearchMatch
{
    [DataMember(Name = "address", Order = 1)]
    public string Address { get; set; } = string.Empty;

    [DataMember(Name = "module", Order = 2, EmitDefaultValue = false)]
    public string? Module { get; set; }

    [DataMember(Name = "offsetInModule", Order = 3, EmitDefaultValue = false)]
    public string? OffsetInModule { get; set; }

    [DataMember(Name = "contextHex", Order = 4, EmitDefaultValue = false)]
    public string? ContextHex { get; set; }

    [DataMember(Name = "contextText", Order = 5, EmitDefaultValue = false)]
    public string? ContextText { get; set; }
}

[DataContract]
public sealed class DebuggerSearchMemoryResponse
{
    [DataMember(Name = "vsInstanceId", Order = 1)]
    public string VsInstanceId { get; set; } = string.Empty;

    [DataMember(Name = "processId", Order = 2)]
    public int ProcessId { get; set; }

    [DataMember(Name = "source", Order = 3)]
    public string Source { get; set; } = string.Empty;

    [DataMember(Name = "patternType", Order = 4)]
    public string PatternType { get; set; } = string.Empty;

    [DataMember(Name = "pattern", Order = 5)]
    public string Pattern { get; set; } = string.Empty;

    [DataMember(Name = "scannedRegions", Order = 6)]
    public int ScannedRegions { get; set; }

    [DataMember(Name = "scannedBytes", Order = 7)]
    public long ScannedBytes { get; set; }

    [DataMember(Name = "totalMatches", Order = 8)]
    public int TotalMatches { get; set; }

    [DataMember(Name = "truncated", Order = 9)]
    public bool Truncated { get; set; }

    [DataMember(Name = "elapsedMs", Order = 10)]
    public long ElapsedMs { get; set; }

    [DataMember(Name = "matches", Order = 11)]
    public List<MemorySearchMatch> Matches { get; set; } = new();

    [DataMember(Name = "warnings", Order = 12)]
    public List<BridgeWarning> Warnings { get; set; } = new();
}