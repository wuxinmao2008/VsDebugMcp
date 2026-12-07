# Phase 9 混合模式 Dump 增强、Host 侧内存搜索与 ClrMD 托管诊断验收报告

- **日期**：2026-12-07
- **目标版本**：`0.1.32.0`（本次联机验收基于部署于 VS 18.9 实验实例的新构 VSIX + Host，MCP 工具总数由 63 项增至 68 项）
- **验收环境**：
  - Visual Studio 2026 / VS `18.9.12120.119`（实验实例，混合模式：本机 + 托管）
  - 验收样本：C# WPF + C++/Qt 混合模式全量转储 `<dump_dir>/ColoursPrinting.DMP`（无原生 `ExceptionStream`、主线程弹窗阻塞于 `MessageBoxW`、部分 C++ DLL 缺少匹配 PDB）

---

## 1. 本次迭代范围与架构分层

基于真实混合模式 Dump 排障反馈，本次迭代采用 **“VSIX 轻量状态访问 + Host 进程旁路直读重分析”** 分层：

1. **P0 修复与共性加固**
   - Host 层全局未知参数校验（`UnknownParameterValidationFilter`）；
   - `vs_debugger_read_memory` 单次读取上限提升至 16KB 并显式返回 `truncated` 与告警；
   - `vs_debugger_evaluate_expr` / `vs_debugger_evaluate_expressions` 跨帧切换保护、批量 UI 线程时间预算与 Dump 会话告警修正；
   - `MixedStackAligner` 修复混合栈（含托管帧、无符号 GAC 程序集、内联帧及托管/本机转换伪帧）的原生 IP/SP 错位问题。
2. **P1 高价值排障能力**
   - `vs_debugger_search_memory`（工具 #64）：Host 进程直接流式扫描 `.dmp`（`Memory64ListStream`/`MemoryListStream`）或只读扫描活进程内存；
   - `PeExportResolver` 增强：无 PDB 时 `vs_debugger_resolve_symbol` 与 `vs_debugger_get_disassembly` 自动回退解析 `module!ExportName`；`vs_debugger_get_modules` 返回 PE `TimeDateStamp`、CodeView `RSDS` PDB GUID/Age 及符号加载诊断；
   - `DebuggerProvider._threadContextLock`：对带 `threadId` 的查询实施互斥串行化，防止并行调用互相切乱活动线程。
3. **P2 .NET / 混合模式 & 非异常 Dump 专项增强**
   - Host 侧集成 `Microsoft.Diagnostics.Runtime`（ClrMD `3.1.512801`），新增 4 个 SOS 风格托管诊断工具：`vs_clr_dump_exceptions`、`vs_clr_dump_object`、`vs_clr_dump_heap_stats`、`vs_clr_gchandles`（工具 #65–#68）；
   - `vs_debugger_get_crash_summary` 增加无原生 `ExceptionStream` 时的 `hang_or_manual_dump` 兜底摘要（UI 弹窗/锁等待线程识别 + 用户模块符号率 + ClrMD 托管异常自动附带）；
   - `vs_debugger_read_memory_typed` 新增 `dotnet_string`（`clr_string`）及 `cstring` / `wstring` 别名支持。

---

## 2. 自动化单元测试结果

| 测试项目 | 目标框架 | 通过 / 总计 | 失败 | 新增 / 更新用例 |
| :--- | :--- | :---: | :---: | :--- |
| `VsDebugMcp.Protocol.Tests` | `net8.0` | **101 / 101** | 0 | `MixedStackAlignerTests`、`PeExportResolverTests`、`DotNetMemoryParserTests` |
| `VsDebugMcp.Protocol.Tests` | `net472` | **101 / 101** | 0 | 同上（兼容 VSIX .NET Framework 4.7.2） |
| `VsDebugMcp.Host.Tests` | `net8.0` | **252 / 252** | 0 | `UnknownParameterValidationFilterTests`、`MemorySearchServiceTests`、`ClrDiagnosticsServiceTests`、`McpToolSchemaTests`（校验 68 项工具） |

---

## 3. 实机在线验收记录（`MCP Client -> Host -> Named Pipe -> VSIX -> VS 18.9`）

### 3.1 基础连接与实例识别
- `vs_list_instances` / `vs_health`：返回健康状态 `ok`，正确识别实验实例与 `debugTarget: "ColoursPrinting.DMP"`、`debugMode: "break"`。
- `vs_debugger_get_info`：返回 `isDump: true`、`dumpFilePath: "<dump_dir>/ColoursPrinting.DMP"`、`currentThreadId: 18104`、`lastBreakReason: "user_break"`。

### 3.2 P0 验收明细

