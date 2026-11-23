# VsDebugMcp

[![CI](https://github.com/wuxinmao2008/VsDebugMcp/actions/workflows/ci.yml/badge.svg)](https://github.com/wuxinmao2008/VsDebugMcp/actions/workflows/ci.yml)
[![GitHub Release](https://img.shields.io/github/v/release/wuxinmao2008/VsDebugMcp?color=blue&label=release)](https://github.com/wuxinmao2008/VsDebugMcp/releases)
[![Visual Studio Support](https://img.shields.io/badge/Visual%20Studio-2017%20%7C%202019%20%7C%202022%20%7C%202026-purple.svg?logo=visualstudio)](https://github.com/wuxinmao2008/VsDebugMcp)
[![.NET Supported](https://img.shields.io/badge/.NET-8.0%20%7C%20Framework%204.7.2-512BD4.svg?logo=dotnet)](https://github.com/wuxinmao2008/VsDebugMcp)
[![Tests](https://img.shields.io/badge/tests-349%20passed-brightgreen.svg?logo=githubactions)](https://github.com/wuxinmao2008/VsDebugMcp/actions)
[![License](https://img.shields.io/github/license/wuxinmao2008/VsDebugMcp?color=orange)](LICENSE.txt)

Visual Studio (VS 2017 ~ VS 2026 / VS 15.x ~ 18.x) MCP integration using a shared out-of-process Host and an in-process VSIX Bridge.

## Architecture

```text
VS Code / MCP client
	-> Streamable HTTP at http://127.0.0.1:43260
	-> one shared VsDebugMcp.Host per Windows user
	-> vsInstanceId registry and router
	-> per-instance current-user Named Pipe RPC
	-> Visual Studio VSIX Bridge (VS 2017 ~ VS 2026)
```

The extension provides full backwards and forwards compatibility spanning **Visual Studio 2017, 2019, 2022, and 2026**:
- **VS 2022 ~ VS 2026 (64-bit)**: Packages a `win-x64` Framework-Dependent Host reusing Visual Studio's bundled .NET 8 runtime (or system .NET 8).
- **VS 2017 ~ VS 2019 (32-bit)**: Leverages the system's global .NET 8 Desktop Runtime with intelligent version sensing and zero-wait InfoBar installation guidance.
- MCP clients communicate via standard HTTP and do not launch the Host or need its installation path.

Each Visual Studio process registers a session identity derived from its PID and process start time. Tools may omit `vsInstanceId` when one instance is registered; when multiple instances are registered, callers must select one explicitly.

## Current capabilities

### Solution, Project & Build Context
- `vs_health` — MCP server and Visual Studio bridge connectivity check
- `vs_capabilities` — Active IDE capability discovery
- `vs_list_instances` / `vs_find_instances` — Multi-instance Visual Studio management
- `vs_get_projects_in_solution` — Solution structure and project discovery
- `vs_get_files_in_project` — Comprehensive project source file tree and C++ filters
- `vs_run_build` — Asynchronous IDE build execution
- `vs_get_build_status` — Build task state polling
- `vs_cancel_build` — Active build cancellation
- `vs_get_errors` — Error list diagnostics extraction with resilient dual-track Build Output fallback
- `vs_get_output_window_logs` — Raw Build Output and IDE pane logs

### Debugger Launch, Control & Diagnostics
- `vs_debugger_start` — Programmatic F5 launch with smart landing break detection
- `vs_debugger_get_info` — Debugger mode, active process, thread, and break reason
- `vs_debugger_set_breakpoints` — Source line breakpoint management with conditional (`whenTrue`/`whenChanged`) and hit count filtering
- `vs_debugger_get_threads` — Multi-thread diagnostic snapshot inspection
- `vs_debugger_get_call_stack` — Call stack capture upon pause/breakpoint
- `vs_debugger_get_locals` — Arguments and local variables inspection
- `vs_debugger_get_exception_info` — Deep exception inspection on break mode (CLR type, message, HResult, and stack trace)
- `vs_debugger_evaluate_expr` — Single expression evaluation with timeout protection
- `vs_debugger_evaluate_expressions` — Single-RPC batch expressions evaluation
- `vs_debugger_step_over` / `step_into` / `step_out` — Stepping execution control
- `vs_debugger_continue` / `pause` / `stop` — Session continuation, pause, and termination
- `vs_debugger_freeze_thread` / `thaw_thread` — Precise thread suspension and resumption during pause
- `vs_debugger_set_next_statement` — Dynamic instruction pointer repositioning without recompilation

### Process Attach & Module Diagnostics (Phase 3C)
- `vs_debugger_get_processes` — Local process enumeration with debugger attachment eligibility
- `vs_debugger_attach_process` — Programmatic debugger attach to running processes by PID
- `vs_debugger_detach` — Graceful debugger detachment leaving processes running
- `vs_debugger_get_modules` — Loaded module enumeration with symbol load status (PDB), file paths, and memory addresses

### Active Context & Editor Navigation (Phase 4A & 4B)
- `vs_get_active_document` — Foreground active editor document inspection with dirty flag, language, line count, cursor position, and text selection
- `vs_navigate_to` — Smooth navigation to files with precise line/column positioning
- `vs_get_solution_configurations` — Solution configuration and platform discovery
- `vs_set_solution_configuration` — Solution configuration and platform activation (Debug <-> Release, x64, etc.)

### Advanced Debugger Controls & Breakpoint Lifecycle (Phase 4C & 5A)
- `vs_debugger_freeze_thread` / `vs_debugger_thaw_thread` — Precise thread suspension and resumption
- `vs_debugger_set_next_statement` — Instruction pointer repositioning during break mode
- `vs_debugger_list_breakpoints` — Structured inspection of all breakpoints in the solution
- `vs_debugger_clear_breakpoints` — Guarded breakpoint removal (all, per-file, or by ID)
- `vs_debugger_toggle_breakpoint` — Independent breakpoint enable/disable toggling

### Multi-Pane Output & Diagnostics (Phase 5B)
- `vs_get_output_panes` — Enumeration of all Output Window panes (Build, Debug, custom panes)
- Enhanced `vs_get_output_window_logs` with standard Debug pane support (`qDebug()`, `OutputDebugString`)
- Smart optimization warnings on Release variables (`variable_optimized_in_release`)

### Mixed-Mode Engines & Solution Process Auto-Attach (Phase 5C)
- `vs_debugger_find_solution_processes` — Auto-discovery of running processes matching solution projects
- `vs_debugger_auto_attach` — One-click batch auto-attachment for solution processes
- `vs_debugger_attach_process` with explicit mixed-mode `engines` parameter (`Native`, `Managed`)

### Aggregated Diagnostic Snapshot, Post-Mortem DMP, Disassembly & Memory Reading (Phase 5D & Phase 8B)
- `vs_debugger_get_snapshot` — Atomic, single-call capture of full debugging context (process, thread, stack, locals, exception details, debug logs)
- `vs_debugger_get_exception_info` — Deep exception inspection across live sessions and Minidump (`.dmp`) `ExceptionStream` (exception code `0xC0000005`, access operation `read`/`write`, faulting virtual address)
- `vs_debugger_read_memory` — Multi-tier virtual memory inspection across live Win32 `ReadProcessMemory`, Minidump `Memory64ListStream`/`MemoryListStream`, and debugger pointer evaluation fallback (with HexDump, Base64, `displayFormat: "pointers"` 64-bit pointer table with module/export annotations, and `displayFormat: "utf16"` full-buffer UTF-16LE scan)
- `vs_debugger_get_disassembly` — Native assembly instruction inspection around any address or call stack frame, prioritizing `minidump_stream`/live memory with Iced decoding, automatic call target `Module!Export` annotations, and `instructionsBefore` synchronization
- `vs_debugger_resolve_symbol` — Lightweight virtual address resolver returning module, offset, and nearest PE Export Table symbol (with C++ demangling) for stripped DLLs without PDBs
- `vs_debugger_load_symbols` — Dynamic PDB symbol path registration via `IVsDebuggerSymbolSettingsManager120A` and live module symbol reload
- `vs_run_build` — Solution-wide or targeted single-project (`projectName`) build with `action` (`build` / `rebuild` / `clean`) across MSBuild and CMake tracks

### Multi-Thread Switching, Deadlock Triage & Typed Memory Inspection (Phase 8E)
- `vs_debugger_get_all_threads_call_stacks` — Full thread call stack overview (WinDbg `~*k` equivalent) with built-in waiting heuristics and deadlock suspect detection (`isDeadlockSuspect`)
- `vs_debugger_switch_thread` — Dynamic switching of current active debugger thread (WinDbg `~[tid]s` equivalent)
- `vs_debugger_read_memory_typed` — High-level typed memory inspection supporting DWORD, QWORD, ASCII (`da`), Unicode (`du`), pointer chains (`->`), and multi-level dereferencing
- WinDbg-style address resolution — Full support for `Module!Func+Offset` and `Module+Offset` expressions across disassembly and memory inspection tools
- Transient thread context penetration — `threadId` parameter across `vs_debugger_get_locals`, `vs_debugger_evaluate_expr`, `vs_debugger_evaluate_expressions`, and `vs_debugger_get_disassembly` with automatic context restoration

### Agent Interactive Feedback & Diagnostic Reporting (Phase 5E)
- `vs_report_mcp_issue` — Agent-driven tool friction and bug reporting with DLP privacy filtering, local audit markdown export, and prefilled GitHub Issue creation

### Modern CMake & CTest Subsystem (Phase 7A, 7B, 7C)
- `vs_get_projects_in_solution` & `vs_get_files_in_project` — Native CMake workspace detection (`CMakeLists.txt`), full recursive file tree traversal, and build artifact filtering (`.vs`, `out`, `build`).
- `vs_get_solution_configurations` & `vs_set_solution_configuration` — CMake configure presets discovery (`CMakePresets.json` / `CMakeUserPresets.json`) and active preset dynamic switching with debugging interlock.
- `vs_run_build`, `vs_get_build_status`, `vs_cancel_build` — Dual-track CMake/Ninja build driving via bundled Visual Studio tools (`VsDevCmd.bat`, `cmake.exe`, `ninja.exe`), live streaming to Output Window "Build" pane.
- `vs_get_tests`, `vs_run_tests`, `vs_get_test_run_status`, `vs_cancel_test_run` — CTest test suite discovery (`--show-only=json-v1`), async execution with regex filtering, JUnit XML result parsing, process cancellation, and "Test" pane streaming.
- `vs_debugger_start` — CMake target executable launch (`target`, `arguments`, `workingDirectory`) with native C++ debugger attached (`VsShellUtilities.LaunchDebugger`).
- `vs_debug_test_by_id` — Direct CTest test execution under native debugger with breakpoint capture.

### Client Onboarding & Ecosystem Guide (Phase 4D)
- Native Visual Studio top-level menu: **`Extensions (扩展) -> VsDebugMcp`**
- Interactive WPF Configuration Guide with presets for **VS Code**, **Cursor**, **Claude Desktop**, **Antigravity**, and **Codex/Windsurf**
- Clear **Global vs. Local (Workspace)** scope differentiation with one-click clipboard copying
- Strictly zero-intrusion: 100% human-controlled, never modifies user configuration files automatically

### In action

![VS Code Agent using VsDebugMcp](assets/screenshot_01.png)

## Projects
 
- `src/VsDebugMcp.Protocol` — shared IPC contracts, framing, instance identity and error model; targets `net8.0` and `netstandard2.0`.
- `src/VsDebugMcp.Host` — framework-dependent .NET 8 Streamable HTTP MCP Host, instance registry and Named Pipe Bridge client.
- `src/VsDebugMcp.Vsix.Shared` — explicit C# Shared Project (`.shproj`) housing 100% of IDE Provider logic, diagnostics and bridge communication without generating any additional DLL overhead.
- `src/VsDebugMcp.Vsix` — 64-bit VSSDK Bridge packaging project targeting Visual Studio 2022 (v17.x) and Visual Studio 2026 (v18.x).
- `src/VsDebugMcp.Vsix.2019` — 32-bit (x86/AnyCPU) VSSDK Bridge packaging project targeting Visual Studio 2017 (v15.x) and Visual Studio 2019 (v16.x).

## VS Code configuration

```json
{
	"servers": {
		"vs-debug-mcp": {
			"type": "http",
			"url": "http://127.0.0.1:43260"
		}
	},
	"inputs": []
}
```

The Host listens only on IPv4 loopback. If port `43260` is occupied, startup fails safely and does not select another port or terminate the occupying process.

## Lifecycle

- A loaded VSIX probes the current-user Host control pipe.
- If no compatible Host is running, the VSIX starts the packaged Host.
- Every Visual Studio instance has an independent Bridge pipe.
- The VSIX sends a heartbeat every 5 seconds.
- The Host removes an instance after 15 seconds without a heartbeat.
- The Host exits immediately after the final registered instance is removed.

## Build

Use the VS Code tasks:

- `build: managed` — Builds `VsDebugMcp.Host`
- `build: vsix` — Builds the primary 64-bit VSIX in Debug mode
- `build: vsix: release` — Builds the primary 64-bit VSIX in Release mode
- `build: vsix: 2019` — Builds the 32-bit VSIX for VS 2017 / 2019
- `build: vsix: all` — Simultaneously cross-compiles VSIX packages for all supported IDE editions
- `build: all` — Builds managed host and primary VSIX
- `deploy: vsix` — Deploys the VSIX to the Experimental Instance

All VSIX projects can be cross-compiled cleanly using the Visual Studio 2026 (VS 18.x) MSBuild installation on developer and CI machines without requiring local installations of older IDEs. Ordinary builds do not deploy the extension. Deployment requires closing the relevant Visual Studio instance and running `deploy: vsix` explicitly.

## Validation status

- Automated unit tests: 349/349 PASS (100% across Protocol and Host test suites: 136 Protocol [68 net8.0 + 68 net472], 213 Host).
- Multi-target packaging verification: Both `VsDebugMcp.Vsix.vsix` (64-bit, ~8.2MB) and `VsDebugMcp.Vsix.2019.vsix` (32-bit, ~7.8MB) package cleanly with embedded framework-dependent Host executables.
- End-to-end online acceptance: Verified in Visual Studio 2026 (VS 18.x) Experimental Instance across the full MCP client → HTTP Host (`127.0.0.1:43260`) → instance router → Named Pipe → VSIX Bridge path across traditional Solutions, modern CMake workspaces, 71-thread complex deadlock post-mortem crash dumps (`LabVIEW (2).DMP`), and Native C++/Qt/CUDA toolchain debug sessions with evaluated MSBuild environment injection.
- Verified capability domains: Solution & CMake workspace structure, file tree discovery, IDE build lifecycle & raw output capture, CMakePresets switching & CMake/Ninja dual-track builds, Debugger F5 launch / target binary launch / break detection / stepping / locals / multi-thread inspection & thread switching / expression evaluation / typed memory reading / deadlock triage / C++ MSBuild debug environment & Qt path evaluation, and Test Explorer & CTest discovery / execution / status polling / cancellation / test-driven debugging with smart break landing.

## Security and Agent Guardrails

VsDebugMcp exposes low-level IDE control, build automation, and native debugger capabilities. Security is designed with defense-in-depth from the ground up:

### Built-in Core Protections
- **Local-Only Loopback**: MCP HTTP is bound strictly to `127.0.0.1:43260`. Remote network interfaces or external network access are completely disabled.
- **OS-Level Access Control (ACL)**: Host control and Bridge Named Pipes are restricted strictly to the current Windows user identity (`PipeSecurity`), preventing cross-user eavesdropping or local privilege escalation.
- **Side-Effect Free by Default**: Sensitive tools like `vs_debugger_evaluate_expr` enforce `allowSideEffects: false` by default, preventing the debugger from executing state-mutating functions or destructive code during expression evaluation.
- **Continuous SAST & CodeQL Audit**: The repository is continuously analyzed via GitHub CodeQL (Security-Extended suite) to verify taint-tracking dataflows, eliminate Path Traversal risks (CWE-22), guard Win32 native memory handles (CWE-119/CWE-404), and ensure strict input bounds across all MCP tool parameters.
- **Privacy & DLP Protection**: Logs and feedback tools (`vs_report_mcp_issue`) enforce proactive Data Loss Prevention (DLP) circuit breaking. Request payloads, credentials, PAT tokens, private keys, environment variables, and unmasked user paths are strictly blocked from leaving the local machine.
- **Non-Destructive Port Handling**: The Host never forcibly terminates unknown third-party processes during port conflicts; it reports a graceful error instead.

### Tool Risk Classification & Guardrail Profiles
For enterprise environments, autonomous multi-agent setups, or users pairing VsDebugMcp with runtime firewalls like **[HOL Guard](https://github.com/hashgraph-online/hol-guard)** or MCP proxy gateways, we categorize our 62 tools into three risk tiers:

| Tier | Policy Recommendation | Capabilities | Description |
| :--- | :---: | :--- | :--- |
| 🟢 **Safe / Read-Only** | **Allow** | `vs_health`, `vs_capabilities`, `vs_get_errors`, `vs_get_output_window_logs`, `vs_get_output_panes`, `vs_get_projects_in_solution`, `vs_get_files_in_project`, `vs_get_active_document`, `vs_get_solution_configurations`, `vs_get_tests`, `vs_get_test_run_status`, `vs_debugger_get_info`, `vs_debugger_get_threads`, `vs_debugger_get_call_stack`, `vs_debugger_get_all_threads_call_stacks`, `vs_debugger_get_locals`, `vs_debugger_get_exception_info`, `vs_debugger_get_modules`, `vs_debugger_get_processes`, `vs_debugger_get_snapshot`, `vs_debugger_list_breakpoints`, `vs_debugger_get_disassembly`, `vs_debugger_get_registers`, `vs_debugger_get_crash_summary`, `vs_debugger_dump_pointers`, `vs_debugger_query_memory`, `vs_debugger_resolve_symbol` | Zero side-effects; pure inspection of source code, errors, compiler outputs, registers, threads, and debugger states. |
| 🟡 **Stateful / Safe-Write** | **Allow / Auto** | `vs_run_build`, `vs_cancel_build`, `vs_set_solution_configuration`, `vs_run_tests`, `vs_cancel_test_run`, `vs_navigate_to`, `vs_debugger_open_dump`, `vs_debugger_set_breakpoints`, `vs_debugger_toggle_breakpoint`, `vs_debugger_clear_breakpoints`, `vs_debugger_switch_thread`, `vs_debugger_start`, `vs_debugger_continue`, `vs_debugger_pause`, `vs_debugger_stop`, `vs_debugger_step_over`, `vs_debugger_step_into`, `vs_debugger_step_out`, `vs_debugger_freeze_thread`, `vs_debugger_thaw_thread`, `vs_debugger_load_symbols`, `vs_report_mcp_issue` | Alters IDE session state (builds, breakpoints, test runs, stepping, dump opening, thread switching), but actions are standard development operations and easily inspectable. |
| 🔴 **Sensitive / Risk-Control** | **Ask (Human Confirmation)** | `vs_debugger_evaluate_expr` (with `allowSideEffects: true`), `vs_debugger_evaluate_expressions`, `vs_debugger_attach_process`, `vs_debugger_auto_attach`, `vs_debugger_set_next_statement`, `vs_debugger_read_memory`, `vs_debugger_read_memory_typed` | Capable of executing native code via evaluation side-effects, mutating execution flow, attaching to external OS processes, or dumping raw memory addresses. |

### Using with HOL Guard / MCP Firewalls
If you use [HOL Guard](https://github.com/hashgraph-online/hol-guard) or a similar agent security harness to supervise Claude Code, Cursor, or Gemini CLI, you can place it in front of `VsDebugMcp` and configure an `ask` policy for high-risk debugger actions:

```yaml
# Example HOL Guard / MCP Proxy policy snippet for VsDebugMcp
rules:
  # Automatically allow all read-only diagnostic tools
  - tool: "vs_get_*"
    action: "allow"
  - tool: "vs_debugger_get_*"
    action: "allow"

  # Standard developer workflows: allow builds, stepping, and tests
  - tool: "vs_run_build"
    action: "allow"
  - tool: "vs_run_tests"
    action: "allow"
  - tool: "vs_debugger_step_*"
    action: "allow"

  # Prompt developer for approval on sensitive operations
  - tool: "vs_debugger_attach_process"
    action: "ask"
  - tool: "vs_debugger_set_next_statement"
    action: "ask"
  - tool: "vs_debugger_evaluate_expr"
    action: "ask"
  - tool: "vs_debugger_read_memory"
    action: "ask"
```

## Release notes

See [CHANGELOG.md](CHANGELOG.md) for detailed version history and release notes.

## Acknowledgements & Ecosystem References

We would like to express our gratitude to the open-source community and pioneering IDE integrations, especially to:

- **[GitHub Copilot for Visual Studio](https://learn.microsoft.com/en-us/visualstudio/ide/visual-studio-github-copilot-extension)** by [GitHub](https://github.com/) & [Microsoft](https://www.microsoft.com/) — whose native in-IDE agent workflows (including the DebuggerAgent, test runner, and solution diagnostic flows) provided foundational capability taxonomy, domain interaction models, and interface design references for standardizing Visual Studio capabilities into open MCP tools.
- **[Qt Creator MCP Server](https://doc.qt.io/qtcreator/creator-how-to-mcp-server.html)** by [The Qt Company](https://www.qt.io/) — a pioneering IDE-native MCP implementation. Its modular subsystem provider architecture (organizing project, debugger, test, and editor capabilities into dedicated providers) and communication inspection patterns served as an essential architectural inspiration for designing VsDebugMcp.
- **[CodingWithCalvin/VS-MCPServer](https://github.com/CodingWithCalvin/VS-MCPServer)** by [Calvin Allen](https://github.com/CalvinAllen) and contributors — an excellent Visual Studio MCP extension for VS 2022/2026. Their transparent issue discussions, architecture evolutions, and battle-tested solutions for IDE concurrency, UI-thread deadlock prevention, and MSBuild/debugger edge cases provided valuable insights for this project. See [docs/ecosystem-reference-vs-mcpserver.md](docs/ecosystem-reference-vs-mcpserver.md) for our detailed ecosystem analysis and lessons learned.



