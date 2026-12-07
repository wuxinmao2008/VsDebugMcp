# Changelog

All notable changes to the "VsDebugMcp" extension will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.32.0] - 2026-12-07

### Fixed (P0)
- **全局未知参数校验 (`UnknownParameterValidationFilter`)**:
  - 在 Host 层通过 `CallToolFilter` 对所有 MCP 工具统一校验入参名称；传入未声明参数（如误传 `length` 代替 `byteCount`）时直接返回 `invalid_argument` 并列出合法参数名，彻底杜绝静默忽略并走默认值的问题。
- **放宽内存读取上限并显式提示截断 (`vs_debugger_read_memory`)**:
  - 单次读取上限从 `4096` 字节提升至 `16384` 字节（16KB）；新增 `truncated` 字段，超上限或内存页/流边界截断时明确返回 `truncated: true` 及 `memory_read_truncated` / `partial_memory_read` 告警。
- **非顶层/托管帧求值稳定性与 Dump 误导提示修复 (`vs_debugger_evaluate_expr` / `vs_debugger_evaluate_expressions`)**:
  - 安全封装跨帧切换 (`TrySwitchToFrame`) 并为批量求值增加 UI 线程时间预算保护（`evaluation_timeout`），避免切帧 COM 异常或长耗时求值导致 `bridge_unavailable`。
  - 检测到 Dump 调试会话时屏蔽“切换 Debug 配置并重新编译”的本机源码提示，改为返回带当前栈帧语言上下文的 `dump_evaluation_unavailable` 告警。
- **混合模式调用栈 IP/SP 对齐修复 (`MixedStackAligner`)**:
  - 修复 `vs_debugger_get_call_stack` 直接用 DTE 混合栈下标索引原生 `StackWalk64` 栈帧导致的错位问题；正确跳过托管帧（含中文/无符号 GAC 程序集 `language: "未知"`）、`[Inline Frame]`/`[内联框架]` 及 `[托管到本机的转换]`/`[本机到托管的转换]` 伪帧，并拒绝将无效低地址或未映射地址（如 `0x113`、堆/JIT 地址）绑定到具名模块帧。

