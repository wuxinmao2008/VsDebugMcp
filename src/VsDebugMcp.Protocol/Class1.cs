using System.Runtime.Serialization;

namespace VsDebugMcp.Protocol;

public static class BridgeProtocol
{
	public const string Version = "2.0";
	public const int MaxMessageBytes = 1024 * 1024;
}

public static class BridgeMethods
{
	public const string HostStatus = "hostStatus";
	public const string RegisterInstance = "registerInstance";
	public const string HeartbeatInstance = "heartbeatInstance";
	public const string UnregisterInstance = "unregisterInstance";
	public const string Handshake = "handshake";
	public const string Health = "health";
	public const string Capabilities = "capabilities";
	public const string GetProjectsInSolution = "getProjectsInSolution";
	public const string GetFilesInProject = "getFilesInProject";
	public const string RunBuild = "runBuild";
	public const string GetBuildStatus = "getBuildStatus";
	public const string CancelBuild = "cancelBuild";
	public const string GetErrors = "getErrors";
	public const string GetOutputWindowLogs = "getOutputWindowLogs";
	public const string DebuggerGetInfo = "debuggerGetInfo";
	public const string DebuggerSetBreakpoints = "debuggerSetBreakpoints";
	public const string DebuggerGetCallStack = "debuggerGetCallStack";
	public const string DebuggerEvaluateExpr = "debuggerEvaluateExpr";
	public const string DebuggerStepOver = "debuggerStepOver";
	public const string DebuggerStepInto = "debuggerStepInto";
	public const string DebuggerStepOut = "debuggerStepOut";
	public const string DebuggerContinue = "debuggerContinue";
	public const string DebuggerPause = "debuggerPause";
	public const string DebuggerStop = "debuggerStop";
	public const string DebuggerStart = "debuggerStart";
	public const string DebuggerEvaluateExpressions = "debuggerEvaluateExpressions";
	public const string DebuggerGetLocals = "debuggerGetLocals";
	public const string DebuggerGetThreads = "debuggerGetThreads";
	public const string DebuggerGetExceptionInfo = "debuggerGetExceptionInfo";
	public const string DebuggerGetProcesses = "debuggerGetProcesses";
	public const string DebuggerAttachProcess = "debuggerAttachProcess";
	public const string DebuggerDetach = "debuggerDetach";
	public const string DebuggerGetModules = "debuggerGetModules";
	public const string TestGet = "testGet";
	public const string TestRun = "testRun";
	public const string TestDebug = "testDebug";
	public const string TestGetStatus = "testGetStatus";
	public const string TestCancel = "testCancel";
	public const string GetActiveDocument = "getActiveDocument";
	public const string NavigateTo = "navigateTo";
	public const string GetSolutionConfigurations = "getSolutionConfigurations";
	public const string DebuggerFreezeThread = "debuggerFreezeThread";
	public const string DebuggerThawThread = "debuggerThawThread";
	public const string DebuggerSetNextStatement = "debuggerSetNextStatement";
	public const string DebuggerListBreakpoints = "debuggerListBreakpoints";
	public const string DebuggerClearBreakpoints = "debuggerClearBreakpoints";
	public const string DebuggerToggleBreakpoint = "debuggerToggleBreakpoint";
	public const string SetSolutionConfiguration = "setSolutionConfiguration";
	public const string GetOutputPanes = "getOutputPanes";
	public const string DebuggerFindSolutionProcesses = "debuggerFindSolutionProcesses";
	public const string DebuggerAutoAttach = "debuggerAutoAttach";
	public const string DebuggerGetSnapshot = "debuggerGetSnapshot";
	public const string DebuggerReadMemory = "debuggerReadMemory";
	public const string DebuggerGetDisassembly = "debuggerGetDisassembly";
	public const string DebuggerLoadSymbols = "debuggerLoadSymbols";
	public const string DebuggerGetRegisters = "debuggerGetRegisters";
	public const string DebuggerGetCrashSummary = "debuggerGetCrashSummary";
	public const string DebuggerOpenDump = "debuggerOpenDump";
	public const string DebuggerDumpPointers = "debuggerDumpPointers";
	public const string DebuggerQueryMemory = "debuggerQueryMemory";
	public const string DebuggerSwitchThread = "debuggerSwitchThread";
	public const string DebuggerGetAllThreadsCallStacks = "debuggerGetAllThreadsCallStacks";
	public const string DebuggerReadMemoryTyped = "debuggerReadMemoryTyped";
	public const string DebuggerResolveSymbol = "debuggerResolveSymbol";
	public const string DebuggerSearchSymbols = "debuggerSearchSymbols";
	public const string Shutdown = "shutdown";
}

