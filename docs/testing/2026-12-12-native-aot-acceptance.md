# SudokuPilot Windows x64 Native AOT 验收记录

关联 [实施计划](../plans/native-aot.md) 和 [任务清单](../tasks/native-aot/tasks.md)。本机原始证据位于 `artifacts/native-aot-implementation-20261212-183851/`。

## 构建与发布

- 构建机为 Windows x64 10.0.26200。普通 Release 构建和 66 项 xUnit 测试通过。应用与测试均关闭默认 JSON 反射。
- 旧 SDK 10.0.401 默认使用 ILCompiler 10.0.12，NuGet 审核报告了高严重性告警。正式验证改用 SDK 10.0.405 及 ILCompiler 10.0.16，保留 NuGet 审核并将警告视作错误。AOT 发布成功。[Microsoft 安全公告](https://github.com/advisories/GHSA-p3jp-9v83-76w9)
- 发布文件为 `artifacts/publish/win-x64-aot/SudokuPilot.exe`。PE 架构为 AMD64（`0x8664`），无 CLR 头。下列验证使用的 EXE 的 SHA-256 为 `BBE60A8C56008C7B1AD4318F93ACC19618637CE28E617B289C77A16921181737`。

```powershell
dotnet publish src/SudokuPilot/SudokuPilot.csproj -c Release -r win-x64 -p:PublishAot=true -p:TreatWarningsAsErrors=true -p:ILLinkTreatWarningsAsErrors=true -o artifacts/publish/win-x64-aot
```

## 离线验证

| 场景 | 结果 | 本机证据 |
| --- | --- | --- |
| 依赖框架版与 AOT 版对照 | 两种发布版各通过 12 个对照用例，覆盖帮助、棋盘 JSON、无效输入、截图读写、完整 HUD、已结束画面、人工修正、Dry-run 及普通局和每日挑战的错误报告。校核了 JSON、标准错误和退出码。 | `baseline/cases.json`、`framework-replay/comparison.json`、`aot-replay/comparison.json` |
| 无现代 .NET 运行时的 Windows x64 | 在 Windows Sandbox 10.0.26100 内核对没有 `dotnet.exe` 和共享运行时目录。同一 AOT EXE 的帮助、离线 Classic 求解和棋盘识别均返回 0。 | `sandbox-output/verification.json` |

离线对照允许耗时和输出目录值随运行变化，包含空值与数组在内的其余 JSON 结构和数据逐项一致。

## 真机验证

真机游戏为 Microsoft Sudoku 2.13.10222.0 英文界面和数字主题，Windows 使用英语（美国）OCR。已从 2560×1389、120 DPI 的 Classic Grandmaster 棋盘捕获画面并识别活动标题、计时器及 14 个玩家已填数字。对同一画面 Dry-run 返回 42 项建议，输入次数为 0。证据位于 `live-20261212-185118/live-read/`。

| 场景 | 结果 | 本机证据 |
| --- | --- | --- |
| Classic Grandmaster 普通局 | 默认超时下连续确认 10/10 局胜利，537 次输入均通过回读，耗时 18 分 04 秒。保留的前 9 局结果画面显示误填计数为 0。 | `live-20261212-185118/classic/` |
| Irregular Grandmaster 普通局 | 2202×1150 客户区、120 DPI，默认超时下连续确认 10/10 局胜利，545 次输入均通过回读，耗时 16 分 12 秒。10 局结果画面均显示误填计数为 0。 | `irregular-windowed-retry-20261212-191906/irregular/` |
| 每日挑战零待办 | 当月开放日期均已复核，跳过 36 项已完成挑战，57 项尚未开放，新增输入、失败和未扫描日期均为 0。 | `live-20261212-185118/daily/` |
| 安全停止 | Irregular 棋盘按 Esc 时已有 2 次确认填数，窗口最小化时已有 1 次确认填数。两次均返回对应停止原因，日志中的输入次数与报告一致。 | `irregular-windowed-20261212-191501/controls/` |

Irregular 最大化测试时，Windows 任务栏预览遮住游戏的数字 8 和 9，程序安全停止。调整到 2202×1150 客户区后恢复填数。首个窗口批次确认 1 局胜利后失焦停止，恢复焦点后另起批次。中断记录分别位于 `irregular-retry-20261212-191045/irregular/` 和 `irregular-windowed-20261212-191501/irregular/`。

### 历史每日挑战补验

在原验收机上临时将系统日期分别设为 2026 年 11 月 30 日和 10 月 1 日，以打开仍有待办的历史日历。每次均记录回拨和恢复时间，验收结束后系统日期恢复为 2026 年 12 月 12 日。以下均使用同一份 AOT 发布版和默认超时。

| 场景 | 结果 | 本机证据 |
| --- | --- | --- |
| 11 月日历 | 11 月 17 日至 22 日的 6 项 Irregular 均通过胜利和日历标记复核。在预设的回拨时限到达时结束批次，保留了已复核的逐项日志。 | `historical-daily-20261212-194220/` |
| 10 月 1 日 Classic Medium、Irregular Easy | 通过 `daily --all-unfinished` 分别确认 13 次和 8 次填数，两项均获胜并在日历复核。 | `historical-october-20261212-194828/result.json` |
| 10 月 1 日 Ice Breaker Easy | 窗口模式下填入 `R7C5 = 9` 后，程序无法持续确认破冰计数，按超时保护停止。随后识别截图确认该数字已填入。最大化后重新读到已清除 2/6、剩余 10 步，用 `run --mode ice-breaker` 完成剩余 5 次填数并确认挑战胜利。 | `historical-october-20261212-194828/ice-maximized-plan.json`、`historical-ice-resume-20261212-195245/` |
| 10 月日历复跑 | 重启游戏后再次执行 `daily --all-unfinished`。10 月 1 日三种模式均为已完成，90 项尚未开放，新增输入和未扫描日期均为 0。 | `historical-ice-resume-20261212-195245/daily-rerun.json` |