### Added & Enhanced (P1 & P2)
- **Host 侧高速内存搜索 (`vs_debugger_search_memory`, 工具 #64)**:
  - 新增 `MemorySearchService` 与 `MinidumpParser.TryEnumerateMemoryRegions`，由 Host 进程直接流式扫描 `.dmp`（`Memory64ListStream`/`MemoryListStream`）或只读扫描活进程内存（`VirtualQueryEx` + `ReadProcessMemory`），全程不阻塞 VS UI 线程。
  - 支持 `auto`/`uint64`/`uint32`/`utf8`/`utf16le`/`bytes`（含 `??` 通配符）模式与 `all`/`modules`/`non_module`/`heaps`/`0xSTART-0xEND`/模块名过滤。
- **无 PDB 时 PE 导出表正向解析 & 模块 PE/PDB 符号诊断**:
  - `PeExportResolver` 新增 `TryResolveExportAddress` 与 `TryReadPeDebugInfo`；`vs_debugger_resolve_symbol` 与 `vs_debugger_get_disassembly` 在无 PDB 时自动回退解析 `module!ExportName`。
  - `vs_debugger_get_modules` 新增返回 PE `peTimeDateStamp`、`peTimestampUtc`、CodeView `RSDS` `pdbGuid`/`pdbAge`/`pdbName`、`symbolStatus` 与 `symbolStatusDetail`。
- **并发 `threadId` 串行化无状态读取**:
  - 在 `DebuggerProvider` 中引入 `_threadContextLock` 对切线程/切帧类查询（`evaluate_expr`/`evaluate_expressions`/`get_locals`/`get_disassembly`/`get_registers`/`read_memory_typed`）互斥串行化，防止并行调用互相切乱活动线程。
- **Host 侧 ClrMD 托管诊断工具集（工具 #65-#68）**:
  - 在 `VsDebugMcp.Host` 集成 `Microsoft.Diagnostics.Runtime`（不增加 VSIX 体积与 VS 进程内依赖），新增 `vs_clr_dump_exceptions`、`vs_clr_dump_object`、`vs_clr_dump_heap_stats`、`vs_clr_gchandles` 四个 SOS 风格托管诊断工具。
- **非异常 / UI 弹窗 / Hang Dump 摘要兜底 (`vs_debugger_get_crash_summary`)**:
  - 缺少原生 `ExceptionStream` 时不再返回 `diagnostics_unavailable`，自动切换 `summaryKind: "hang_or_manual_dump"`，扫描阻塞在 `MessageBox`/`DialogBox`/锁等待的线程、汇总用户模块符号加载率，并通过 Host 侧 ClrMD 自动附带托管 `Exception` 摘要。
- **类型化字符串读取增强 (`vs_debugger_read_memory_typed`)**:
  - 新增 `DotNetMemoryParser`，支持 `dotnet_string`（`clr_string`，解析 x64/x86 `.NET System.String` 对象）及 `cstring` / `wstring` 别名。
- **单元测试与验收报告**:
  - 新增 `UnknownParameterValidationFilterTests`、`MixedStackAlignerTests`、`MemorySearchServiceTests`、`PeExportResolverTests`、`DotNetMemoryParserTests`、`ClrDiagnosticsServiceTests`，`McpToolSchemaTests` 工具数更新为 68 项；落盘实机验收报告 `docs/phase9-mixed-mode-dump-clrmd-acceptance-report.md`。

## [0.1.31.0] - 2026-11-28

### Added & Enhanced
- **Release Minidump 现场排查四项能力增强**:
  - **新增 PDB 通配符符号搜索 (`vs_debugger_search_symbols`, 工具 #63)**:
    - 新增 `PdbSymbolSearcher`（基于 `dbghelp.dll` 的 `SymInitializeW` / `SymLoadModuleExW` / `SymEnumSymbolsW`），支持 WinDbg 风格的 `module!*pattern*` 语法、大小写不敏感通配符与 C++ 反修饰名匹配，以及按 `data` / `function` / `all` 过滤。
    - 即使在 Release minidump 无法调用函数求值、且 VS 尚未加载符号的场景下，仍可结合 VS 符号路径与模块目录定位局部静态单例和全局变量虚拟地址，联动 `vs_debugger_read_memory_typed` 读取现场状态。
  - **多实例调试状态摘要 (`vs_list_instances` / `vs_find_instances`)**:
    - `VisualStudioInstanceDescriptor` 新增 `isDebugging`、`debugMode`（`design` / `run` / `break`）与 `debugTarget`（进程名或 `.dmp` 文件名），随心跳实时更新并支持 `vs_find_instances` 过滤，解决多开 VS 实例时的 `ambiguous_instance` 盲猜问题。
  - **全线程调用栈精简与空闲系统线程折叠 (`vs_debugger_get_all_threads_call_stacks`)**:
    - 新增 `compact` 与 `collapseIdleSystemThreads` 参数；开启后自动精简栈帧路径/语言字段，并将非当前焦点、无用户代码帧且无锁竞争/嵌套事件循环的系统等待线程按 `(waitingHeuristic, topFrame)` 折叠为 `collapsedThreadGroups` 摘要，大幅降低上下文 Token 占用。
  - **Qt 字符串与字节数组裸内存解析 (`vs_debugger_read_memory_typed`)**:
    - 新增 `QtMemoryParser`，支持 `qstring` / `qbytearray`（自动探测 Qt 5 `QArrayData*` 与 Qt 6 `QArrayDataPointer` 布局）以及显式 `qt5_qstring` / `qt6_qstring` / `qt5_qbytearray` / `qt6_qbytearray` 类型解析。
- **单元测试与联机验收**:
  - 新增 `QtMemoryParserTests` 与 `PdbSymbolSearcherTests`，并更新 `McpToolSchemaTests`（工具数校验更新为 63 项）。

## [0.1.30.0] - 2026-11-23

### Fixed & Added
- **Dump 无 PDB / 脱敏反汇编与符号解析增强**:
  - **修复 `vs_debugger_get_disassembly` 在 Dump 模式下定位不准的问题**：
    - 优先直接从 `minidump_stream`（或实时进程内存）读取机器码并用 Iced 反汇编，避免误读本机磁盘上版本不匹配的同名 DLL；仅当 dump 内存页缺失时回退至本地 PE + `dumpbin.exe`，并附带 `readSource` 与 `local_pe_fallback` 警告。
    - 修复 `frameIndex > 0` 时未正确切换栈帧地址的问题（结合 x64 栈回溯与 `FunctionName` 地址提取）。
    - 支持 `instructionsBefore` 前序指令边界同步，并自动解析 `call rel32`、`call [rip+disp32]` 及 IAT 跳转桩目标为 `; 模块名!导出符号`。
  - **栈帧上下文增强 (`vs_debugger_get_call_stack` & `vs_debugger_get_registers`)**：
    - 新增 `MinidumpStackWalker`（基于 `dbghelp!StackWalk64` 与 PE `.pdata` 异常处理表），在 `vs_debugger_get_call_stack` 的每帧中填充 `instructionPointer`、`stackPointer` 与 `returnAddress`。
    - `vs_debugger_get_registers` 新增可选 `frameIndex` 参数，支持在 Dump 模式下回溯指定栈帧的寄存器上下文。
  - **64 位内存阅读增强 (`vs_debugger_read_memory`)**：
    - 新增可选 `displayFormat` 参数：`'pointers'` 输出 8 字节小端指针表并自动标注模块偏移/导出符号；`'utf16'` 扫描整段内存中的所有连续可打印 UTF-16LE 字符串（支持跳过 `QStringData` 头部与短中文如 `"台板"`）；`'all'` 同时返回全部视图。
  - **新增轻量符号解析工具 (`vs_debugger_resolve_symbol`)**：
    - 新增 `PeExportResolver` 与 `vs_debugger_resolve_symbol` 工具，直接从内存/PE 导出表解析任意地址对应的 `{ module, offset, nearestExportSymbol, symbolOffset }`，并支持 C++ 修饰名反修饰（`UnDecorateSymbolName`）。
  - **减少上下文 Token 消耗 (`compact` 与智能排序)**：
    - `vs_debugger_get_call_stack` 与 `vs_debugger_get_modules` 新增 `compact: true` 选项，精简模块/文件路径与冗余字段。
    - `vs_debugger_get_modules` 默认按用户代码与非系统路径优先排序后再截断，确保业务模块排在最前。

## [0.1.29.0] - 2026-11-04

### Added
- **C++/Qt/CUDA 调试环境变量动态展开与 Win32 环境块无缝注入体系 (Phase 8F / 调试环境变量生态增强)**:
  - **调试环境变量自定义注入通道 (`vs_debugger_start` 协议增强)**:
    - 在 `DebuggerStartRequest` 与 `vs_debugger_start` MCP 工具中新增可选 `environment` 字典入参，允许外部 Agent 显式注入或覆盖调试目标进程的环境变量。
  - **VCProject MSBuild 宏主动求值与调试配置提取**:
    - 基于原生 COM `IDispatch` 反射（`Type.InvokeMember`）安全提取 `VCProject.ActiveConfiguration.DebugSettings`。
    - 强制调用 `vcConfig.Evaluate(...)` 对 `Command` (`$(TargetPath)`)、`WorkingDirectory`、`CommandArguments` 及 `Environment` (`LocalDebuggerEnvironment`) 中的 MSBuild 宏（如 `$(QtDllPath)`、`$(ProjectDir)`、`$(SolutionDir)`）进行求值展开，彻底杜绝无头/自动化调用下的宏字面量丢失问题。
    - 纯原生反射解耦对 `Microsoft.CSharp` / `dynamic` 运行时的依赖，免除 VS 版本锁并完全消除 CS0656 编译器限制。
  - **Qt/复杂生态感知增强与路径补齐 (Fall-through)**:
    - 针对包含 `QtSettings`、`QtMsBuild` 或引用 Qt 模块的工程，检测求值后的环境变量。
    - 若 `$(QtDllPath)` 求值为空或 PATH 缺失 Qt 运行时，自动探测系统环境中的 `QTDIR` / `QT_ROOT` / `QTDIR64` 并前置补齐至 `PATH`，同时替换未展开的 `$(QtDllPath)` 宏字面量。
  - **Win32 标准双 Null 环境块合成 (`DebugEnvironmentHelper`)**:
    - 严格遵循 Win32 `CreateProcess` 规范：以 devenv 宿主进程基准环境为底座，安全展开 `%PATH%` 等环境引用，合并工程求值环境与外部自定义环境，并按大小写不敏感键名排序组装为 `KEY=VALUE\0...KEY_N=VALUE_N\0\0`（双 Null 结尾）。
    - 显式传递至 `VsDebugTargetInfo.bstrEnv`，确保子进程完整继承基础系统环境并获得目标扩展 DLL 依赖。
  - **F5 活动工程默认注入与向下兼容**:
    - 在调用 `vs_debugger_start` 且未指定 target 时，若活动工程配置了调试环境变量或属于 Qt 工程，自动以求值后的可执行文件和完整环境块启动；非 C++ 项目则平滑走原生 VS 命令分发。
    - 提供 6 参数与 7 参数 `LaunchTargetAsync` 重载，100% 保持对 `TestExplorerProvider` 等已有模块的兼容。
  - **全量单元测试与跨框架验证**:
    - 新增 `DebugEnvironmentHelperTests.cs`，总单元测试数扩充至 **349 项**（Protocol: 136 项，Host: 213 项），跨 `.NET 8` 与 `.NET Framework 4.7.2` 全量 100% PASS。

## [0.1.28.0] - 2026-10-21

### Added
- **复杂死锁与多线程挂起转储深度诊断体系 (Phase 8E / Issue #7 闭环与 OnePassSdkNew 实战演进)**:
  - **活动线程自由切换 (`vs_debugger_switch_thread`, 工具 #59)**:
    - 原生暴露活动线程切换接口，支持在中断模式下将当前调试焦点显式切换到指定线程（`debugger.CurrentThread = targetThread`）。
    - 切换后后续所有未带显式线程参数的局部变量、表达式求值与反汇编自动面向目标线程，彻底打通非主线程上下文。
    - 结构化返回 `previousThreadId`、`currentThreadId`、`threadName`、`isAlive`、`suspendCount` 与顶层栈帧摘要。
  - **全线程死锁一键透视扫描 (`vs_debugger_get_all_threads_call_stacks`, 工具 #60，等效 WinDbg `~*k`)**:
    - 单次调用批量遍历并返回目标进程中全部线程的调用栈骨架，支持 `maxFramesPerThread` 与 `userCodeOnly` 智能过滤。
    - 自动化内置等待启发式诊断（Waiting Heuristics）：精准标识内核同步等待（`NtWaitForMultipleObjects` / `WaitForSingleObject`）、互斥锁竞争（`EnterCriticalSection` / `AcquireSRWLock`）、嵌套 Qt/模态事件循环（`QEventLoop::exec` / `QDialog::exec`）、UI 消息泵等待（`GetMessage`）及托管边界（`clr!CallDescr`）。
    - 智能输出 `deadlockWarnings`：当检测到某线程处于模态事件循环（如 `QDialog::exec`）而其他线程处于同步锁等待时，自动提示跨框架死锁风险，解决 `OnePassSdkNew` 混合宿主（LabVIEW/CLR + Qt Native）死锁定位痛点。
  - **WinDbg 风格与模块相对偏移地址自适应解析 (`TryResolveAddressExpression`)**:
    - 在地址解析引擎中全面支持 WinDbg 语法 `Module!Func+0xOffset`、`Module+0xOffset` 与 `Module!Func`（如 `PrintConfigDll!print+0x4aa2a`、`PrintConfigDll.dll+0x4aa2a`）。
    - 自动从目标进程模块表（`proc.Modules`）或 Minidump 模块流检索模块加载基址，动态换算为进程绝对虚拟地址，并在存在 PDB 时尝试自动转译为 VS C++ 上下文修饰语法 `{,,module.dll}symbol + offset`。
    - 彻底解除无符号/缺失 PDB 边界跳转时反汇编与内存读取的地址解析障碍。
  - **类型化与指针链内存透视 (`vs_debugger_read_memory_typed`, 工具 #61)**:
    - 在基础十六进制内存读取之上，扩展原生类型直接解析能力：
      - `ascii_string` / `da` (ANSI/GBK 字符串，自动根据 `\0` 截断)
      - `unicode_string` / `du` (UTF-16 宽文本)
      - `utf8_string`
      - `dword` / `qword` / `int32` / `int64` / `float` / `double`
      - `pointers` / `dps` (指针数组反查导出符号)
    - 原生支持指针链解引用语法（如 `0x7ffb1234->+0x18->+0x8` 或 `PrintConfigDll!g_ptr->+0x20`），多级跟踪指针偏移，极速探查 Qt 内部复杂对象与全局单例。
  - **核心单次检查工具的 `threadId` 瞬态上下文穿透**:
    - `vs_debugger_get_locals`、`vs_debugger_evaluate_expr`、`vs_debugger_evaluate_expressions` 与 `vs_debugger_get_disassembly` 全部扩展可选 `threadId` 入参。
    - 支持智能体直接指定目标线程进行单次变量提取、表达式求值或指令反汇编，执行完毕后安全自愈并恢复原线程上下文，免去重复全局切换的繁琐操作。
  - **工具矩阵扩展与自动化测试**:
    - MCP 工具总数扩充至 **61 项**。
    - 新增 `Phase8eProtocolTests.cs`，涵盖线程切换、死锁全线程摘要、指针链解引用、WinDbg 正则偏移换算等用例。
    - 全量单元测试（Host: 213 项，Protocol: 126 项）共 **339 项单元测试 100% PASS**。

## [0.1.27.0] - 2026-10-19

### Added
- **无符号与缺失 PDB 崩溃转储深度调试与底层逆向透视 (Phase 8D / Issue #6 改进与闭环)**:
  - **解耦式纯托管原生反汇编引擎 (`vs_debugger_get_disassembly`)**:
    - 引入纯托管 `Iced.Intel` x86/x64 高性能反汇编引擎，彻底解耦对本地目标 PE 二进制文件和外部 `dumpbin.exe` 工具链的依赖。
    - 当本地模块文件不可用或缺少调试信息时，直接从 Minidump 内存流或运行态目标进程的指令流中解码机器码字节，保障反汇编在任意脱机/跨机环境下的 100% 成功率。
  - **CPU 寄存器与上下文快照 (`vs_debugger_get_registers`, 工具 #54)**:
    - 原生暴露专用寄存器快照工具，支持结构化获取通用寄存器（RIP/EIP, RAX/EAX, RBX, RCX, RDX, RSI, RDI, RBP, RSP）、段寄存器（CS, DS, ES, FS, GS, SS）与标志位（RFLAGS/EFLAGS）。
    - 运行态优先走 Win32 原生线程上下文获取，Minidump 离线转储下自动解析 `MINIDUMP_EXCEPTION_STREAM` 的 `ThreadContext` 异常上下文或线程流上下文。
  - **崩溃转储一键总结与异常全景透视 (`vs_debugger_get_crash_summary`, 工具 #55)**:
    - 类似于 WinDbg `!analyze -v`，零依赖直接解析 Minidump，一次性输出崩溃原因、异常代码（如 `0xC0000005` 内存访问违规）、故障模块与加载基址、崩溃线程与异常指令地址、崩溃瞬间完整寄存器状态、以及崩溃点前后的精准原生汇编指令流。
  - **崩溃转储一键加载与调试挂载 (`vs_debugger_open_dump`, 工具 #56)**:
    - 支持通过 MCP 直接下发 DMP 文件路径，自动在 Visual Studio 中打开并启动事后转储调试会话，无需用户手动拖拽或通过文件菜单打开。
  - **指针链与符号反查格式化 (`vs_debugger_dump_pointers`, 工具 #57)**:
    - 提供类似 WinDbg `dps` / `dds` (Display Pointer with Symbol) 的内存指针扫描能力。
    - 自动以 4/8 字节为步长解析指定内存或栈地址区域中的数值，自动反查是否落在已知模块的代码段或数据段中并附带偏移计算（`Module+0xOffset`），辅助逆向分析虚函数表（vtable）或未知对象结构。
  - **内存属性与保护状态查询 (`vs_debugger_query_memory`, 工具 #58)**:
    - 提供类似 WinDbg `!address` / `VirtualQueryEx` 的内存区域属性探测。
    - 运行态基于 Win32 API 查询内存块的 BaseAddress、RegionSize、State (MEM_COMMIT/RESERVE)、Protect (PAGE_READWRITE/EXECUTE) 与 Type；Minidump 转储下自动在 Memory64List/MemoryList 内存流中定位对应范围。
  - **自动化测试**:
    - 新增 `MinidumpParserTests.cs` (Phase 8D 纯托管反汇编、Context 解析、CrashSummary、MemoryQuery 单元测试，net8.0 与 net472 双平台 106 个测试全部通过)。
    - 更新 `McpToolSchemaTests.cs`，验证全部 **58 个标准 MCP 工具**注册及参数契约无误。

## [0.1.26.0] - 2026-10-15

### Added
- **自动化测试闭环与通信/编码韧性加固 (Phase 8C / Issue #5 改进与修复)**:
  - **HTTP 请求头宽容中间件 (彻底解决 406 Not Acceptable)**:
    - 在 `VsDebugMcp.Host` 服务管道前置中间件，对未携带 `Accept`、携带 `*/*` 或仅带 `application/json` 的通用 HTTP 客户端请求，自动标准化补充为 `application/json, text/event-stream`，解决自动化脚本/Python urllib 默认请求被 406 拦截的问题。
  - **构建状态查询参数自适应 (`vs_get_build_status`)**:
    - 将 `buildTaskId` 参数变更为可选（`string? buildTaskId = null`）。当调用方缺省参数时，直接返回当前正在执行或最近一次完成的构建任务快照，避免外部客户端在轮询时因缺参报错。
  - **Windows 中文编码与子进程输出自适应 (解决 GBK vs UTF-8 乱码)**:
    - 针对 `SolutionBuildProvider` (CMake) 与 `TestExplorerProvider` (CTest) 中硬编码 `StandardOutputEncoding = Encoding.UTF8` 导致中文 Windows 下 MSVC/CTest 输出被破坏（如 `δõβ`、`\ufffd` 替换符）的根因，引入 `GetConsoleEncoding()` 动态采用系统 OEM 代码页 (CP936/GBK) 自适应解码。
  - **输出窗口 Tests 窗格原生支持与多语种容错 (`vs_get_output_window_logs`)**:
    - 原生支持 `source: "tests"`（同时涵盖 TestWindow GUID `B85579AA-8BE0-4C4F-A850-90902B317581` 与 `E8365304-9908-466D-9B5D-4C1F671C401B` 以及本地化名称 `"测试"`/`"tests"`）。
    - 对 `"build"` / `"生成"` 与 `"debug"` / `"调试"` 增加多语种名称和 GUID 兜底映射，防止中文 VS 下无法通过英文关键词定位窗格。
  - **测试执行结果附带原始 Console Output 透传与非标准测试适配 (`vs_run_tests` / `vs_get_test_run_status`)**:
    - 针对 QtTest、Catch2、GoogleTest 等在 VS Test Explorer 中可能不回填顶级结构化结果导致测试结果全归零的问题，在 `RunTestsResponse` 与 `TestRunStatusResponse` 中增加 `consoleOutput` 字段。
    - 在测试启动前自动记录 Tests 输出窗格初始偏移，测试运行中与结束时自动捕获增量控制台输出（CTest 捕获进程标准输出与错误流，MEF 捕获 Tests 窗格增量文本）。
    - 在同步等待模式（`waitForCompletion: true`）及轮询状态接口中自动携带完整的 `consoleOutput`。
    - 针对测试适配器未回填用例通过/失败数但输出中包含明显的 `FAIL!` (QtTest) / `[  FAILED  ]` (GoogleTest) / `Totals: ... failed` 时，引入状态启发式探测，自动纠正运行状态为 `Failed` 并标记失败，避免误判为全部通过。
  - **自动化测试**:
    - 新增 `HttpAcceptHeaderMiddlewareTests.cs`，更新 `McpToolSchemaTests.cs` 与 `InstanceProtocolTests.cs`，全量测试用例（Host: 196, Protocol: 48）全部通过。

## [0.1.25.0] - 2026-10-13

### Added
- **Minidump 事后调试、无符号汇编透视、动态符号加载与单工程构建增强 (Phase 8B / Issue #4 闭环)**:
  - **Minidump 异常流解析 (`vs_debugger_get_exception_info` / `vs_debugger_get_snapshot`)**:
    - 针对 `.dmp` 调试下输出窗格为空导致 `hasException: false` 的盲区，新增零依赖 `MinidumpParser.TryReadExceptionInfo` 直接解析 Minidump `ExceptionStream` (StreamType 6)。
    - 结构化返回异常码（如 `0xC0000005`）、异常类型名称（`EXCEPTION_ACCESS_VIOLATION`）、异常指令地址 `exceptionAddress`、崩溃线程 ID `faultingThreadId`、读写操作类型 `accessOperation` (`read`/`write`/`execute`) 与违规目标地址 `faultingAddress`。
  - **DMP 内存读取与多级降级 (`vs_debugger_read_memory`)**:
    - 修复 `.dmp` 会话中 `ProcessID = 0` 导致 `Win32 OpenProcess error 87` 失败的问题。
    - 实现三级内存读取架构：实时进程优先走 `win32_read_process_memory` ➔ DMP 文件走 `minidump_stream`（直接解析 `Memory64ListStream` Type 9 与 `MemoryListStream` Type 5）➔ 调试器表达式 `*(unsigned __int64*)` 求值兜底 (`debugger_eval`)。
    - 响应新增 `utf16Preview`（自动检测并提取宽字符 `wchar_t*` 文本）与 `readSource` 字段。
  - **原生反汇编指令透视 (`vs_debugger_get_disassembly`, 工具 #52)**:
    - 支持按内存地址 `address` 或调用栈帧序号 `frameIndex` 提取崩溃点前后的原生机器码与汇编指令（可指定 `instructionCount` 与 `instructionsBefore`），并自动高亮标记当前指令（`=>`）。
    - 基于模块 PE `ImageBase` 与运行时 `LoadAddress` 自动完成重定位计算，并采用带 `/RANGE` 窄窗口优先、流式早停回退的 `dumpbin.exe /DISASM:BYTES` 双轨机制，即使无 PDB 符号也能秒级定位空指针或 `-1` 越界指令。
  - **动态符号路径注入与重载 (`vs_debugger_load_symbols`, 工具 #53)**:
    - 通过 `IVsDebuggerSymbolSettingsManager120A` 动态向 Visual Studio 调试器符号配置注入本地 `.pdb` 文件或目录路径并触发符号保存与加载，返回刷新后的模块符号状态列表。
  - **单项目定向编译与 Rebuild/Clean 支持 (`vs_run_build`)**:
    - 新增可选参数 `projectName`（按工程名称或唯一标识匹配单个项目）与 `action`（`"build" | "rebuild" | "clean"`）。
    - SLN 轨通过 `IVsSolutionBuildManager2.StartSimpleUpdateProjectConfiguration` 精确驱动单工程 Build/Rebuild/Clean；CMake 轨自动映射 `--target <projectName>` 与 `--clean-first`。
  - **C/C++ 字符串指针求值自动预览与格式化指引 (`vs_debugger_evaluate_expr` / `vs_debugger_evaluate_expressions`)**:
    - 在工具参数说明中显式补充 MSVC 格式化修饰符（`,s`、`,su`、`,s8`、`,x`、`ptr,10`）。
    - 当 `char*` 或 `wchar_t*` 表达式求值结果仅返回裸十六进制地址时，自动追加 `,s` / `,su` 二次求值并拼接可读字符串预览。
  - **自动化测试**:
    - 新增 `MinidumpParserTests.cs`，更新 `McpToolSchemaTests.cs`、`BridgeServiceExceptionTests.cs` 与 `DiagnosticSnapshotEnhancementTests.cs`，全量暴露 **53 个标准 MCP 工具**。

## [0.1.24.0] - 2026-09-16

### Added
- **Native C++ 调试韧性与诊断体验优化 (Phase 8A / Issue #3 闭环)**:
  - **CRT 调试弹窗压制 (Zero-Symbol Runtime Injection)**:
    - 针对 MSVC CRT 在断言失败或原生堆损坏时弹出阻塞性模态框（MessageBox）的问题，在调试启动与附加时引入静默运行时注入机制。
    - 采用零符号短暂挂起方案（Break ➔ `_CrtSetReportMode(2, 4); _CrtSetReportMode(1, 4);` ➔ Go），免除对入口符号（`main`/`WinMain`/`qt_main`）的推测与依赖，完全保持用户 C++ 源码及工程配置零侵入。
    - 开关配置解耦：提供 `SuppressCrtDialogOnStart`（默认 `true`）与 `SuppressCrtDialogOnAttach`（默认 `false`），支持环境变量 `VSDEBUGMCP_SUPPRESS_CRT_DIALOG_ON_START` 与 `VSDEBUGMCP_SUPPRESS_CRT_DIALOG_ON_ATTACH`。
    - MCP 工具接口保持纯净：`vs_debugger_start` 与 `vs_debugger_attach_process` 保持原始接口不变，消除 Agent 额外认知负担。
  - **调用栈智能过滤与外部系统帧折叠 (`vs_debugger_get_call_stack`)**:
    - 新增参数 `userCodeOnly: bool` 与 `collapseExternal: bool`。
    - 智能识别 Windows SDK、CRT 运行时与 Qt 框架外部帧，支持自动将连续外部堆栈帧聚合为单一摘要帧（例如 `[External Code: Qt & Runtime - 18 frames]`）。
    - 响应新增 `firstUserFrameIndex` 与 `userCodeFramesCount` 关键指标，彻底解决大调用栈 JSON 导致 Agent 触发临时文件落盘的问题。
  - **断点会话隔离与一键清理 (`vs_debugger_clear_breakpoints`)**:
    - 内部维护 `_sessionBreakpointIds` 线程安全集合，跟踪当前 MCP 会话所设置的所有探针断点。
    - `vs_debugger_clear_breakpoints` 新增 `sessionOnly: bool` 参数，支持在排查结束后一键仅清理 MCP 探针断点，安全保护开发者在 IDE 中预先设置的个人断点。
  - **自动化测试**:
    - 新增 `Phase8aProtocolTests.cs`，扩展 `McpToolSchemaTests.cs`，单元测试套件全部通过 (222/222 PASS)。

## [0.1.23.0] - 2026-09-15

### Added
- **CMake Target Debug Launch & CTest Unit Testing Integration (Phase 7C)**:
  - **CTest Discovery & Result Parsing (`CTestModels.cs`, `CTestParser`)**:
    - Discovers CMake CTest tests via `ctest.exe --test-dir <binaryDir> --show-only=json-v1` into `CTestItem` with source file, line number, working directory, and executable target path.
    - Parses CTest JUnit XML test outcomes (`CTestParser.ParseJUnitXml`) into `CTestRunResult` with total, passed, failed, duration, error messages, and standard output.
  - **CMake Target Launch Debugging (`vs_debugger_start`)**:
    - Supports `target`, `arguments`, and `workingDirectory` arguments in `vs_debugger_start` to launch and attach the native C++ debugger directly to CMake build target executables (`VsShellUtilities.LaunchDebugger` with `NativeOnly_guid`).
    - Supports `waitForBreak` and `timeoutMs` to pause and inspect break mode state on initial launch.
  - **CTest Execution & Test Explorer Integration (`vs_get_tests`, `vs_run_tests`, `vs_get_test_run_status`, `vs_cancel_test_run`)**:
    - `vs_get_tests`: seamlessly discovers CTest tests in CMake workspaces alongside standard Test Explorer tests with test ID prefix `ctest:`.
    - `vs_run_tests`: drives CTest execution with test filtering (`-R`), streaming output to the Visual Studio Output Window "测试" (Test) pane, and parsing test results into `TestRunStatusResponse`.
    - `vs_cancel_test_run`: terminates running CTest process trees via `taskkill /F /T`.
  - **CTest Test Debugging (`vs_debug_test_by_id`)**:
    - For `ctest:*` test IDs, resolves the test executable target and working directory from discovery metadata and launches native debugging with breakpoint support.
  - **Automated Verification**:
    - Added unit test suite `CTestParserTests.cs` and `CMakePresetsTests.cs` (35/35 Protocol tests PASS, 181/181 Host tests PASS; total 216/216 PASS).
    - Added acceptance script `scripts/test_acceptance_phase7c.py` (100% PASS against running Visual Studio 2026 instance).
    - Published completion report `docs/phase7c-cmake-debugging-and-ctest-report.md`.

## [0.1.22.0] - 2026-09-15

### Added
- **CMakePresets Configuration Switching & CMake Build Driving (Phase 7B)**:
  - **CMakePresets Model & Parser (`CMakePresetsModel.cs`)**:
    - Adds `CMakeConfigurePreset` and `CMakePresetsParser` in `VsDebugMcp.Protocol`.
    - Parses `CMakePresets.json` (and `CMakeUserPresets.json`) at workspace root, filtering out `hidden: true` presets, extracting preset names, architectures (`x64`, `x86`, `ARM64`), build types, and evaluating `${sourceDir}` / `${presetName}` binary directories.
  - **Presets Configuration Discovery & Switching (`vs_get_solution_configurations`, `vs_set_solution_configuration`)**:
    - Discovers and exposes CMake configure presets alongside conventional SLN configurations with `isActive` status tracking.
    - Enables switching active presets via `vs_set_solution_configuration`, maintaining workspace session state in `CMakeWorkspaceState`.
  - **Dual-Track Build System & IDE Output Window Integration (`SolutionBuildProvider`)**:
    - Preserves existing `IVsSolutionBuildManager2` pipeline for conventional SLN solutions.
    - Implements automated CMake build driver using host Visual Studio tools (`VsDevCmd.bat`, `cmake.exe`, `ninja.exe`).
    - Enforces single-flight build locking and blocks builds during active debug sessions.
    - Streams build output line-by-line in real time into Visual Studio's "生成" (Build) `OutputWindowPane`.
    - Supports `vs_get_build_status` lifecycle polling (`starting` -> `running` -> `succeeded` / `failed` / `cancelled`) and `vs_cancel_build` process tree termination.
  - **Automated Verification**:
    - Added unit test suite `CMakePresetsTests.cs` covering preset parsing, hidden preset filtering, variable evaluation, and user presets.
    - Total automated test suite: 212/212 PASS (31/31 Protocol, 181/181 Host).
    - Acceptance test script `scripts/test_acceptance_phase7b.py`: 100% PASS against running Visual Studio 2026 instance.

## [0.1.21.0] - 2026-09-15

### Added
- **CMake & Open Folder Workspace Support (Phase 7A)**:
  - **AutoLoad Lifecycle Enhancement**: Added `VSConstants.UICONTEXT.FolderOpened_string` and `EmptySolution_string` triggers to `VsDebugMcp_VsixPackage`, ensuring the extension activates and connects seamlessly when opening folder-based CMake workspaces.
  - **CMake Workspace Detection (`vs_get_projects_in_solution`)**: Identifies CMake workspaces via `CMakeLists.txt` detection, filtering out dummy "Miscellaneous Files" hierarchies and surfacing a first-class `cmake:root` project (`Kind: "cmake"`, `IsUnsupported: false`).
  - **Workspace Source File Traversal (`vs_get_files_in_project`)**: Recursively enumerates source files across nested folders, automatically filtering noise directories (`.vs/`, `build/`, `out/`, `bin/`, `obj/`, `CMakeFiles/`) with extension filtering and safety limits.
  - **Nested CMake Sample Project**: Added comprehensive nested CMake test target `sample/SampleCMake` with `CMakePresets.json` and CTest support.
  - **Automated Verification**: 208/208 unit tests pass (27/27 Protocol, 181/181 Host).

### Added (Previous)
- **Enhanced Assertion & Native Exception Extraction, Aggregated Diagnostic Snapshot, and Long-Running Task Wait Mode (Phase 6A)**:
  - **Structured Assertion & Native Exception Diagnostics (`vs_debugger_get_exception_info`)**:
    - Adds `AssertionLogParser` in `VsDebugMcp.Protocol` to automatically inspect Output Window Debug logs upon breaking.
    - Accurately captures CRT `assert(...)`, `_ASSERTE`, and .NET `Debug.Assert` failures, extracting structured `assertionFailed`, `assertionExpression`, `assertionFile`, and `assertionLine`.
    - Captures native Win32/SEH exception codes (e.g., `0xC0000005: Access violation`) and descriptions.
  - **Full-Spectrum Diagnostic Snapshot Aggregation (`vs_debugger_get_snapshot`)**:
    - Integrates `exceptionInfo` and `threads` (with `totalThreadCount`) into `DebuggerGetSnapshotResponse`.
    - Adds `includeExceptionInfo` (default `true`), `includeThreads` (default `false`), and `maxThreads` (default `20`).
    - Agents can now capture the entire crash/breakpoint scene (exception + top frame + call stack + locals + threads + recent logs) in a single round-trip.
  - **Synchronous Wait Mode for Builds & Test Runs (`waitForCompletion`)**:
    - Adds `waitForCompletion` (default `false`) and `timeoutSeconds` (default `60`) to `vs_run_build` and `vs_run_tests`.
    - Eliminates repetitive polling round-trips by waiting synchronously in Host and returning terminal state, duration (`durationSeconds`), error count, and top failure summaries (`topErrors` / `failedTestNames`).
  - **Helper & Verification**:
    - Added `BuildStates.IsTerminal` and `TestRunStates.IsTerminal` helpers.
    - Automated unit tests: 207/207 PASS (100% across Protocol and Host test suites: 26/26 Protocol tests, 181/181 Host tests).
- **Full-Spectrum IDE Backwards & Forwards Compatibility (VS 2017 ~ VS 2026)**:
  - **C# Shared Project Architecture (`VsDebugMcp.Vsix.Shared`)**:
    - Extracted 100% of IDE Provider, diagnostic, and bridge communication logic into an explicit `.shproj` container.
    - Zero external runtime DLLs: source code is compiled and injected directly into target VSIX host assemblies.
  - **Dedicated 32-bit Packaging Project (`VsDebugMcp.Vsix.2019`)**:
    - Created packaging project targeting Visual Studio 2017 (v15.x) and Visual Studio 2019 (v16.x) via `[15.0, 17.0)` version targeting.
    - Operates on .NET Framework 4.7.2 with AnyCPU/x86 host compatibility while maintaining full feature parity.
  - **Hardened Host .NET 8 Runtime Sensing (Option 2)**:
    - Added deep runtime verification (`HasNet8Runtime`) in `SharedHostProcessManager.cs` to accurately detect `Microsoft.NETCore.App/8.*`.
    - Eliminates 5-second connection timeouts on legacy IDE installations by instantly displaying a zero-wait InfoBar banner with official .NET 8 Desktop Runtime download guidance.
  - **Unified Cross-Compilation Build Pipeline**:
    - Enhanced `scripts/build-vsix.ps1` with `-TargetVs Auto | 2019 | 2017 | 2022 | 2026 | All`.
    - Added VS Code tasks `build: vsix: 2019` and `build: vsix: all` enabling unified cross-packaging on Visual Studio 2026 without requiring older IDE installations.

## [0.1.20.0] - 2026-09-10

### Added
- **Interactive Agent Feedback & Diagnostic Reporting Infrastructure (Phase 5E)**:
  - **Standardized Diagnostic Packaging & URL Pre-filling (`vs_report_mcp_issue`)**:
    - Adds a new MCP tool `vs_report_mcp_issue` allowing Agents to report usability friction, infrastructure faults, schema ambiguity, or performance issues with user affirmative consent.
    - Standardized 11-category friction classification (`internal_exception`, `transport_timeout`, `protocol_mismatch`, `serialization_failure`, `schema_ambiguous`, `invalid_tool_result`, `output_too_large`, `performance_degradation`, `unsupported_state`, `feature_gap`, `unknown`).
    - Enforces strict input bounds (`maxLength: 512`) to prevent unbounded code or prompt dumping.
  - **Proactive Privacy Circuit Breaker & Sanitization Pipeline**:
    - Automatic DLP regex scanner detecting high-risk tokens (GitHub PATs, GitLab tokens, Bearer tokens, JWTs, private RSA/SSH keys, passwords, and unmasked Windows user paths).
    - Proactively aborts report generation with `privacy_risk_aborted` status when potential credentials or private context are detected.
    - Automatically masks `%USERPROFILE%` and `%USERNAME%` in all feedback payloads.
  - **Automated Technical Environment Diagnostics Extraction**:
    - Automatically gathers OS build & architecture, Visual Studio version, .NET runtime, Host version, active debug mode, and project archetypes (`C++ (vcxproj)`, `C# (csproj)`, `CMake`).
    - Strict archetype abstraction ensuring proprietary project file names and solution directory paths are never exfiltrated.
  - **GitHub Issue Form Short URL Prefill**:
    - Integrates with `.github/ISSUE_TEMPLATE/tool-friction.yml` using canonical field IDs (`tool`, `category`, `summary`, `improvement`, `environment`).
    - Generates lightweight, compliant URLs (typically 300-600 characters), eliminating browser 414 URI Too Long truncation risks.
  - **Local Diagnostic Audit Dump**:
    - Safely stores local Markdown diagnostics at `%LOCALAPPDATA%\VsDebugMcp\reports\rpt_{timestamp}.md` for offline inspection and user ownership.
    - Shields external trust boundaries by returning abstract environment variable paths (`%LOCALAPPDATA%`) to cloud LLM contexts.
  - Added new error code: `privacy_risk_aborted`.

### Verified
- Automated unit tests: 191/191 PASS (100% across Protocol and Host test suites: 21/21 Protocol tests, 170/170 Host tests).
- Total registered MCP tools expanded from 50 to **51** (all `isStub: false`).

## [0.1.19.0] - 2026-09-08

### Added
- **Aggregated Debugger Diagnostic Snapshot & Process Virtual Memory Read (Phase 5D)**:
  - **Aggregated Debugger Snapshot (`vs_debugger_get_snapshot`)**:
    - Single-call aggregation of full debugging diagnostics: execution mode, debugged process PID & path, thread ID, last break reason, top stack frame, full call stack, local variables/arguments, and recent Output window logs.
    - Integrates smart Release mode `<optimized away>` warning detection on local variables.
    - Gracefully handles design mode (`isDebugging: false`, empty collections, zero errors).
    - Captures language-independent Output window debug logs (`VSConstants.OutputWindowPaneGuid.DebugPane_guid`) including `qDebug()`, `OutputDebugString`, and CoreCLR runtime logs.
  - **Process Virtual Memory Read (`vs_debugger_read_memory`)**:
    - Safely inspects raw virtual memory bytes from the debugged target process via Win32 `ReadProcessMemory` with `PROCESS_VM_READ | PROCESS_QUERY_INFORMATION`.
    - Automatically resolves both direct hexadecimal addresses (`0x00007FFE354A0000`) and pointer/variable expressions (`pBuffer`, `&myStruct`, `m_buffer`).
    - Produces multiple consumable formats:
      - `hexBytes`: Space-separated uppercase hex byte string.
      - `hexDump`: Standard formatted hex dump with 16-byte aligned offsets, 8-byte spacer, and ASCII sidebar.
      - `asciiRepresentation`: Human-readable ASCII preview with unprintable characters replaced by dots.
      - `base64Data`: Raw bytes encoded in Base64 for binary data transfers.
    - Enforces safety limits: byte count restricted to 1 - 4096 bytes.
    - Structured error handling: `invalid_memory_address`, `memory_read_failed`, `debugger_not_debugging`.
  - **Industrial PLC & Qt Best Practices Guide (`docs/qt-plc-debugging-guide.md`)**:
    - Provides detailed Agent SOP for diagnosing Qt cross-thread ownership issues (`((QObject*)x)->thread()`) and industrial Modbus/PLC packet reverse debugging using memory primitives.
  - Added new error codes: `invalid_memory_address`, `memory_read_failed`.

### Verified
- Automated unit tests: 180/180 PASS (100% across Protocol and Host test suites: 21/21 Protocol tests, 159/159 Host tests).
- Total registered MCP tools expanded from 48 to 50 (all `isStub: false`).
- Live verified against Visual Studio 18 Experimental Instance:
  - `vs_debugger_get_snapshot`: Single-call capture in break mode returning process, thread, stack, locals (`item`, `sum`, `args`), and recent CoreCLR debug logs. Verified design mode safe return.
  - `vs_debugger_read_memory`: Read 64 bytes of PE header from `System.Private.CoreLib.dll` base address (`0x00007FFE354A0000`), verifying `MZ` header, formatted hex dump with ASCII bar, and base64 payload. Verified `debugger_not_debugging` guard in design mode.

## [0.1.18.0] - 2026-09-08

### Added
- **Mixed-Mode Debugging Engine Support & Solution Process Auto-Discovery (Phase 5C)**:
  - **Mixed-Mode Debugging Engines (`vs_debugger_attach_process`)**:
    - Upgraded `vs_debugger_attach_process` with optional `engines` parameter (e.g. `["Native", "Managed"]` or `["本机", "托管"]`).
    - Uses `EnvDTE80.Process2.Attach2(engines)` with substring-insensitive matching against `proc2.Transport.Engines`.
    - Returns attached engine list in `DebuggerAttachResponse.AttachedEngines`.
    - Throws structured error `engine_not_found` with complete list of available engines for the process when an invalid engine is requested.
  - **Solution Running Process Auto-Discovery (`vs_debugger_find_solution_processes`)**:
    - Scans active solution projects and discovers matching running OS processes by process name, project name, or assembly/output name.
    - Identifies startup projects (`isStartupProject: true`) via `SolutionBuild.StartupProjects`.
    - Detects whether processes are currently being debugged by this instance (`isBeingDebugged`).
    - Supports `startupOnly` filtering.
  - **One-Click Batch Auto-Attach (`vs_debugger_auto_attach`)**:
    - Automatically discovers and attaches to running solution processes without requiring manual PID lookup.
    - Supports filtering by `processNames`, `startupOnly`, and specifying custom mixed-mode `engines`.
    - Gracefully handles already debugged processes with `already_debugged` warning without failing entire batch.
    - Throws `no_solution_processes_found` when no target processes match.
  - Added new error codes: `engine_not_found`, `no_solution_processes_found`.

### Verified
- Automated unit tests: 165/165 PASS (100% across Protocol and Host test suites: 20/20 Protocol tests, 145/145 Host tests).
- Total registered MCP tools expanded from 46 to 48.
- Live verified against Visual Studio 18 Experimental Instance:
  - `vs_debugger_find_solution_processes`: Discovered running `SampleApp.exe` (PID: 13060), identified startup project status, and tracked live `isBeingDebugged` state.
  - `vs_debugger_attach_process`: Attached with mixed-mode engines `["本机", "托管"]`, correctly bound to `"本机"` and `"托管(.NET Core、.NET 5+)"`. Tested and verified `engine_not_found` exception with available engine listings.
  - `vs_debugger_auto_attach`: Successfully attached solution processes in batch, verified `no_solution_processes_found` error, and verified idempotent `already_debugged` warning.

## [0.1.17.0] - 2026-09-08

### Added
- **Solution Configuration Activation, Multi-Pane Output Logs & Smart Optimization Warnings (Phase 5B)**:
  - **Solution Configuration Switching (`vs_set_solution_configuration`)**:
    - Switches active build configuration and platform across the solution (e.g. `Debug` <-> `Release`, `x64` <-> `Any CPU`) via COM `cfg.Activate()`.
    - Enforces defensive safety checks: rejects configuration switching while debugging is active (`dbgRunMode` or `dbgBreakMode`) with `cannot_switch_configuration_while_debugging`.
  - **Output Window Multi-Pane Introspection (`vs_get_output_panes`)**:
    - Enumerates all available panes in the Visual Studio Output window (Name, GUID, isBuiltIn), allowing agents to discover both built-in panes and custom application panes (e.g. `UILOG`, `Database`, `VsDebugMcp`).
  - **Debug Output Window Pane Support (`vs_get_output_window_logs`)**:
    - Upgraded `ReadPaneOutput` with language-independent `VSConstants.OutputWindowPaneGuid.DebugPane_guid` (`{FC076020-078A-11D1-A7DF-00A0C9110051}`).
    - Allows agents to capture live debug output including Qt `qDebug()`, native `OutputDebugString`, and CLR trace messages on localized Visual Studio installations (e.g. Chinese `调试`).
    - Added resilient fallback for uninitialized/empty output window panes.
  - **Smart Optimization Warnings in Debugger**:
    - Automatically detects `<optimized away>` or unavailable evaluation results while the active solution configuration is `Release`.
    - Attaches structured `BridgeWarning` with guidance to switch to `Debug` configuration via `vs_set_solution_configuration(configuration: "Debug")`.
  - Added new error codes: `configuration_not_found`, `output_pane_not_found`, `cannot_switch_configuration_while_debugging`.

### Verified
- Automated unit tests: 151/151 PASS (100% across Protocol and Host test suites: 19/19 Protocol tests, 132/132 Host tests).
- Total registered MCP tools expanded from 44 to 46.
- Live verified against Visual Studio 18 Experimental Instance:
  - `vs_get_solution_configurations` / `vs_set_solution_configuration`: Switched `Debug` -> `Release` -> `Debug` with full state fidelity.
  - Guard verification: configuration switching successfully rejected while debugging with `cannot_switch_configuration_while_debugging`.
  - `vs_get_output_panes`: Discovered 11 panes (including Chinese `生成`, `调试`, `VsDebugMcp`, `GitHub Copilot`).
  - `vs_get_output_window_logs`: Successfully retrieved both build logs and live debug output (CoreCLR module load traces).

## [0.1.16.0] - 2026-09-08

### Added
- **Call Stack Strong-Typed Native Attribute Extraction & Breakpoint Full Lifecycle Management (Phase 5A)**:
  - **Native Call Stack Resolution (`vs_debugger_get_call_stack`)**:
    - Integrated with COM `EnvDTE90a.StackFrame2` to extract strongly-typed source file paths (`FileName`), line numbers (`LineNumber`), column numbers (`ColumnNumber`), and user code flags (`UserCode`).
    - Eliminates the limitation where C++/Qt non-managed stack frames only returned function names without source locations.
    - Preserves smart fallback text parsing for legacy and mixed formatting.
  - **Breakpoint Listing (`vs_debugger_list_breakpoints`)**:
    - Queries all breakpoints currently configured in the Visual Studio solution.
    - Exposes file paths, line/column coordinates, conditional expressions (`whenTrue`/`whenChanged`), hit count conditions (`equal`/`greaterOrEqual`/`multiple`), current hit count, enabled status, and binding state (`isBound`).
    - Supports filtering by file path and enabled-only status.
  - **Safe Breakpoint Deletion (`vs_debugger_clear_breakpoints`)**:
    - Enforces safety defenses: requires at least one of `clearAll: true`, `filePath`, or `breakpointId` to prevent accidental deletion.
    - Supports clearing all breakpoints solution-wide, clearing by file path (or file + line), or deleting by specific breakpoint ID (`path:line`).
  - **Breakpoint Enable/Disable Toggling (`vs_debugger_toggle_breakpoint`)**:
    - Dynamically toggles or explicitly sets breakpoint enabled state without losing conditional expressions or hit count configurations.
    - Supports targeting by `breakpointId` or `(filePath, line)`.
  - Added new bridge error codes: `breakpoint_not_found`, `invalid_breakpoint_target`.

### Verified
- Automated unit tests: 141/141 PASS (100% across Protocol and Host test suites: 18/18 Protocol tests, 123/123 Host tests).
- Total registered MCP tools expanded from 38 to 41.

## [0.1.15.0] - 2026-09-08

### Added
- **Ecosystem Integration & Client Onboarding (Phase 4D)**:
  - **IDE Native Configuration Guide**: Added a dedicated top-level entry in Visual Studio menu: `Extensions (扩展) -> VsDebugMcp` that opens a clean, modern WPF dialog (`ClientConfigWindow`).
  - **Zero-Intrusion Safety Principle**: Non-intrusive by design—strictly read-only presentation of ready-to-use configuration samples and recommended paths; never automatically modifies or overwrites user configuration files.
  - **Scope Differentiation (Global vs. Local)**: Supports both Global (User-level) and Local (Workspace-level) scope selection across major AI coding clients.
  - **Multi-Client Support**: Out-of-the-box presets for **VS Code**, **Cursor**, **Claude Desktop**, **Antigravity**, and **Codex/Windsurf**.
  - **One-Click Clipboard Copying**: High-visibility copy-to-clipboard functionality with live confirmation feedback ("已复制 ✓").
  - **Clean Protocol Surface**: Onboarding is purely IDE-facing; keeps the external MCP tool surface clean and unpolluted without injecting unnecessary configuration tools to connected agents.
  - **`ClientConfigGenerator` in Protocol**: Unified internal configuration engine powering the WPF window.

### Verified
- Automated unit tests: 122/122 PASS (100% across Protocol and Host test suites, 17/17 Protocol tests, 105/105 Host tests).

## [0.1.14.0] - 2026-09-08

### Added
- **Advanced Debugger Controls (Phase 4C)**:
  - `vs_debugger_freeze_thread`: Freezes (suspends) a specific thread by ID during debugging using native `EnvDTE.Thread.Freeze()`, allowing agents to isolate race conditions and lock interfering threads.
  - `vs_debugger_thaw_thread`: Thaws (resumes) a previously frozen thread during debugging via `EnvDTE.Thread.Thaw()`.
  - `vs_debugger_set_next_statement`: Sets the next instruction to be executed by the debugger (instruction pointer) to a designated source line/column or active document cursor position using `EnvDTE.Debugger.SetNextStatement()`, allowing agents to dynamically skip failing lines or re-execute statements without recompilation.
  - Added `isFrozen` property in `ThreadInfo` and `vs_debugger_get_threads` response.
  - Added structured bridge error codes: `thread_not_found`, `invalid_next_statement`.

### Verified
- Automated unit tests: 118/118 PASS (100% across Protocol and Host test suites, 13/13 Protocol tests, 105/105 Host tests).

## [0.1.13.0] - 2026-09-08

### Added
- **Multi-Instance Smart Working Directory Routing (Phase 4B)**:
  - Extended `VisualStudioInstanceRegistry.Resolve(string? vsInstanceId, string? targetPath = null)` to support prefix/containment matching of `targetPath` against open `SolutionFilePath` and directory.
  - Automatically routes MCP tool requests (`vs_get_files_in_project`, `vs_get_errors`, `vs_debugger_set_breakpoints`, `vs_navigate_to`) to the matching Visual Studio instance when `vsInstanceId` is omitted, eliminating ambiguity errors in multi-solution / multi-window workflows.
  - Enhanced `vs_find_instances` with full solution directory and project context search matching.
- **Build Deadlock Guard during Debugging (Phase 4B)**:
  - Added pre-build state guard in `SolutionBuildProvider`: prevents `vs_run_build` when the Visual Studio debugger is in run or break mode (`dbgRunMode` / `dbgBreakMode`).
  - Immediately rejects build requests with `BridgeErrorCodes.DebuggerRunningCannotBuild` (`debugger_running_cannot_build`), avoiding native Visual Studio modal blocking dialogs and IPC pipe hangs.
- **Host Process Lifecycle Job Object Hardening (Phase 4B)**:
  - Added Windows Kernel Job Object encapsulation (`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`) in `SharedHostProcessManager`.
  - Automatically associates child `VsDebugMcp.Host` process with the VSIX parent Visual Studio process, guaranteeing that the OOP MCP Host is terminated by the OS even if Visual Studio crashes or is killed ungracefully.

### Verified
- Automated unit tests: 115/115 PASS (100% across Protocol and Host test suites, 12/12 Protocol tests, 103/103 Host tests).

## [0.1.12.0] - 2026-09-08

### Added
- **Active Context & Editor Navigation (`vs_get_active_document`, `vs_navigate_to`, `vs_get_solution_configurations`) (Phase 4A)**:
  - `vs_get_active_document`: Inspects the active foreground document in Visual Studio, extracting full physical path, file name, unsaved dirty status, read-only flag, language, total line count, 1-based cursor line/column, and selection details (selection range and selected text with 10,000-char safety clamp). Returns `hasActiveDocument: false` gracefully when no editor is focused.
  - `vs_navigate_to`: Navigates Visual Studio to the specified file and moves the cursor to the target line and column. Supports absolute physical paths or solution-relative paths, brings the document window to the foreground, and validates file existence (`file_not_found`).
  - `vs_get_solution_configurations`: Queries all build configurations and platforms configured in the open solution (e.g. `Debug|x64`, `Release|ARM64`), identifying the currently active solution configuration and platform.
  - Added new bridge error codes: `file_not_found`, `invalid_navigation_target`, `active_document_unavailable`.

### Verified
- Automated unit tests: 113/113 PASS (100% across Protocol and Host test suites, 12/12 Protocol tests, 101/101 Host tests).

## [0.1.11.0] - 2026-09-07

### Added
- **Process Attachment & Detachment (`vs_debugger_attach_process`, `vs_debugger_detach`, `vs_debugger_get_processes`) (Phase 3C)**:
  - `vs_debugger_get_processes`: Discovers running OS processes via `EnvDTE.Debugger.LocalProcesses` and `DebuggedProcesses`, supporting substring name filtering, PID query, only-debugged filtering, and username/transport extraction.
  - `vs_debugger_attach_process`: Attaches the Visual Studio debugger to a target process by PID or process name with optional break landing probe (`waitForBreak`), returning current mode, break reason, and top stack frame.
  - `vs_debugger_detach`: Safely detaches the debugger from a specific process or all processes (`debugger.DetachAll()`), allowing target processes to remain alive while returning Visual Studio to design mode.
  - Added mode guard `debugger_not_running` and error code `process_not_found`.
- **Loaded Modules & Symbol Diagnostics (`vs_debugger_get_modules`) (Phase 3C)**:
  - Deep module and symbol inspection via `EnvDTE90.Process3.Modules`: extracts module name, disk path, load order, version, hex load/end addresses, symbol file (PDB) path, symbols loaded flag, optimization, and Just My Code (`userCode`) status.
  - Added name filter and `userCodeOnly` filters.

### Verified
- Automated unit tests: 101/101 PASS (100% across Protocol and Host test suites, 11/11 Protocol tests, 90/90 Host tests).

## [0.1.10.0] - 2026-09-07

### Added
- **Structured Diagnostics Dual-Track & Fallback (`vs_get_errors`) (Phase 3B)**: Refactored error extraction into a resilient dual-track engine:
  - Primary track: queries `IErrorList.TableControl.Entries` directly for active error snapshots across build sources, avoiding subscription quiescence timeouts.
  - Secondary track (Build Output fallback): automatically parses raw build output logs via built-in MSVC and MSBuild regex engines (`MsvcOrClangRegex` and `MsBuildGeneralRegex`) when the Error Table is unpopulated or in transit.
  - Completely eliminates `diagnostics_unavailable` errors, ensuring reliable structured diagnostic feedback.
- **Exception Diagnosis (`vs_debugger_get_exception_info`) (Phase 3B)**: Added deep exception inspection during break mode:
  - Evaluates `$exception` to capture `exceptionType` (full qualified CLR type), `message`, hex-formatted `hresult`, `source`, raw `stackTrace`, `innerException`, and `rawDetails`.
  - Added native/unmanaged break reason fallback for C++ and SEH exceptions.
  - Added mode guard `debugger_not_paused` when called outside break mode.
- **Advanced Breakpoints Control (`vs_debugger_set_breakpoints`) (Phase 3B)**:
  - Added `conditionType` parameter supporting `"whenTrue"` (default) and `"whenChanged"`.
  - Added hit count parameters `hitCountTarget` (int) and `hitCountType` (`"equal"`, `"greaterOrEqual"`, `"multiple"`).
  - Enriched `BreakpointInfo` with `currentHitCount`, `conditionType`, `hitCountTarget`, and `hitCountType`.

### Verified
- Automated unit tests: 78/78 PASS (100% across Protocol and Host test suites).
- Full end-to-end online acceptance in Visual Studio 2026 (VS 18.x) Experimental Instance against `sample/SampleSolution.slnx` via `scripts/test_acceptance_phase3b.py`:
  - `vs_health` & `vs_capabilities`: confirmed 28 capabilities active, `vs_debugger_get_exception_info` is active (`isStub=false`).
  - `vs_get_errors`: verified dual-track fallback, eliminated `diagnostics_unavailable` timeout exceptions.
  - `vs_debugger_set_breakpoints`: successfully placed conditional breakpoint `a > 0` with hit count target `1` (`whenTrue`, `equal`).
  - `vs_get_tests`: discovered 4 tests, locked target exception test `Divide_ByZero_ThrowsException`.
  - `vs_debug_test_by_id`: launched test debugging, landed in break mode on unhandled exception (`mode: break`, `breakReason: exception_unhandled`).
  - `vs_debugger_get_exception_info`: successfully inspected deep exception state (`System.DivideByZeroException`, stack trace at `Calculator.cs:line 7`).
  - `vs_debugger_stop`: cleanly terminated debugging and returned to design mode.


## [0.1.9.0] - 2026-09-07

### Added
- **Test-Driven Debugging & Thread Diagnostics (Phase 3A)**: Added integrated test debugging and multi-thread inspection:
  - `vs_debug_test_by_id`: Launches debugging for a specific unit test via `OperationBroker.DebugTestsByFilterAsync`, with smart breakpoint landing probe (`waitForBreak`). Automatically captures and returns the top stack frame and break reason upon pausing at a breakpoint or unhandled exception.
  - `vs_debugger_get_threads`: Inspects all threads in the active debugging target process via `EnvDTE.Debugger` (`CurrentProgram.Threads` / `CurrentProcess.Threads`), reporting Thread ID, name, alive status, suspend count, priority, current thread marker (`isCurrent`), and top frame.
  - Added mode guard `debugger_already_running` when attempting to debug a test while an active debug session exists.
  - Added test run guard `test_run_busy` and safe fallback `test_not_found`.

### Fixed
- Fixed blocking `OperationBroker.DebugTestsByFilterAsync` call: Invoking and directly awaiting the task blocked until the entire debugging session terminated; refactored to launch asynchronously via `JoinableTaskFactory.RunAsync` and perform non-blocking 100ms status polling to immediately respond when `debugger.CurrentMode == dbgBreakMode`.
- Fixed `EnvDTE.Process.Threads` missing property runtime exception by traversing `debugger.CurrentProgram.Threads` first, falling back to `debugger.CurrentProcess.Programs[].Threads`.
- Fixed .NET Framework 4.7.2 compilation compatibility by providing self-contained clamp utility functions.

### Verified
- Automated unit tests: 74/74 PASS (100% across Protocol and Host test suites).
- Full end-to-end online acceptance in Visual Studio 2026 (VS 18.x) Experimental Instance against `sample/SampleSolution.slnx`:
  - `vs_health` & `vs_capabilities`: confirmed all 27 capabilities discovered with `vs_debug_test_by_id` and `vs_debugger_get_threads` active (`isStub=false`).
  - `vs_get_tests`: discovered 3 tests, extracted target test `SampleTests.CalculatorTests.Multiply_TwoNumbers_ReturnsProduct`.
  - `vs_debugger_set_breakpoints`: set breakpoints in business service (`Calculator.cs:6`) and test code (`CalculatorTests.cs:18`).
  - `vs_debug_test_by_id` (`waitForBreak=True`): launched test debugging, hit breakpoint within ~1.8s, returning `testRunId`, `debuggerMode: "break"`, `lastBreakReason: "breakpoint"`, and top frame.
  - `vs_debugger_get_threads`: inspected all 32 active threads, correctly identified current thread (TID: 9608).
  - `vs_debugger_get_locals`: verified locals and arguments on current frame (`this`, `result = 0`).
  - `vs_debugger_continue` & `vs_debugger_stop`: resumed execution and cleanly returned to design mode.

## [0.1.8.0] - 2026-09-07

### Added
- **Test Explorer / VSTest Integration (Direction B / Route 2)**: Added full hybrid Visual Studio Test Explorer integration via MEF services (`ITestsService`, `IOperationState`) and package preload:
  - `vs_get_tests`: Discovers tests in the current solution with optional project and search term filters.
  - `vs_run_tests`: Triggers asynchronous test execution for specific test IDs or all discovered tests, returning a dedicated `testRunId`.
  - `vs_get_test_run_status`: Queries test execution status (`pending`, `running`, `completed`, `cancelled`, `failed`), summary counts (passed, failed, skipped), durations, and detailed per-test outcome records.
  - `vs_cancel_test_run`: Programmatically cancels an active test run via `IOperationState`.
  - Added single-run mutual exclusion guard (`test_run_busy`) and safe fallback error handling (`test_run_not_found`, `test_window_unavailable`).
  - Added sample test suite `sample/SampleTests` (xUnit .NET 8) with 3 unit tests integrated into `SampleSolution.sln` and `SampleSolution.slnx`.

### Fixed
- Fixed premature test run completion caused by `TestOperationStates.ChangeDetectionFinished (0x40004)` containing the `Finished (0x4)` bitmask flag during solution build phase; narrowed state filter to `TestExecutionFinished`, `TestExecutionCancelAndFinished`, and `OperationSetFinished`.
- Fixed `ITestsService.RunTestsAsync(targetGuids)` zero-match bug (due to `TestCaseId` vs `TestCaseRecord.Id` internal mismatch) by invoking native `OperationBroker.ExecuteAllTestsAsync` for full runs, and precisely constructing 5-parameter `SearchQuery` in `Microsoft.VisualStudio.TestWindow.Internal.dll` for `ExecuteTestsByFilterAsync` single-test runs.
- Fixed `OutputWindowProvider.cs` source pane resolution to support `"VsDebugMcp"`, `"tests"`, `"build"`, and general IDE panes.

### Verified
- Automated unit tests: 68/68 PASS (100% across Protocol and Host test suites).
- Full end-to-end online acceptance in Visual Studio 2026 (VS 18.x) Experimental Instance against `sample/SampleSolution.slnx`:
  - `vs_health` & `vs_capabilities`: confirmed all 4 test tools active with `isStub=false`.
  - `vs_get_tests`: discovered all 3 unit tests in `SampleTests`, verified filter matching (`Multiply`).
  - `vs_run_tests` (full suite): executed asynchronously, polled from `running` to `completed` in ~2.8s, all 3 tests passed with per-test duration metrics.
  - `vs_run_tests` (single test): successfully filtered and executed `Multiply_TwoNumbers_ReturnsProduct` independently.
  - Concurrency & cancellation: verified mutual exclusion (`test_run_busy`) on simultaneous runs and clean termination via `vs_cancel_test_run`.

## [0.1.7.0] - 2026-09-05

### Added
- **Debugger Launch & Diagnostic Enhancements (Route 1)**: Added programmatic debugger launch and batch diagnostics tools via `EnvDTE.Debugger` and `EnvDTE.StackFrame`:
  - `vs_debugger_start`: Starts debugging the active startup project in the open solution (equivalent to F5) with smart landing probe (`waitForBreak`).
  - `vs_debugger_evaluate_expressions`: Evaluates multiple expressions or variables in batch within the context of the current or specified stack frame, isolating per-item errors.
  - `vs_debugger_get_locals`: Inspects all arguments and local variables available in the active or specified stack frame, eliminating variable name guesswork.
  - Added mode guard `debugger_already_running` when attempting to start an active debug session.
  - Added deployment helper script `scripts/deploy-exp.ps1` and updated `deploy: vsix` task to ensure safe, file-lock-free updates.

### Fixed
- Fixed .NET Framework compatibility in `DebuggerProvider.cs` by replacing .NET Core-only `Environment.TickCount64` with `System.Diagnostics.Stopwatch.StartNew()`.

### Verified
- Automated unit tests: 55/55 PASS (100%).
- Full end-to-end online acceptance in Visual Studio 2026 (VS 18.9.12120.119) Experimental Instance against `sample/SampleSolution.slnx`: verified programmatic F5 start, break landing, locals inspection, step over, batch evaluation, step into, argument inspection, step out, and stop.

## [0.1.6.0] - 2026-09-05

### Added
- **Debugger Execution Control (Direction A)**: Added Visual Studio debugger execution control tools via `EnvDTE.Debugger` with UI thread synchronization, concurrency mutex locks, and mode guards:
  - `vs_debugger_step_over`: Steps over the next statement or function call while paused in break mode.
  - `vs_debugger_step_into`: Steps into the next statement or function call while paused in break mode.
  - `vs_debugger_step_out`: Steps out of the current function to its caller while paused in break mode.
  - `vs_debugger_continue`: Resumes execution until the next breakpoint or program termination.
  - `vs_debugger_pause`: Pauses (breaks) the currently executing debuggee.
  - `vs_debugger_stop`: Stops the active debugging session and returns Visual Studio to design mode.
  - **Immediate Landing Feedback**: Unified `DebuggerExecutionResponse` automatically extracts and returns the top stack frame (`topFrame`) upon entering break mode.
  - **Concurrency Guard**: Added `_executionLock` semaphore guard in `DebuggerProvider` to prevent re-entrant command corruption (`debugger_busy`).

## [0.1.5.0] - 2026-09-05

### Added
- **Debugger POC (Read-only observation track)**: Added core Visual Studio debugger inspection and breakpoint tools via `EnvDTE.Debugger` with UI thread synchronization and mode guards:
  - `vs_debugger_get_info`: Queries current debugger mode (design, running, break), active process, thread, and last break reason.
  - `vs_debugger_set_breakpoints`: Sets, toggles, or clears source line breakpoints in the solution.
  - `vs_debugger_get_call_stack`: Captures stack frames (function signatures, module, file/line heuristics) when paused at a breakpoint or exception.
  - `vs_debugger_evaluate_expr`: Evaluates expressions or variables at specified stack frames with timeout protection and side-effect control.

## [0.1.4.0] - 2026-09-05

### Added
- **Project Files Context (`vs_get_files_in_project`)**: Added MCP tool and bridge provider to query files belonging to one or all loaded projects in the Visual Studio solution.
  - Implemented via high-performance native COM hierarchy traversal (`IVsHierarchy` + `IVsProject`), avoiding UI thread blocking.
  - Preserves C++ virtual filter classifications (`FilterPath`), relative paths to project root, and physical file paths.
  - Supports filtering by project ID/name/path and optional extension filter (e.g. `.cpp;.h`).
  - Automatically filters out external SDK dependencies (`External Dependencies` / `外部依赖项`).

## [0.1.3.0] - 2026-09-04

### Changed
- **Package Size Optimization**: Switched `VsDebugMcp.Host` from self-contained to framework-dependent deployment (`--self-contained false`), reducing the VSIX extension package size from ~103 MB to ~5 MB.
- **Runtime Resolution**: Enhanced `SharedHostProcessManager` to automatically locate Visual Studio 2026's bundled .NET 8 runtime (`dotnet\net8.0\runtime`) and configure `DOTNET_ROOT` and `PATH` on launch, with fallback to system .NET 8.

### Fixed
- Fixed MSBuild/NuGet package readme analysis warning by setting `<IsPackable>false</IsPackable>` in the VSIX project.

### Added
- Associated `CHANGELOG.md` with `<ReleaseNotes>` in `source.extension.vsixmanifest` for Visual Studio Extension Manager and Marketplace update history.

## [0.1.2.0] - 2026-09-04

### Added
- **Diagnostic UX**: Added dedicated "VsDebugMcp" Output Window pane for host launch and bridge diagnostic logs.
- **InfoBar Notifications**: Added Visual Studio InfoBar banner alerts for connection failures, port conflicts, or startup timeouts.
- **Status Bar Integration**: Added IDE status bar indicator showing current MCP service and bridge connectivity state.

## [0.1.1.0] - 2026-08-20

### Added
- **Fixed Streamable HTTP Host**: Standardized Host to loopback `http://127.0.0.1:43260` Streamable HTTP MCP server.
- **Multi-Instance Routing**: Added instance registry and per-instance Named Pipe RPC routing by `vsInstanceId`.
- **Solution & Build Control**: Added MCP tools for solution project discovery (`vs_get_projects_in_solution`), build lifecycle control (`vs_run_build`, `vs_get_build_status`, `vs_cancel_build`), and build output retrieval (`vs_get_output_window_logs`).

## [0.1.0.0] - 2026-08-10

### Added
- Phase 0 initial prototype: proof-of-concept communication over Named Pipe IPC between Console Host and in-process VSIX Bridge.