public static class BridgeErrorCodes
{
	public const string ProtocolMismatch = "protocol_mismatch";
	public const string BridgeUnavailable = "bridge_unavailable";
	public const string InstanceNotFound = "instance_not_found";
	public const string AmbiguousInstance = "ambiguous_instance";
	public const string RegistrationFailed = "registration_failed";
	public const string HostPortUnavailable = "host_port_unavailable";
	public const string InvalidRequest = "invalid_request";
	public const string Timeout = "timeout";
	public const string Cancelled = "cancelled";
	public const string SolutionStateUnavailable = "solution_state_unavailable";
	public const string SolutionNotOpen = "solution_not_open";
	public const string ProjectNotFound = "project_not_found";
	public const string BuildInProgress = "build_in_progress";
	public const string InvalidBuildConfiguration = "invalid_build_configuration";
	public const string BuildTaskNotFound = "build_task_not_found";
	public const string BuildNotActive = "build_not_active";
	public const string BuildCancelNotSupported = "build_cancel_not_supported";
	public const string BuildStartFailed = "build_start_failed";
	public const string BuildStateUnavailable = "build_state_unavailable";
	public const string DiagnosticsUnavailable = "diagnostics_unavailable";
	public const string OutputUnavailable = "output_unavailable";
	public const string DebuggerNotPaused = "debugger_not_paused";
	public const string DebuggerUnavailable = "debugger_unavailable";
	public const string DebuggerEvaluationFailed = "debugger_evaluation_failed";
	public const string DebuggerBusy = "debugger_busy";
	public const string DebuggerNotRunning = "debugger_not_running";
	public const string DebuggerNotDebugging = "debugger_not_debugging";
	public const string DebuggerAlreadyRunning = "debugger_already_running";
	public const string ProcessNotFound = "process_not_found";
	public const string TestRunBusy = "test_run_busy";
	public const string TestRunNotFound = "test_run_not_found";
	public const string TestNotFound = "test_not_found";
	public const string TestWindowUnavailable = "test_window_unavailable";
	public const string FileNotFound = "file_not_found";
	public const string InvalidNavigationTarget = "invalid_navigation_target";
	public const string ActiveDocumentUnavailable = "active_document_unavailable";
	public const string DebuggerRunningCannotBuild = "debugger_running_cannot_build";
	public const string ThreadNotFound = "thread_not_found";
	public const string InvalidNextStatement = "invalid_next_statement";
	public const string BreakpointNotFound = "breakpoint_not_found";
	public const string InvalidBreakpointTarget = "invalid_breakpoint_target";
	public const string ConfigurationNotFound = "configuration_not_found";
	public const string OutputPaneNotFound = "output_pane_not_found";
	public const string CannotSwitchConfigurationWhileDebugging = "cannot_switch_configuration_while_debugging";
	public const string EngineNotFound = "engine_not_found";
	public const string NoSolutionProcessesFound = "no_solution_processes_found";
	public const string InvalidMemoryAddress = "invalid_memory_address";
	public const string MemoryReadFailed = "memory_read_failed";
	public const string DisassemblyUnavailable = "disassembly_unavailable";
	public const string SymbolLoadFailed = "symbol_load_failed";
	public const string PrivacyRiskAborted = "privacy_risk_aborted";
	public const string InternalError = "internal_error";
}

