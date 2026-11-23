# Visual Studio 2026 MCP 项目整体蓝图

## 当前共识

- 目标：参考 Qt Creator MCP 插件，为 Visual Studio 全系列（VS 2017 ~ VS 2026 / VS 15.x ~ 18.x）提供类似能力，将 IDE 的构建、调试、测试、输出、项目/文件和代码搜索能力通过 MCP 暴露给外部 agent。

- 阶段：Phase 0 ~ Phase 8F 全部完成开发与在线实测闭环，62 个 MCP 工具全量就绪。已原生支持 CMake/CTest、Minidump 事后崩溃分析、无 PDB 导出表符号解析与栈回溯、多线程死锁透视(~*k)、活动线程切换、WinDbg 语法自适应、类型化指针链内存探测、以及 C++/Qt/CUDA 调试环境变量动态求值展开与 Win32 环境块无缝注入。全版本架构已覆盖 VS 2017 ~ VS 2026。

- 核心设计原则：**不重复提供 Agent 宿主已有的通用能力**（通用全盘搜索、通用读盘、修改文件行等交由 Agent 原生处理），集中提供 Visual Studio 独有的 IDE 上下文（项目工程树、构建生命周期、构建日志输出、调试器状态诊断）。

- 推荐主线：`Hybrid：OOP MCP Host + VSIX/VSSDK Bridge`。

- 工程架构演进：核心业务逻辑 100% 聚合于显式 C# 共享项目 `VsDebugMcp.Vsix.Shared.shproj`，以源码级直接注入编译，零额外运行时 DLL。分别由 `VsDebugMcp.Vsix` (VS 2022~2026 64-bit) 和 `VsDebugMcp.Vsix.2019` (VS 2017~2019 32-bit) 独立打包。

- 能力范围：构建/编译（整包或单项目 Build/Rebuild/Clean）、断点设置、调试状态/调用栈/表达式求值诊断、Minidump 异常流与内存流解析、CPU 寄存器提取、纯托管无符号反汇编透视、Dump 一键诊断与快捷载入、指针格式化转储、内存属性探测、动态 PDB 符号加载、输出窗口、项目工程与文件树、单元测试联动、进程虚拟内存透视、环境变量宏求值与注入。

- 运行边界：仅本机使用；VS Code 到共享 Host 使用固定 `http://127.0.0.1:43260` Streamable HTTP，Host 到 VSIX Bridge 使用当前用户 ACL 保护的实例级 Named Pipe RPC，不开放外部网卡或远程访问。

- 部署形态：发布 win-x64 框架依赖（Framework-Dependent）Host，VS 2022/2026 优先复用 Visual Studio 内置的 .NET 8 运行时；VS 2017/2019 借用系统全局 .NET 8 运行时（带深度版本识别与零等待 InfoBar 提示），整包体积严格控制在 ~8 MB。

- 多实例：同一 Windows 用户共享一个 Host；每个 Visual Studio 实例拥有独立 Bridge pipe，通过显式 `vsInstanceId` 路由。

## 里程碑演进与验收矩阵 (Milestones Matrix)

> 📌 **注**：各版本的具体发布更新日志统一维护于 [`CHANGELOG.md`](CHANGELOG.md)；各阶段深入的排查实录与测试数据请查阅对应的阶段验收报告。

