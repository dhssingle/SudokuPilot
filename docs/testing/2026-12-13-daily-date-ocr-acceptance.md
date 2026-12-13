# 每日挑战日期识别验收

Windows x64 10.0.26200，Microsoft Sudoku 2.13.10222.0 英文界面和数字主题，最大化客户区 2560×1389，120 DPI。真机命令均从待发布的 v0.1.1 ZIP 解压目录运行。

## 离线验证

用 3 月 10 日、4 月 1 日、5 月 1 日以及 7 月 1 日、5 日、6 日的失败截图证明全屏 OCR 无法取得日期卡片。局部 OCR 能确认目标日期和三张待办卡片，遇到相邻日期和全屏 OCR 冲突时拒绝返回卡片。见[日历截图样本](../../samples/recognition/README.md)和[回归测试](../../tests/SudokuPilot.Tests/ChallengeCalendarTests.cs)。

使用 .NET SDK 10.0.405 完成 Release 构建和 72 项测试。框架依赖版在 Windows Desktop Runtime 10.0.16 上验收，Native AOT 版由 ILCompiler 10.0.16 构建。两份发布日志均无警告，ZIP 解压后均通过 `--help`、离线求解和 Irregular 截图识别。构建工具版本覆盖了 [Microsoft 公告中的修复版本](https://github.com/advisories/GHSA-p3jp-9v83-76w9)。

## 真机验证

| 发布包 | 场景 | 结果 |
| --- | --- | --- |
| Native AOT 和框架依赖版 | 在历史日历打开 2026 年 7 月 1 日，两个包分别执行 `daily --all-unfinished --dry-run` | 两个包均读到准确日期以及 Classic Easy、Irregular Easy、Ice Breaker Hard 的三张完成卡片，Dry-run 输入为 0。同一页面上的 v0.1.0 Native AOT 读到 0 张卡片。 |
| Native AOT | 2026 年 12 月 13 日批量每日挑战 | Classic Easy、Irregular Easy、Ice Breaker Hard 全部通关，分别确认 9、10、8 次填数。复跑跳过 39 项已完成挑战，失败、输入和未扫描日期均为 0。 |
| 框架依赖版 | 2026 年 12 月 13 日复跑日历 | 跳过 39 项已完成挑战，失败、输入和未扫描日期均为 0。 |
| 框架依赖版 | Classic Easy 普通局 | 通关 1 局，40 次填数均通过回读，到达目标局数后退出。 |

历史日历验收后恢复系统时间。框架依赖版尝试打开 2025 年 12 月 1 日的每日挑战时未能确认页面，零填数停止；实际通关使用当前日期的普通局。真机报告、构建日志与 ZIP 校验清单位于本机 `artifacts/releases/v0.1.1/`。