public static class McpIssueTypes
{
	public const string InternalException = "internal_exception";
	public const string TransportTimeout = "transport_timeout";
	public const string ProtocolMismatch = "protocol_mismatch";
	public const string SerializationFailure = "serialization_failure";
	public const string SchemaAmbiguous = "schema_ambiguous";
	public const string InvalidToolResult = "invalid_tool_result";
	public const string OutputTooLarge = "output_too_large";
	public const string PerformanceDegradation = "performance_degradation";
	public const string UnsupportedState = "unsupported_state";
	public const string FeatureGap = "feature_gap";
	public const string Unknown = "unknown";

	private static readonly HashSet<string> s_all = new(StringComparer.OrdinalIgnoreCase)
	{
		InternalException,
		TransportTimeout,
		ProtocolMismatch,
		SerializationFailure,
		SchemaAmbiguous,
		InvalidToolResult,
		OutputTooLarge,
		PerformanceDegradation,
		UnsupportedState,
		FeatureGap,
		Unknown
	};

	public static IReadOnlyCollection<string> All => s_all;

	public static string Normalize(string? type)
	{
		if (string.IsNullOrWhiteSpace(type))
			return Unknown;

		var trimmed = type!.Trim();
		return s_all.Contains(trimmed) ? trimmed.ToLowerInvariant() : Unknown;
	}
}

public static class TestRunStates
{
	public const string Starting = "starting";
	public const string Running = "running";
	public const string Completed = "completed";
	public const string Failed = "failed";
	public const string Cancelled = "cancelled";

	public static bool IsTerminal(string? state) =>
		string.Equals(state, Completed, StringComparison.OrdinalIgnoreCase) ||
		string.Equals(state, Failed, StringComparison.OrdinalIgnoreCase) ||
		string.Equals(state, Cancelled, StringComparison.OrdinalIgnoreCase);
}

public static class BuildStates
{
	public const string Starting = "starting";
	public const string Running = "running";
	public const string Cancelling = "cancelling";
	public const string Succeeded = "succeeded";
	public const string Failed = "failed";
	public const string Cancelled = "cancelled";

	public static bool IsTerminal(string? state) =>
		string.Equals(state, Succeeded, StringComparison.OrdinalIgnoreCase) ||
		string.Equals(state, Failed, StringComparison.OrdinalIgnoreCase) ||
		string.Equals(state, Cancelled, StringComparison.OrdinalIgnoreCase);
}

[DataContract]
public sealed class BridgeRequest
{
	[DataMember(Name = "protocolVersion", Order = 1)]
	public string ProtocolVersion { get; set; } = BridgeProtocol.Version;

	[DataMember(Name = "requestId", Order = 2)]
	public string RequestId { get; set; } = string.Empty;

	[DataMember(Name = "method", Order = 3)]
	public string Method { get; set; } = string.Empty;

	[DataMember(Name = "payloadJson", Order = 4, EmitDefaultValue = false)]
	public string? PayloadJson { get; set; }
}

[DataContract]
public sealed class BridgeResponse
{
	[DataMember(Name = "protocolVersion", Order = 1)]
	public string ProtocolVersion { get; set; } = BridgeProtocol.Version;

	[DataMember(Name = "requestId", Order = 2)]
	public string RequestId { get; set; } = string.Empty;

	[DataMember(Name = "payloadJson", Order = 3, EmitDefaultValue = false)]
	public string? PayloadJson { get; set; }

	[DataMember(Name = "error", Order = 4, EmitDefaultValue = false)]
	public BridgeError? Error { get; set; }

	public static BridgeResponse Success<T>(string requestId, T payload) => new()
	{
		RequestId = requestId,
		PayloadJson = BridgeJson.Serialize(payload)
	};

	public static BridgeResponse Failure(string requestId, BridgeError error) => new()
	{
		RequestId = requestId,
		Error = error
	};
}

[DataContract]
public sealed class BridgeError
{
	[DataMember(Name = "code", Order = 1)]
	public string Code { get; set; } = BridgeErrorCodes.InternalError;

	[DataMember(Name = "message", Order = 2)]
	public string Message { get; set; } = string.Empty;

	[DataMember(Name = "details", Order = 3, EmitDefaultValue = false)]
	public string? Details { get; set; }

	[DataMember(Name = "retryable", Order = 4)]
	public bool Retryable { get; set; }
}