| 阶段 (Phase) | 里程碑版本 | 核心能力交付摘要 | 详细验收报告 |
| :--- | :---: | :--- | :--- |
| **Phase 0** | v0.1.0 | OOP MCP Host 与 in-process VSIX Bridge 双向 IPC 骨架、实例生命周期与能力发现 | [Phase 0/2 POC 报告](docs/phase2-debugger-poc-report.md) |
| **Phase 1** | v0.1.4 | 最小 IDE 闭环：解决方案/项目文件树、构建生命周期驱动与输出窗口原始捕获 | [Phase 1 报告](docs/phase2-debugger-poc-report.md) |
| **Phase 2** | v0.1.7 | 基础调试生命周期：断点管理、中断捕获、单步步过/入/出、局部变量与批量表达式求值 | [Phase 2 报告](docs/phase2-debugger-poc-report.md) |
| **Phase 3** | v0.1.11 | 测试资源管理器集成与调试联动（Test Explorer / CTest）、进程附加与模块遍历 | [Phase 3 报告](docs/phase3-test-explorer-report.md) |
| **Phase 4** | v0.1.15 | 活动文档与光标导航、智能实例路由、生态配置自动生成与 Agent 防护增强 | [Phase 4 报告](docs/phase4a-active-context-report.md) |
| **Phase 5** | v0.1.20 | 工控混合模式（Native + CLR）自动附加、调试器日志分类读取、Agent 缺陷自动上报体系 | [Phase 5 报告](docs/phase5c-mixed-mode-auto-attach-report.md) |
| **Phase 7** | v0.1.23 | 现代 CMake 工作区深度支持：CMakePresets 解析与切换、双轨独立构建与 CTest 自动化 | [Phase 7 报告](docs/phase7c-cmake-debugging-and-ctest-report.md) |
| **Phase 8A~8D** | v0.1.27 | 原生 C++ 调试弹性、纯托管 Iced 反汇编、Minidump 异常崩溃全景透视与无符号逆向分析 | [Phase 8D 报告](docs/phase8d-low-level-debugging-and-dump-analysis-report.md) |
| **Phase 8E** | v0.1.28 | 多线程活动线程自由切换、全线程死锁全景透视 (~*k)、WinDbg 语法自适应与类型化指针链内存探测 | [Phase 8E 报告](docs/phase8e-thread-context-and-deadlock-analysis-report.md) |
| **Phase 8F** | v0.1.29 | C++/Qt/CUDA 调试环境变量动态展开、MSBuild 宏主动求值与 Win32 双 Null 标准环境块无缝注入 | [Phase 8F 报告](docs/phase8f-debug-environment-and-toolchain-injection-report.md) |

## 当前系统状态与能力全景 (v0.1.30.0)

当前 VsDebugMcp 已在 Visual Studio 2017 ~ 2026 全系列提供全量 **62 项 MCP 工具**，单元测试通过率 **363/363 PASS (100%)**。

### 核心能力子系统矩阵 (62 Tools)

1. **项目与工作区子系统 (8 项)**：
   - 解决方案与工程结构：`vs_get_projects_in_solution`, `vs_get_files_in_project`, `vs_get_active_document`, `vs_navigate_to`, `vs_get_solution_configurations`
   - 现代 CMake 工作区：`vs_cmake_get_presets`, `vs_cmake_set_preset`, `vs_cmake_build`
2. **构建与输出子系统 (4 项)**：
   - `vs_run_build`, `vs_get_build_status`, `vs_cancel_build`, `vs_get_output_window_logs`, `vs_get_errors`
3. **测试驱动调试子系统 (5 项)**：
   - `vs_get_tests`, `vs_run_tests`, `vs_get_test_run_status`, `vs_cancel_test_run`, `vs_debug_test_by_id`, `vs_ctest_run`
4. **运行态调试与多线程诊断子系统 (23 项)**：
   - 状态与断点：`vs_debugger_get_info`, `vs_debugger_set_breakpoints`, `vs_debugger_list_breakpoints`, `vs_debugger_clear_breakpoints`, `vs_debugger_toggle_breakpoint`
   - 执行控制：`vs_debugger_start` (支持自定义环境注入与宏求值), `vs_debugger_step_over`, `vs_debugger_step_into`, `vs_debugger_step_out`, `vs_debugger_continue`, `vs_debugger_pause`, `vs_debugger_stop`
   - 线程与死锁透视：`vs_debugger_get_threads`, `vs_debugger_switch_thread`, `vs_debugger_get_all_threads_call_stacks` (等效 WinDbg `~*k`)
   - 堆栈与变量探针：`vs_debugger_get_call_stack`, `vs_debugger_get_locals`, `vs_debugger_evaluate_expr`, `vs_debugger_evaluate_expressions`
   - 进程与模块：`vs_debugger_attach`, `vs_debugger_get_modules`, `vs_debugger_auto_attach`, `vs_debugger_get_logs`
