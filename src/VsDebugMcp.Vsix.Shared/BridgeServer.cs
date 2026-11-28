using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;
using VsDebugMcp.Protocol;
using VsDebugMcp_Vsix.Diagnostics;

namespace VsDebugMcp_Vsix;

internal sealed class BridgeServer : IDisposable
{
    private const string LogSource = "VsDebugMcp";
    private readonly CancellationTokenSource _shutdown = new();
    private readonly object _sync = new();
    private readonly HashSet<NamedPipeServerStream> _activePipes = new();
    private readonly VisualStudioInstanceContext _instance;
    private readonly SolutionProjectProvider _solutionProjectProvider;
    private readonly SolutionFileProvider _solutionFileProvider;
    private readonly SolutionBuildProvider _solutionBuildProvider;
    private readonly ErrorListProvider _errorListProvider;
    private readonly OutputWindowProvider _outputWindowProvider;
    private readonly DebuggerProvider _debuggerProvider;
    private readonly TestExplorerProvider _testExplorerProvider;
    private readonly ActiveContextEditorProvider _activeContextEditorProvider;
    private Task? _serverTask;

    public BridgeServer(
        AsyncPackage package,
        SolutionBuildProvider solutionBuildProvider,
        VisualStudioInstanceContext instance,
        VsDiagnosticService? diagnostics = null)
    {
        _instance = instance;
        _solutionProjectProvider = new SolutionProjectProvider(package, instance.VsInstanceId);
        _solutionFileProvider = new SolutionFileProvider(package, instance.VsInstanceId);
        _solutionBuildProvider = solutionBuildProvider;
        _errorListProvider = new ErrorListProvider(package, instance.VsInstanceId);
        _outputWindowProvider = new OutputWindowProvider(package, instance.VsInstanceId);
        _debuggerProvider = new DebuggerProvider(package, instance.VsInstanceId, _outputWindowProvider);
        _testExplorerProvider = new TestExplorerProvider(package, instance.VsInstanceId, _debuggerProvider, diagnostics);
        _activeContextEditorProvider = new ActiveContextEditorProvider(package, instance.VsInstanceId);
    }