| 编号 | 验收项 | 调用与输入 | 实机观测结果 | 结论 |
| :--- | :--- | :--- | :--- | :---: |
| P0-0 | 全局未知参数校验 | `vs_debugger_read_memory(address: "rsp", length: 128)` 及 `vs_debugger_get_threads(compact: true)` | 立即拒绝并返回 `invalid_argument: Unknown parameter(s) ... Valid parameters: ...`，未静默走默认值 | **通过** |
| P0-1 | `read_memory` 上限与截断 | `byteCount: 256`；`byteCount: 20000` | `256` 完整返回 `byteCount: 256, truncated: false, readSource: "minidump_stream"`；`20000` 截断为 `16384` 并附截断提示 | **通过** |
| P0-2 | 非顶层/托管帧求值稳定性 | `vs_debugger_evaluate_expressions(threadId: 18104, frameIndex: 12)` | 切帧失败时返回结构化错误 `debugger_evaluation_failed: Unable to switch to frame 12: 找不到元素。`，Bridge 保持可用 | **通过** |
| P0-3 | 混合调用栈 IP/SP 对齐 | `vs_debugger_get_call_stack(threadId: 18104, maxFrames: 40)` | 首轮发现无符号中文 GAC 帧（`language: "未知"`）仍命中未映射地址，经二次修复并重部署复验后：`frameIndex 1~7` 原生帧精确匹配 IP/SP/ReturnAddress，`frameIndex 0, 9, 10~28, 29, 33~36` 伪帧与托管帧全部干净省略 IP/SP，无 `0x113` 或堆地址错位 | **通过** |
| P0-4 | Dump 场景求值告警修正 | `vs_debugger_evaluate_expr("nonExistentSymbol123", threadId: 18104)` | 返回 `warnings: [{ code: "dump_evaluation_unavailable", ... (current frame language: C#) }]`，不再误报“切换 Debug 并重编” | **通过** |

### 3.3 P1 验收明细

| 编号 | 验收项 | 调用与输入 | 实机观测结果 | 结论 |
| :--- | :--- | :--- | :--- | :---: |
| P1-1 | Host 侧内存搜索 | `vs_debugger_search_memory(pattern: "::SetCallback", patternType: "utf8")` | `source: "minidump_stream"`，**3.2 秒**扫完 **2,528 个区域（703 MB）**，精准命中 `0x00007FFA50A66608`（`SystemUiPara.dll+0x336608`，`contextText: "::SetCallback callback="`），未阻塞 VS UI | **通过** |
| P1-2a | 无 PDB PE 导出表正向解析 | `vs_debugger_resolve_symbol("printConfigDll!showConfDlg")` & `vs_debugger_get_disassembly("printConfigDll!showConfDlg", instructionCount: 5)` | 在 `printConfigDll.dll` 未加载 PDB 的情况下，直接解析为 `0x00007FFA9BA513B1`（`source: "pe_export_table"`）并成功反汇编 5 条指令 | **通过** |
| P1-2b | 模块 PE/PDB 符号诊断 | `vs_debugger_get_modules(nameFilter: "printConfig")` | 准确返回 `peTimeDateStamp: 1796288867`、`peTimestampUtc: "2026-12-03T09:07:47Z"`、`pdbGuid: "5F856499-BE1E-43C9-9256-4007CE27B2EA"`、`pdbAge: 17`、`symbolStatus: "missing_or_mismatched"` 及详细原因 | **通过** |
| P1-3 | 并发无状态 `threadId` 读取 | 并行调用 `vs_debugger_get_registers(threadId: 18104)` 与 `vs_debugger_get_registers(threadId: 9616)` | 分别准确返回 `TID 18104`（`RIP: 0x00007FFB18BE11C4`）与 `TID 9616`（`RIP: 0x00007FFB18BEA104`），无线程串扰 | **通过** |

### 3.4 P2 验收明细

| 编号 | 验收项 | 调用与输入 | 实机观测结果 | 结论 |
| :--- | :--- | :--- | :--- | :---: |
| P2-1a | `vs_clr_dump_exceptions` | `maxResults: 10` | `source: "clrmd_minidump"`、`clrVersion: "4.8.4515.0"`，检出 `System.NullReferenceException @ 0x000001F993FF8B80`（HResult `0x80004003`）及完整托管堆栈（`ColoursPrint.PrintController.showConfDlg` -> `MissionPage.PrintSetting_Click`） | **通过** |
| P2-1b | `vs_clr_dump_object` | `address: "0x000001F993FF8B80"` | 返回对象类型 `System.NullReferenceException`、`size: 160`、`methodTable` 及全部实例字段（含 `_message @ 0x000001F993FF8C70`、`_stackTrace`、`_ipForWatsonBuckets`） | **通过** |
| P2-1c | `vs_clr_dump_heap_stats` | `typeFilter: "Exception", topN: 10` | 汇总 232 个匹配对象（6,848 字节），按总字节降序输出类型统计 | **通过** |
| P2-1d | `vs_clr_gchandles` | `handleKind: "Pinned", maxResults: 10` | 准确枚举 Pinned GC 句柄地址、对象地址及目标类型 | **通过** |
| P2-2 | 非异常 Dump 摘要兜底 | `vs_debugger_get_crash_summary()` | 单次调用即返回 `hasException: false`、`summaryKind: "hang_or_manual_dump"`、识别 `TID 18104` 为 `ui_dialog_popup`（`MessageBox.ShowCore`）、符号加载率 `8/75`，并自动附带 ClrMD 检出的 `System.NullReferenceException` 摘要 | **通过** |
| P2-3 | 类型化字符串读取增强 | `vs_debugger_read_memory_typed`（`cstring` @ `0x00007FFA50A66608`；`dotnet_string` @ `0x000001F993FF8C70`） | `cstring` 读出 `"::SetCallback callback="`；`dotnet_string` 读出 `"未将对象引用设置到对象的实例。"`（`length=15, layout=dotnet_string_x64`） | **通过** |

---

## 4. 总结

本次 `0.1.32.0` 迭代已通过全部自动化单元测试（`Protocol.Tests` 101/101 × 2 TFM、`Host.Tests` 252/252）与 VS 18.9 实验实例混合模式全量转储在线验收，P0/P1/P2 目标能力全部闭环。