5. **事后转储与底层逆向透视子系统 (10 项)**：
   - `vs_debugger_open_dump`, `vs_debugger_get_crash_summary`, `vs_debugger_get_registers` (支持 `frameIndex` 栈回溯), `vs_debugger_get_disassembly` (Dump 优先直读 `minidump_stream` + Iced + 调用目标导出符号注解), `vs_debugger_resolve_symbol` (无 PDB 导出表符号解析), `vs_debugger_read_memory` (支持 `pointers`/`utf16` 视图), `vs_debugger_read_memory_typed` (指针链与类型化), `vs_debugger_dump_pointers` (WinDbg dps), `vs_debugger_query_memory` (WinDbg !address), `vs_debugger_load_symbols`
6. **基础设施与自省 (2 项)**：
   - `vs_health`, `vs_report_issue`, `vs_get_system_info`

### 自动化与部署状态

- Protocol 跨框架测试：`144/144` PASS（72 net8.0 + 72 net472）。
- Host 全量协议与路由测试：`219/219` PASS。
- 自动化测试通过率：**363/363 PASS (100%)**。
- 双架构双包编译：`VsDebugMcp.Vsix` (VS 2022~2026 64-bit, ~8.2MB) 与 `VsDebugMcp.Vsix.2019` (VS 2017~2019 32-bit, ~7.8MB)。

## 核心依据

- Qt Creator MCP 已验证 IDE 内嵌/桥接 MCP 的产品形态：插件启用后提供本机 MCP server，工具按 project/debugger/autotest/cppeditor 等子系统注册，并提供 inspector、settings、log capture。

- VS Copilot 日志显示 MS GHCP 已经采用 `devenv + DevHub/OOP` 混合架构：`devenv` 承载 IDE 状态集成，`DevHub`/ServiceHub 负责模型调用、MCP 聚合和 tool definitions。

- VS Copilot 日志显示内部已有类似能力：`get_errors`、`file_search`、`get_files_in_project`、`get_projects_in_solution`、`run_build`、`get_output_window_logs`、`read_file`、`get_tests`、`run_tests`。

- VS Copilot DebuggerAgent 日志显示调试能力被拆为 `DebuggerContextProvider`、`IssueContextProvider`、`DebuggerAgent`，并出现 `debugger_evaluate_expr`、`debugger_evaluate_expressions`、疑似 `get_debugging_info`。

- Visual Studio 官方扩展模型显示：`VisualStudio.Extensibility` 适合 OOP/现代 .NET 扩展，VSSDK/in-proc 适合访问调试器、输出窗口、错误列表等深层 IDE 服务，官方也支持 hybrid 模式补齐 API 缺口。

## 技术选型

| 层级 | 选型 | 理由 |

|---|---|---|

| MCP 协议 | 标准 MCP tools/resources | 保持外部 agent 兼容，不把接口锁死为自定义 REST。 |

| MCP SDK | .NET / C# MCP SDK | 与 VSIX、Visual Studio、ServiceHub 生态一致。 |

| MCP Host | OOP standalone .NET 进程 | 避免在 `devenv` 中承载长生命周期网络服务。 |

| VS Bridge | VSIX Bridge | 负责访问当前 VS 实例、解决方案、调试器、输出窗口等 IDE 状态。 |

| 高层 VS 能力 | `VisualStudio.Extensibility` | 适合项目、构建、启动等较现代 API。 |

| 深层 VS 能力 | VSSDK / COM services | 用于调试器、错误列表、输出窗口等深层能力。 |

| MCP Client Transport | Streamable HTTP over IPv4 loopback | VS Code 只需固定 `http://127.0.0.1:43260`；不需要 command、Host 路径或动态端口发现。 |

| Host ↔ VSIX IPC | 每实例独立 Named Pipe RPC | 保留现有协议与进程隔离，同时支持多个 VS 实例。 |

| Host 部署 | VSIX 内置 `win-x64` self-contained | 用户无需单独安装 Host 或 .NET Runtime。 |

