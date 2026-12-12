# SudokuPilot 批量游玩验收记录

验收对应 [批量游玩任务清单](../tasks/batch-gameplay/tasks.md)。真机使用 Windows x64 10.0.26200、Microsoft Sudoku 2.13.10222.0 英文数字主题和 120 DPI。菜单及日历的实测证据见 [B01 真机核对](2026-11-30-batch-navigation.md)。

## 已验证结果

| 场景 | 结果 | 本机证据 |
| --- | --- | --- |
| Classic Medium 连玩两局，2560×1389 | 完成 `2/2`，确认输入 91 次，停在第二局结果页，末局误填 0 次。 | `artifacts/b04-classic-medium-final.log` |
| Irregular Easy 连玩两局，1284×884 | 首局使用保留进度，随后自动开下一局。完成 `2/2`，确认输入 70 次，停在第二局结果页，末局误填 0 次。 | `artifacts/b04-irregular-easy-observation.log`、`artifacts/b04-irregular-complete/frame.png` |
| 11 月日历识别 | 窗口和最大化布局均识别出 30 个日期。月外空格不进入队列。完成奖章和部分完成日期详情与人工查看一致。 | `artifacts/b01-daily-calendar/`、`artifacts/b01-daily-calendar-maximized/`、`artifacts/b01-daily-partial/` |
| 11 月日历第一批 | 11 月 2–4 日共复核三项 Irregular。确认输入 30 次。F8 暂停后没有新增输入，继续后推进到返回日历，11 月 5 日记录为胜利待复核。 | `artifacts/b06-daily-batch-1.log` |
| 11 月日历第二批 | 重扫已完成状态，11 月 6–15 日共复核十项 Irregular。确认输入 123 次，未报告挑战失败。11 月 16 日胜利后未能确认日历页面，批次安全停止。 | `artifacts/b06-daily-batch-2.log` |
| 12 月 11 日日历 Dry-run | 31 个日期中 9 天全部完成、2 天有待办、20 天尚未开放。没有输入。 | `artifacts/b06-2026-12-11-dry-run.json`、`artifacts/b06-december-calendar/frame.png` |
| 12 月 11 日处理全部开放待办 | 12 月 9 日 Classic Easy 和 Irregular Hard，12 月 11 日 Classic Expert、Irregular Easy 和 Ice Breaker Medium 全部通关。五项共 72 次确认填数，未报告挑战失败。 | `artifacts/b06-2026-12-11-batch-4.log`、`artifacts/b06-december-calendar-after/frame.png` |
| 全部开放挑战已完成后复跑 | 返回 `complete`，跳过 33 项既有成果，20 个未来日期计为未开放，新增通关、输入和未扫描日期均为 0。 | `artifacts/b06-2026-12-11-rerun.json`、`artifacts/b06-2026-12-11-rerun.log` |

换月时游戏连续显示上月已结束和新月欢迎通知，程序按标题和关闭提示识别。未来日期为浅橙色。最后一项 Ice Breaker 胜利后，原批次在已选日期格变为白底绿框时停止并保留胜利待复核状态。游戏日历随后显示 33 项完成。加入选中完成样式的识别后，复跑通过全量核对。

## 构建与发布检查

- Release 构建 0 警告、0 错误，55 项 xUnit 测试通过。12 月 11 日补充了换月通知、31 天日历、未来日期颜色及选中完成日期的回归。
- 发布版位于 `artifacts/publish/win-x64/`，PE 目标为 AMD64（`0x8664`）。`SudokuPilot.exe` 和 `SudokuPilot.dll` 的 SHA-256 均与通过真机日历复跑的 Release 构建一致。
- 发布版 `play` 和 `daily` 的帮助及参数校验通过。普通局拒绝零局数，每日挑战拒绝缺少范围参数，均为零输入。离线 Classic 示例返回唯一解与 51 个建议，`run` 对 Ice Breaker 真机截图返回六步策略与零输入。
- 发布后桌面锁定时，`daily` 报告游戏失焦并以零输入停止。记录位于 `artifacts/b07-published-daily.json`。批次暂停期间零输入，恢复后重新读取状态。Esc 使用与单局相同的运行控制，单局实测详见 [MVP 验收](2026-12-10-mvp-acceptance.md#安全停止与-dpi)。

## 12 月 12 日 Irregular Grandmaster 回归

真机使用 Microsoft Sudoku 2.13.10222.0、英文数字主题、2560×1389 客户区和 120 DPI。修复前，普通局最后一格 R1C3 的蓝色区域阴影被识别为候选笔记。使用[该格裁图](../../samples/recognition/irregular-grandmaster-blank.png)复现误判，修复后同时验证同一背景中叠加的候选数字和既有蓝色填数样本。Release 构建无警告和错误，65 项 xUnit 测试通过。修复版在原棋盘只填入 `R1C3 = 1`，随后确认胜利。

```powershell
.\artifacts\publish\win-x64\SudokuPilot.exe play --mode irregular --difficulty grandmaster --count 10
```

首个验证批次完成 5 局，第 6 局因无法确认点击位置仍无遮挡而安全停止。该局单独补完后从主菜单重跑。最终批次使用默认超时，连续确认 10 局胜利，耗时 17 分 15 秒，540 次输入均通过回读。末局结果页显示 `Mistakes 0` 和 `Hints Used 0`。结果、输入日志和末局画面保存在 `artifacts/irregular-shadow-fix-grandmaster-10-20261212-173010/`。
