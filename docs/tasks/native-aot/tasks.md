# SudokuPilot Windows x64 Native AOT 任务清单

关联 [实施计划](../../plans/native-aot.md)、[仓库工作约定](../../../AGENTS.md) 和 [批量游玩验收记录](../../testing/2026-12-10-batch-gameplay-acceptance.md)。按前置依赖执行，达到对应验收条件并记录证据后勾选。

## 发布基线与 JSON 源生成

- [x] **A01 确认发布基线与 JSON 契约**
  - **目标与范围**　核对本机 .NET 10 SDK、C++ 构建工具、Windows SDK 和游戏版本，确认真机环境可用。整理六个命令的 JSON 使用点、内嵌数字模板和用于对照的依赖框架版输出。
  - **验收**　记录 AOT 试发命令、编译诊断及运行失败位置。基线覆盖现有棋盘和修正文件、成功与失败报告、枚举、空值和退出码。
  - **验证**　运行 `dotnet --info`，检查 Windows 工具链和 OCR。使用现有样本运行依赖框架版，对照 `artifacts/native-aot-check-20261212-180259/` 下的试发日志。
  - **结果**　确认 .NET SDK 10.0.401、Visual Studio C++ x64 工具、Windows SDK 和 Microsoft Sudoku 2.13.10222.0。依赖框架版 12 个对照用例通过，覆盖六个命令及完整截图的英文 OCR。命令、输出和退出码位于 `artifacts/native-aot-implementation-20261212-183851/baseline/`。

- [x] **A02 迁移 JSON 输入、输出和数字模板到源生成**
  - **前置**　A01。
  - **目标与范围**　为 `solve`、`capture`、`recognize`、`run`、`play`、`daily` 及内嵌模板声明编译期元数据。覆盖嵌套结果和枚举转换。
  - **验收**　关闭默认 JSON 反射后，测试可读写各类有效输入和预期输出。与 A01 基线核对字段、枚举值、空值、错误报告和退出码。Irregular 区域阴影样本及 Ice Breaker 样本继续通过。
  - **验证**　运行 Release 构建和 xUnit。覆盖棋盘文件及人工修正文件、模板读取、Dry-run、无效输入和批次结果。
  - **结果**　六个命令和数字模板使用生成的 `JsonTypeInfo`。禁用默认 JSON 反射后，66 项 xUnit 测试通过。两种新发布版的 12 个用例均与 A01 的字段、枚举、空值和退出码基线一致。

## Windows x64 原生发布与冒烟

- [x] **A03 建立可重复的 Windows x64 Native AOT 发布**
  - **前置**　A02。
  - **目标与范围**　整理 `win-x64` 的 AOT 发布方式和独立输出目录。核对 `System.Drawing`、WinRT OCR、Win32 互操作及控制台日志的发布诊断。
  - **验收**　干净构建可生成 x64 原生可执行文件，项目代码无未解决的裁剪或 AOT 警告。记录 SDK、工具链、发布命令、诊断和产物哈希，依赖框架版仍可按现有方式发布。
  - **验证**　按 [实施计划](../../plans/native-aot.md) 发布，检查 PE 架构与原生发布日志，记录 SHA-256，在未安装 .NET 运行时的 Windows x64 环境运行 `--help`。
  - **结果**　旧 SDK 的 ILCompiler 10.0.12 触发 NuGet 安全告警。使用 .NET SDK 10.0.405 和 ILCompiler 10.0.16，按警告视为错误的设置成功发布。产物为 AMD64 原生 PE，在无现代 .NET 运行时的 Windows Sandbox 通过帮助、求解及盘面识别。证据见 `artifacts/native-aot-implementation-20261212-183851/`。

- [x] **A04 验证两种发布版的 CLI、截图和 OCR**
  - **前置**　A03。
  - **目标与范围**　用同一批样本对比两种发布版的命令行为，并在真实游戏窗口验证截图和 Windows OCR。
  - **验收**　离线求解、截图导入导出、盘面与 HUD 识别、修正文件和 Dry-run 可用。帮助、无效参数和有结构化报告的失败路径返回约定退出码。真机能截图、识别并完成一次填数回读，Dry-run 零输入。
  - **验证**　用棋盘 JSON、标注裁图和含 HUD 的完整截图运行发布版。将 A03 无运行时环境的验证扩展到离线求解和识别。用真实窗口运行 `capture`、`recognize` 及 `run`，核对模式、难度、挑战状态及读写结果。
  - **结果**　两种发布版完成离线对照。AOT 版从真机 Classic Grandmaster 棋盘捕获 2560×1389、120 DPI 的画面，识别到活动标题、计时器和 14 个已填数字，Dry-run 给出 42 项建议、零次输入。完整 Ice Breaker 样本读到 12 步预算等 HUD 信息。证据见 `artifacts/native-aot-implementation-20261212-183851/`。

## 真机验收与交付

- [x] **A05 验收普通局、每日挑战和安全停止**
  - **前置**　A04。
  - **目标与范围**　使用已核对哈希的 AOT 发布版和默认超时，直接通过 CLI 验证批量玩法。覆盖 Classic 和 Irregular 普通局、三种每日挑战及安全停止。
  - **验收**　Classic Grandmaster、Irregular Grandmaster 分别连续确认 10 局胜利，输入均通过回读，结果页误填为 0，局数之外零开局。每日挑战覆盖 Classic、Irregular、Ice Breaker，确认实际通关并复核日历标记，未扫描日期为 0，复跑跳过已完成项。失焦和 Esc 停止后无新增输入。
  - **验证**　分别执行 `play --mode classic --difficulty grandmaster --count 10`、`play --mode irregular --difficulty grandmaster --count 10` 和 `daily --all-unfinished`。核对 JSON、逐步日志、末局截图、输入回读和误填记录。缺少某类型的可玩待办时，注明待补验场景。
  - **结果**　Classic、Irregular 连续 10 局分别通过，Esc 和失焦安全停止通过。Classic 的第 10 局有 CLI 胜利和输入回读记录，前 9 局保留了误填计数截图。回拨系统日期后，10 月 1 日的 Classic Medium、Irregular Easy 和 Ice Breaker Easy 均实际通关。Ice Breaker 在窗口模式的回读超时后安全停止，最大化后通过单局入口续完。重启游戏回到历史日历，复跑确认 3 项已完成，零新增输入、零未扫描日期。已恢复系统时间。见 [AOT 验收记录](../../testing/2026-12-12-native-aot-acceptance.md)。

- [x] **A06 完成发布说明与验收记录**
  - **前置**　A05。
  - **目标与范围**　在 README 增加 AOT 发布方式、构建与运行所需环境及产物路径。在 `docs/testing/` 记录实际命令、版本、产物哈希、验证矩阵和证据位置。
  - **验收**　发布流程可按文档复现，记录能追溯到实际真机使用的 AOT 产物。构建、离线和真机验证均有结果和证据。
  - **验证**　按文档复核发布命令、路径与链接，核对三种模式的真机日志、结果和截图。
  - **结果**　已更新 [README](../../../README.md) 的发布与运行说明。[AOT 验收记录](../../testing/2026-12-12-native-aot-acceptance.md) 包含产物哈希、离线与真机结果、历史日历的状态复核及原始证据路径。