| VSIX 项目形态 | SDK-style VSIX | 适配 VS 18.x，项目结构更现代。 |

| 安全模型 | 工具分级 + 确认 + 审计 + 脱敏 | 覆盖表达式求值、attach、写文件、命令执行等风险。 |

## 总体架构

```text

MCP Client / Agent

  └─ Streamable HTTP at 127.0.0.1:43260

    └─ shared VsMcpHost (OOP / self-contained .NET)

          ├─ ToolRegistry

          ├─ CapabilityDiscovery

      ├─ VisualStudioInstanceRegistry

      ├─ BridgeRouter

          ├─ SessionHandleStore

          ├─ PolicyAndAudit

      └─ VsBridgeClient per vsInstanceId

        └─ per-instance Named Pipe RPC

          └─ Visual Studio VSIX Bridge instance

                      ├─ ExtensibilityProvider

                      ├─ VssdkProvider

                      ├─ BuildProvider

                      ├─ DebuggerProvider

                      ├─ OutputProvider

                      ├─ ErrorListProvider

                      ├─ TestExplorerProvider

                      ├─ ProjectProvider

                      └─ FileSearchProvider

```

## 共享 Host 与多实例规则

- Host 按当前 Windows 用户保持单例，由任意已启用的 VSIX 实例确保启动。

- 每个 VSIX 使用 `PID + process start time` 生成会话级 `vsInstanceId`，并注册实例级 Bridge pipe。

- 新增 `vs_list_instances` 与 `vs_find_instances`；查找支持实例 ID、PID、solution 名称和完整路径。

- 只有一个活动实例时，实例绑定工具允许省略 `vsInstanceId`；存在多个实例时必须显式指定，禁止依赖 MCP transport session 保存默认实例。

- VSIX 每 5 秒发送心跳；Host 在 15 秒无心跳后移除僵尸实例。

- 最后一个 VS 实例注销或超时清理后，Host 立即优雅退出；下次 VSIX 加载时重新启动。

- VSIX 配置页首版提供启用、自动启动和日志级别设置，并显示 Host、pipe URL、实例列表和连接诊断；不允许修改 Host 路径、pipe 名或 ACL。

## Provider 分层

### Function Providers

- `BuildFunctions`

  - `vs_run_build`

  - `vs_get_build_status`

  - `vs_get_errors`

- `ProjectFunctions`

  - `vs_get_projects_in_solution`

  - `vs_get_files_in_project`

- `OutputFunctions`

  - `vs_get_output_window_logs`

  - `vs_get_build_output`

- `ContextFunctions`

  - `vs_read_file`

  - `vs_file_search`

- `TestExplorerFunctions`

  - `vs_get_tests`

  - `vs_run_tests`

  - 测试调试后置

- `DebuggerFunctions`

  - `vs_debugger_get_info`

  - `vs_debugger_evaluate_expr`

  - `vs_debugger_evaluate_expressions`

  - `vs_debugger_get_threads`

  - `vs_debugger_get_call_stack`

  - `vs_debugger_set_breakpoints`

- `FileEditFunctions`

  - `vs_create_patch`

  - `vs_apply_patch`

  - `vs_edit_file`

  - `vs_edit_files`

  - 高风险，后置

### Context Providers

- `DocumentContextProvider`

- `OutputContextProvider`

- `DebuggerContextProvider`

- `SymbolContextProvider`

- `DiagnosticContextProvider`

- `WorkspaceContextProvider`

- `DiagnosticsContextProvider`

  - 聚合 build errors、runtime exceptions、debug stopped reason、output logs。

### Safety / Policy

- `ToolAvailabilityPolicy`

- `DangerousOperationConfirmation`

- `AuditLog`

- `SensitiveValueRedaction`

- `SessionOwnership`


## 安全边界与运行时防卫

- **仅限本机访问**：Streamable HTTP 绑定在 `127.0.0.1:43260`，不开放外网接口。

- **操作系统级 ACL 保护**：Host 与 Bridge 管道采用基于当前 Windows 登录凭据的 Named Pipe ACL，杜绝跨用户提权。