    public void Start()
    {
        _serverTask = Task.Run(() => RunAsync(_shutdown.Token));
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        _testExplorerProvider.Dispose();
        lock (_sync)
        {
            foreach (var pipe in _activePipes)
            {
                pipe.Dispose();
            }

            _activePipes.Clear();
        }

        _shutdown.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = CreatePipe();
                lock (_sync)
                {
                    _activePipes.Add(pipe);
                }

                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                _ = ProcessConnectionAndDisposeAsync(pipe, cancellationToken);
                pipe = null;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                ActivityLog.LogError(LogSource, BridgeErrorCodes.InternalError);
            }
            finally
            {
                if (pipe is not null)
                {
                    lock (_sync)
                    {
                        _activePipes.Remove(pipe);
                    }

                    pipe.Dispose();
                }
            }
        }
    }

    private async Task ProcessConnectionAndDisposeAsync(
        NamedPipeServerStream pipe,
        CancellationToken cancellationToken)
    {
        try
        {
            await ProcessConnectionAsync(pipe, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            ActivityLog.LogError(LogSource, BridgeErrorCodes.InternalError);
        }
        finally
        {
            lock (_sync)
            {
                _activePipes.Remove(pipe);
            }

            pipe.Dispose();
        }
    }

    private async Task ProcessConnectionAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        while (pipe.IsConnected && !cancellationToken.IsCancellationRequested)
        {
            BridgeRequest request;
            try
            {
                request = await PipeMessageFraming.ReadAsync<BridgeRequest>(pipe, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (EndOfStreamException)
            {
                break;
            }
            catch (IOException)
            {
                break;
            }

            var stopwatch = Stopwatch.StartNew();
            var handled = await HandleRequestAsync(request, cancellationToken).ConfigureAwait(false);
            var response = handled.Response;
            await PipeMessageFraming.WriteAsync(pipe, response, cancellationToken).ConfigureAwait(false);
            stopwatch.Stop();

            var result = response.Error?.Code ?? "ok";
            ActivityLog.LogInformation(
                LogSource,
                $"method={request.Method};requestId={request.RequestId};elapsedMs={stopwatch.ElapsedMilliseconds};result={result}");

            if (handled.CloseConnection)
            {
                break;
            }
        }
    }

    private async Task<(BridgeResponse Response, bool CloseConnection)> HandleRequestAsync(
        BridgeRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.Method))
        {
            return (
                Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "Request ID and method are required.", false),
                false);
        }

        if (!string.Equals(request.ProtocolVersion, BridgeProtocol.Version, StringComparison.Ordinal))
        {
            return (
                Failure(
                    request.RequestId,
                    BridgeErrorCodes.ProtocolMismatch,
                    $"Protocol {request.ProtocolVersion} is not supported.",
                    false),
                false);
        }

        switch (request.Method)
        {
            case BridgeMethods.Handshake:
                return (BridgeResponse.Success(request.RequestId, CreateHandshake()), false);
            case BridgeMethods.Health:
                return (
                    BridgeResponse.Success(
                        request.RequestId,
                        new HealthResponse
                        {
                            Status = "ok",
                            UtcTimestamp = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)
                        }),
                    false);
            case BridgeMethods.Capabilities:
                return (BridgeResponse.Success(request.RequestId, CreateCapabilities()), false);
            case BridgeMethods.GetProjectsInSolution:
                try
                {
                    var result = await _solutionProjectProvider.GetProjectsAsync(cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SolutionStateUnavailableException)
                {
                    return (
                        Failure(
                            request.RequestId,
                            BridgeErrorCodes.SolutionStateUnavailable,
                            "The Visual Studio solution state is unavailable.",
                            true),
                        false);
                }
            case BridgeMethods.GetFilesInProject:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new GetFilesInProjectRequest()
                        : BridgeJson.Deserialize<GetFilesInProjectRequest>(request.PayloadJson!);
                    var result = await _solutionFileProvider.GetFilesInProjectAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (
                        Failure(
                            request.RequestId,
                            BridgeErrorCodes.InvalidRequest,
                            "The get files in project request payload is invalid.",
                            false),
                        false);
                }
                catch (SolutionStateUnavailableException)
                {
                    return (
                        Failure(
                            request.RequestId,
                            BridgeErrorCodes.SolutionStateUnavailable,
                            "The Visual Studio solution state is unavailable.",
                            true),
                        false);
                }
            case BridgeMethods.RunBuild:
                return await HandleBuildRequestAsync<RunBuildRequest, BuildTaskResponse>(
                    request,
                    payload => _solutionBuildProvider.RunBuildAsync(payload, cancellationToken));
            case BridgeMethods.GetBuildStatus:
                return HandleBuildRequest<GetBuildStatusRequest, BuildTaskResponse>(
                    request,
                    payload => _solutionBuildProvider.GetBuildStatus(payload.BuildTaskId));
            case BridgeMethods.CancelBuild:
                return await HandleBuildRequestAsync<CancelBuildRequest, CancelBuildResponse>(
                    request,
                    payload => _solutionBuildProvider.CancelBuildAsync(payload.BuildTaskId, cancellationToken));
            case BridgeMethods.GetErrors:
                return await HandleDiagnosticsRequestAsync(request, cancellationToken);
            case BridgeMethods.GetOutputWindowLogs:
                return await HandleOutputWindowRequestAsync(request, cancellationToken);
            case BridgeMethods.DebuggerGetInfo:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetInfoRequest()
                        : BridgeJson.Deserialize<DebuggerGetInfoRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetInfoAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerSetBreakpoints:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerSetBreakpointsRequest()
                        : BridgeJson.Deserialize<DebuggerSetBreakpointsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.SetBreakpointsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The set breakpoints request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerListBreakpoints:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerListBreakpointsRequest()
                        : BridgeJson.Deserialize<DebuggerListBreakpointsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ListBreakpointsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The list breakpoints request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerClearBreakpoints:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerClearBreakpointsRequest()
                        : BridgeJson.Deserialize<DebuggerClearBreakpointsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ClearBreakpointsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The clear breakpoints request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerToggleBreakpoint:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerToggleBreakpointRequest()
                        : BridgeJson.Deserialize<DebuggerToggleBreakpointRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ToggleBreakpointAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The toggle breakpoint request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetCallStack:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetCallStackRequest()
                        : BridgeJson.Deserialize<DebuggerGetCallStackRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetCallStackAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get call stack request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerEvaluateExpr:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerEvaluateExprRequest()
                        : BridgeJson.Deserialize<DebuggerEvaluateExprRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.EvaluateExprAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The evaluate expression request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerStepOver:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerStepRequest()
                        : BridgeJson.Deserialize<DebuggerStepRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.StepOverAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The step over request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerStepInto:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerStepRequest()
                        : BridgeJson.Deserialize<DebuggerStepRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.StepIntoAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The step into request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerStepOut:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerStepRequest()
                        : BridgeJson.Deserialize<DebuggerStepRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.StepOutAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The step out request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerContinue:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerContinueRequest()
                        : BridgeJson.Deserialize<DebuggerContinueRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ContinueAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The continue request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerPause:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerPauseRequest()
                        : BridgeJson.Deserialize<DebuggerPauseRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.PauseAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The pause request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerStop:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerStopRequest()
                        : BridgeJson.Deserialize<DebuggerStopRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.StopAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The stop request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerStart:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerStartRequest()
                        : BridgeJson.Deserialize<DebuggerStartRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.StartAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The start debugging request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerEvaluateExpressions:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerEvaluateExpressionsRequest()
                        : BridgeJson.Deserialize<DebuggerEvaluateExpressionsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.EvaluateExpressionsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The evaluate expressions request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetLocals:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetLocalsRequest()
                        : BridgeJson.Deserialize<DebuggerGetLocalsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetLocalsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get locals request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.TestGet:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new GetTestsRequest()
                        : BridgeJson.Deserialize<GetTestsRequest>(request.PayloadJson!);
                    var result = await _testExplorerProvider.GetTestsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get tests request payload is invalid.", false), false);
                }
                catch (TestExplorerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.TestRun:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new RunTestsRequest()
                        : BridgeJson.Deserialize<RunTestsRequest>(request.PayloadJson!);
                    var result = await _testExplorerProvider.RunTestsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The run tests request payload is invalid.", false), false);
                }
                catch (TestExplorerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.TestGetStatus:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new GetTestRunStatusRequest()
                        : BridgeJson.Deserialize<GetTestRunStatusRequest>(request.PayloadJson!);
                    var result = await _testExplorerProvider.GetTestRunStatusAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get test run status request payload is invalid.", false), false);
                }
                catch (TestExplorerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.TestCancel:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new CancelTestRunRequest()
                        : BridgeJson.Deserialize<CancelTestRunRequest>(request.PayloadJson!);
                    var result = await _testExplorerProvider.CancelTestRunAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The cancel test run request payload is invalid.", false), false);
                }
                catch (TestExplorerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.TestDebug:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? throw new TestExplorerProviderException(BridgeErrorCodes.InvalidRequest, "The debug test request payload is required.", false)
                        : BridgeJson.Deserialize<DebugTestRequest>(request.PayloadJson!);
                    var result = await _testExplorerProvider.DebugTestAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The debug test request payload is invalid.", false), false);
                }
                catch (TestExplorerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.DebuggerGetThreads:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetThreadsRequest()
                        : BridgeJson.Deserialize<DebuggerGetThreadsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetThreadsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get threads request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetExceptionInfo:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetExceptionInfoRequest()
                        : BridgeJson.Deserialize<DebuggerGetExceptionInfoRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetExceptionInfoAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get exception info request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetProcesses:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetProcessesRequest()
                        : BridgeJson.Deserialize<DebuggerGetProcessesRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetProcessesAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get processes request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerAttachProcess:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerAttachRequest()
                        : BridgeJson.Deserialize<DebuggerAttachRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.AttachProcessAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The attach process request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerFindSolutionProcesses:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerFindSolutionProcessesRequest()
                        : BridgeJson.Deserialize<DebuggerFindSolutionProcessesRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.FindSolutionProcessesAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The find solution processes request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerAutoAttach:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerAutoAttachRequest()
                        : BridgeJson.Deserialize<DebuggerAutoAttachRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.AutoAttachAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The auto attach request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetSnapshot:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetSnapshotRequest()
                        : BridgeJson.Deserialize<DebuggerGetSnapshotRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetSnapshotAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The debugger get snapshot request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerReadMemory:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerReadMemoryRequest()
                        : BridgeJson.Deserialize<DebuggerReadMemoryRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ReadMemoryAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The debugger read memory request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerDetach:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerDetachRequest()
                        : BridgeJson.Deserialize<DebuggerDetachRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.DetachAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The detach request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetModules:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetModulesRequest()
                        : BridgeJson.Deserialize<DebuggerGetModulesRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetModulesAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get modules request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerFreezeThread:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The freeze thread request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerThreadControlRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.FreezeThreadAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The freeze thread request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerThawThread:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The thaw thread request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerThreadControlRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ThawThreadAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The thaw thread request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerSetNextStatement:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerSetNextStatementRequest()
                        : BridgeJson.Deserialize<DebuggerSetNextStatementRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.SetNextStatementAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The set next statement request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetDisassembly:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetDisassemblyRequest()
                        : BridgeJson.Deserialize<DebuggerGetDisassemblyRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetDisassemblyAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get disassembly request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerLoadSymbols:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The load symbols request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerLoadSymbolsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.LoadSymbolsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The load symbols request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetRegisters:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetRegistersRequest()
                        : BridgeJson.Deserialize<DebuggerGetRegistersRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetRegistersAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get registers request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetCrashSummary:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetCrashSummaryRequest()
                        : BridgeJson.Deserialize<DebuggerGetCrashSummaryRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetCrashSummaryAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get crash summary request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerOpenDump:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The open dump request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerOpenDumpRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.OpenDumpAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The open dump request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerDumpPointers:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The dump pointers request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerDumpPointersRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.DumpPointersAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The dump pointers request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerQueryMemory:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The query memory request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerQueryMemoryRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.QueryMemoryAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The query memory request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerSwitchThread:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The switch thread request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerSwitchThreadRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.SwitchThreadAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The switch thread request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerGetAllThreadsCallStacks:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new DebuggerGetAllThreadsCallStacksRequest()
                        : BridgeJson.Deserialize<DebuggerGetAllThreadsCallStacksRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.GetAllThreadsCallStacksAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get all threads call stacks request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerReadMemoryTyped:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The read memory typed request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerReadMemoryTypedRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ReadMemoryTypedAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The read memory typed request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerResolveSymbol:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The resolve symbol request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerResolveSymbolRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.ResolveSymbolAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The resolve symbol request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.DebuggerSearchSymbols:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The search symbols request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<DebuggerSearchSymbolsRequest>(request.PayloadJson!);
                    var result = await _debuggerProvider.SearchSymbolsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The search symbols request payload is invalid.", false), false);
                }
                catch (DebuggerProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, false), false);
                }
            case BridgeMethods.GetActiveDocument:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new GetActiveDocumentRequest()
                        : BridgeJson.Deserialize<GetActiveDocumentRequest>(request.PayloadJson!);
                    var result = await _activeContextEditorProvider.GetActiveDocumentAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get active document request payload is invalid.", false), false);
                }
                catch (ActiveContextEditorException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.NavigateTo:
                try
                {
                    if (string.IsNullOrWhiteSpace(request.PayloadJson))
                    {
                        return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The navigate to request payload is required.", false), false);
                    }
                    var payload = BridgeJson.Deserialize<NavigateToRequest>(request.PayloadJson!);
                    var result = await _activeContextEditorProvider.NavigateToAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The navigate to request payload is invalid.", false), false);
                }
                catch (ActiveContextEditorException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.GetSolutionConfigurations:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new GetSolutionConfigurationsRequest()
                        : BridgeJson.Deserialize<GetSolutionConfigurationsRequest>(request.PayloadJson!);
                    var result = await _activeContextEditorProvider.GetSolutionConfigurationsAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get solution configurations request payload is invalid.", false), false);
                }
                catch (ActiveContextEditorException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.SetSolutionConfiguration:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new SetSolutionConfigurationRequest()
                        : BridgeJson.Deserialize<SetSolutionConfigurationRequest>(request.PayloadJson!);
                    var result = await _activeContextEditorProvider.SetSolutionConfigurationAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The set solution configuration request payload is invalid.", false), false);
                }
                catch (ActiveContextEditorException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.GetOutputPanes:
                try
                {
                    var payload = string.IsNullOrWhiteSpace(request.PayloadJson)
                        ? new GetOutputPanesRequest()
                        : BridgeJson.Deserialize<GetOutputPanesRequest>(request.PayloadJson!);
                    var result = await _outputWindowProvider.GetPanesAsync(payload, cancellationToken);
                    return (BridgeResponse.Success(request.RequestId, result), false);
                }
                catch (SerializationException)
                {
                    return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The get output panes request payload is invalid.", false), false);
                }
                catch (OutputWindowProviderException ex)
                {
                    return (Failure(request.RequestId, ex.Code, ex.Message, ex.Retryable), false);
                }
            case BridgeMethods.Shutdown:
                return (BridgeResponse.Success(request.RequestId, new ShutdownResponse { Accepted = true }), true);
            default:
                return (
                    Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "Unknown bridge method.", false),
                    false);
        }
    }

    private static (BridgeResponse Response, bool CloseConnection) HandleBuildRequest<TRequest, TResponse>(
        BridgeRequest request,
        Func<TRequest, TResponse> action)
    {
        try
        {
            var payload = BridgeJson.Deserialize<TRequest>(request.PayloadJson ?? string.Empty);
            return (BridgeResponse.Success(request.RequestId, action(payload)), false);
        }
        catch (SerializationException)
        {
            return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The build request is invalid.", false), false);
        }
        catch (BuildProviderException exception)
        {
            return (Failure(request.RequestId, exception.Code, exception.CustomMessage ?? GetBuildErrorMessage(exception.Code), exception.Retryable), false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return (
                Failure(
                    request.RequestId,
                    BridgeErrorCodes.BuildStateUnavailable,
                    GetBuildErrorMessage(BridgeErrorCodes.BuildStateUnavailable),
                    true),
                false);
        }
    }

    private static async Task<(BridgeResponse Response, bool CloseConnection)> HandleBuildRequestAsync<TRequest, TResponse>(
        BridgeRequest request,
        Func<TRequest, Task<TResponse>> action)
    {
        try
        {
            var payload = BridgeJson.Deserialize<TRequest>(request.PayloadJson ?? string.Empty);
            return (BridgeResponse.Success(request.RequestId, await action(payload)), false);
        }
        catch (SerializationException)
        {
            return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The build request is invalid.", false), false);
        }
        catch (BuildProviderException exception)
        {
            return (Failure(request.RequestId, exception.Code, exception.CustomMessage ?? GetBuildErrorMessage(exception.Code), exception.Retryable), false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return (
                Failure(
                    request.RequestId,
                    BridgeErrorCodes.BuildStateUnavailable,
                    GetBuildErrorMessage(BridgeErrorCodes.BuildStateUnavailable),
                    true),
                false);
        }
    }

    private static string GetBuildErrorMessage(string code) => code switch
    {
        BridgeErrorCodes.SolutionNotOpen => "No Visual Studio solution is open.",
        BridgeErrorCodes.ProjectNotFound => "The requested project was not found in the Visual Studio solution.",
        BridgeErrorCodes.BuildInProgress => "A Visual Studio build is already in progress.",
        BridgeErrorCodes.InvalidBuildConfiguration => "The requested solution configuration or platform is invalid.",
        BridgeErrorCodes.BuildTaskNotFound => "The build task was not found.",
        BridgeErrorCodes.BuildNotActive => "The build task is not active.",
        BridgeErrorCodes.BuildCancelNotSupported => "The active Visual Studio build cannot be cancelled.",
        BridgeErrorCodes.BuildStartFailed => "Visual Studio could not start the build.",
        BridgeErrorCodes.DebuggerRunningCannotBuild => "Cannot build the solution while debugging is in progress. Stop debugging first.",
        _ => "The Visual Studio build state is unavailable."
    };

    private async Task<(BridgeResponse Response, bool CloseConnection)> HandleDiagnosticsRequestAsync(
        BridgeRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var payload = BridgeJson.Deserialize<GetErrorsRequest>(request.PayloadJson ?? string.Empty);
            var result = await _errorListProvider.GetErrorsAsync(payload, cancellationToken);
            return (BridgeResponse.Success(request.RequestId, result), false);
        }
        catch (SerializationException)
        {
            return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The diagnostics request is invalid.", false), false);
        }
        catch (DiagnosticsProviderException exception)
        {
            var message = exception.Code == BridgeErrorCodes.InvalidRequest
                ? "The diagnostics request is invalid."
                : "The Visual Studio diagnostics snapshot is unavailable.";
            return (Failure(request.RequestId, exception.Code, message, exception.Retryable), false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return (
                Failure(
                    request.RequestId,
                    BridgeErrorCodes.DiagnosticsUnavailable,
                    "The Visual Studio diagnostics snapshot is unavailable.",
                    true),
                false);
        }
    }

    private async Task<(BridgeResponse Response, bool CloseConnection)> HandleOutputWindowRequestAsync(
        BridgeRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var payload = BridgeJson.Deserialize<GetOutputWindowLogsRequest>(request.PayloadJson ?? string.Empty);
            var result = await _outputWindowProvider.GetLogsAsync(payload, cancellationToken);
            return (BridgeResponse.Success(request.RequestId, result), false);
        }
        catch (SerializationException)
        {
            return (Failure(request.RequestId, BridgeErrorCodes.InvalidRequest, "The output window request is invalid.", false), false);
        }
        catch (OutputWindowProviderException exception)
        {
            var message = exception.Code == BridgeErrorCodes.InvalidRequest
                ? "The output window request is invalid."
                : "The Visual Studio output window is unavailable.";
            return (Failure(request.RequestId, exception.Code, message, exception.Retryable), false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return (
                Failure(
                    request.RequestId,
                    BridgeErrorCodes.OutputUnavailable,
                    "The Visual Studio output window is unavailable.",
                    true),
                false);
        }
    }

    private HandshakeResponse CreateHandshake()
    {
        var process = Process.GetCurrentProcess();
        return new HandshakeResponse
        {
            BridgeVersion = GetBridgeVersion(),
            VisualStudioVersion = GetVisualStudioVersion(process),
            VisualStudioProcessId = process.Id,
            VsInstanceId = _instance.VsInstanceId
        };
    }

    private static CapabilitiesResponse CreateCapabilities() => new()
    {
        BridgeVersion = GetBridgeVersion(),
        VisualStudioVersion = GetVisualStudioVersion(Process.GetCurrentProcess()),
        Capabilities = new List<CapabilityDescriptor>
        {
            new()
            {
                Name = "phase0.ipc",
                Version = "0.1",
                IsStub = true
            },
            new()
            {
                Name = "vs_get_projects_in_solution",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_files_in_project",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_run_build",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_build_status",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_cancel_build",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_errors",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_output_window_logs",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_info",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_set_breakpoints",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_call_stack",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_evaluate_expr",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_step_over",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_step_into",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_step_out",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_continue",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_pause",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_stop",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_start",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_evaluate_expressions",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_locals",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_tests",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_run_tests",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_test_run_status",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_cancel_test_run",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debug_test_by_id",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_threads",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_exception_info",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_processes",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_attach_process",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_detach",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_modules",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_active_document",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_navigate_to",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_solution_configurations",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_freeze_thread",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_thaw_thread",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_set_next_statement",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_list_breakpoints",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_clear_breakpoints",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_toggle_breakpoint",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_set_solution_configuration",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_get_output_panes",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_find_solution_processes",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_auto_attach",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_snapshot",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_read_memory",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_disassembly",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_load_symbols",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_registers",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_get_crash_summary",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_open_dump",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_dump_pointers",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_query_memory",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_resolve_symbol",
                Version = "0.1",
                IsStub = false
            },
            new()
            {
                Name = "vs_debugger_search_symbols",
                Version = "0.1",
                IsStub = false
            }
        }
    };

    private static string GetBridgeVersion() =>
        typeof(BridgeServer).Assembly.GetName().Version?.ToString() ?? "0.0.0";

    private static string GetVisualStudioVersion(Process process)
    {
        try
        {
            return process.MainModule?.FileVersionInfo.FileVersion ?? "unknown";
        }
        catch
        {
            return "unknown";
        }
    }

    private static BridgeResponse Failure(string requestId, string code, string message, bool retryable) =>
        BridgeResponse.Failure(
            requestId ?? string.Empty,
            new BridgeError
            {
                Code = code,
                Message = message,
                Retryable = retryable
            });

    private NamedPipeServerStream CreatePipe()
    {
        var user = WindowsIdentity.GetCurrent().User
            ?? throw new InvalidOperationException("The current Windows user SID is unavailable.");
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(true, false);
        security.AddAccessRule(
            new PipeAccessRule(
                user,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));

        return new NamedPipeServerStream(
            _instance.BridgePipeName,
            PipeDirection.InOut,
            8,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            64 * 1024,
            64 * 1024,
            security);
    }
}