- **无副作用求值保护**：表达式求值工具默认强制开启 `allowSideEffects: false`，拦截有状态变更的求值调用。

- **并发互斥与执行锁**：单实例调试控制与测试运行设置互斥锁（`_executionLock`），拦截并发冲突。

- **瞬态线程上下文自愈**：带 `threadId` 的单次求值与检查在 `finally` 块中严格恢复原活动线程上下文。

- **审计日志**：结构化记录工具调用，过滤 token 与环境敏感数据。

## 状态与 Handle 模型

MCP 2026 规范弱化 transport session，因此调试状态由显式句柄全程追踪：

- `vsInstanceId`：多 VS 实例路由

- `debugSessionId`：当前调试会话

- `threadId`：线程 ID

- `frameId`：调用栈帧号

- `buildTaskId`：构建任务句柄

- `testRunId`：测试运行句柄

## 已落盘参考资料与阶段验收报告

- [visual-studio-2026-mcp-research.md](docs/visual-studio-2026-mcp-research.md)

- [technical-route-comparison.md](docs/technical-route-comparison.md)

- [vs-copilot-log-analysis.md](docs/vs-copilot-log-analysis.md)

- [vs-copilot-debugger-log-analysis.md](docs/vs-copilot-debugger-log-analysis.md)

- [vs2026_copilot.md](docs/vs2026_copilot.md)

- [phase5-mixed-mode-qt-plc-debugging-blueprint.md](docs/phase5-mixed-mode-qt-plc-debugging-blueprint.md)

- [phase5a-callstack-breakpoints-report.md](docs/phase5a-callstack-breakpoints-report.md)

- [phase5b-configuration-output-panes-report.md](docs/phase5b-configuration-output-panes-report.md)

- [phase5c-mixed-mode-auto-attach-report.md](docs/phase5c-mixed-mode-auto-attach-report.md)

- [phase5d-snapshot-memory-read-report.md](docs/phase5d-snapshot-memory-read-report.md)

- [phase5e-agent-feedback-reporting-report.md](docs/phase5e-agent-feedback-reporting-report.md)

- [phase7a-cmake-workspace-report.md](docs/phase7a-cmake-workspace-report.md)

- [phase7b-cmake-presets-and-build-report.md](docs/phase7b-cmake-presets-and-build-report.md)

- [phase7c-cmake-debugging-and-ctest-report.md](docs/phase7c-cmake-debugging-and-ctest-report.md)

- [phase8a-native-debugging-resilience-report.md](docs/phase8a-native-debugging-resilience-report.md)

- [phase8b-minidump-and-disassembly-report.md](docs/phase8b-minidump-and-disassembly-report.md)

- [phase8c-test-execution-resilience-report.md](docs/phase8c-test-execution-resilience-report.md)

- [phase8d-low-level-debugging-and-dump-analysis-report.md](docs/phase8d-low-level-debugging-and-dump-analysis-report.md)

- [phase8e-thread-context-and-deadlock-analysis-report.md](docs/phase8e-thread-context-and-deadlock-analysis-report.md)

- [phase8f-debug-environment-and-toolchain-injection-report.md](docs/phase8f-debug-environment-and-toolchain-injection-report.md)

## 下一阶段演进展望

当前状态：Phase 0 ~ Phase 8F 全部完成，版本已迭代至 **v0.1.30.0**，全量提供 **62 个 MCP 工具**，跨 `.NET 8` 和 `.NET Framework 4.7.2` 的 **363 项单元测试 100% PASS**。

后续演进主要聚焦于高价值生态与高级调试拓展：

1. **工控与 Qt 复合对象深层透视**：Qt 对象属性树递归探测、信号与槽（Signal-Slot）动态连接关系透视。

2. **多进程跨进程断点时序追踪**：针对客户端/服务进程、主进程/插件子进程间 IPC 调用的跨进程断点时序追踪。

3. **CI/CD 无人值守崩溃分析集成**：进一步封装针对事后 Minidump 的一键自动化诊断脚本与 Agent 交互链路。

