# 批量游玩导航真机核对

在 Windows x64 上验证 Microsoft Sudoku 2.13.10222.0 的英文界面和数字主题，使用 .NET SDK 10.0.401。窗口与最大化客户区分别为 1284×884 和 2560×1389，均为 120 DPI。

| 路径 | 可用于识别的界面证据 | 本机截图 |
| --- | --- | --- |
| 主菜单 → Classic 或 Irregular | 三张主入口卡片各有独立标签。难度弹窗显示模式名和 Easy、Medium、Hard、Expert、Master、Grandmaster 六个按钮。 | `artifacts/b01-main/`、`artifacts/b01-classic-menu/`、`artifacts/b01-irregular-menu/` |
| Classic → Medium | 一次出现带本地、云端选项的 `Save Conflict`。后续观测进入 `Classic Medium`，棋盘标题明确给出模式及难度。普通局的 Back 返回主菜单。脚本遇到存档冲突应停止。 | `artifacts/b01-save-conflict/`、`artifacts/b01-classic-medium/` |
| 普通局完成 | 实测结果页含 `Congratulations!`、失误和难度等统计，以及 `Done`、`Play Again`。 | `artifacts/t08-classic-ordinary-complete/frame.png` |
| Daily Challenges → Calendar | 日历只有当月网格。橙色日格显示 `0/3`、`1/3` 或 `2/3`。三种挑战完成后显示绿色奖章。空白灰格对应月外的格子。窗口与最大化布局均未出现月份切换控件。 | `artifacts/b01-daily-calendar/`、`artifacts/b01-daily-calendar-maximized/` |
| Calendar → 11 月 1 日 | 详情页显示 `November 1`。Classic 和 Ice Breaker 卡片附带大号勾选奖章。可进入的 Irregular 卡片显示 Easy、XP 和棋盘图。棋盘状态显示 `Irregular Easy` 和三行目标。 | `artifacts/b01-daily-partial/`、`artifacts/b01-daily-irregular-start/` |
| 11 月 1 日 Irregular 胜利 → Done | 胜利标题先出现，奖励动画结束后才显示 `Done`。点击后游戏选中 11 月 2 日。重新打开 Calendar 可见 11 月 1 日变成绿色奖章。 | `artifacts/b01-daily-complete-ready/`、`artifacts/b01-daily-after-done/`、`artifacts/b01-daily-calendar-maximized/` |
| Calendar → 11 月 30 日 | 当天详情标题为 `Today`，初次观测三张卡片分别是 Classic Expert、Irregular Easy、Ice Breaker Medium。Ice Breaker 棋盘显示 12 步清除七块冰。挑战内 Back 会询问是否丢弃当前进度。 | `artifacts/b01-daily-today-maximized/`、`artifacts/b01-daily-ice-start/`、`artifacts/b01-leave-challenge/` |

日历范围以游戏开放的当月日期为准。Microsoft 说明 Windows 版无法游玩过去月份的 Sudoku 每日挑战，与真机单月界面一致。日历详情只显示月日或 `Today`，程序应结合 Windows 本地日期，并回读可见的日历日格与详情。玩家在结果页选择 `Play` 可能直接开启推荐挑战。自动批量采用 `Done`，重新定位刚通关的日期，按类型确认完成。 [Microsoft Q&A](https://learn.microsoft.com/en-us/answers/questions/5877724/how-to-play-previous-months-games-in-sudoku-with-p)

11 月 1 日 Irregular 的首次运行在 R1C5 的蓝色 9 回读不明确时安全停止，真机计数显示 0 次失误。窗口最大化后继续，最后两格完成并触发 `Challenge Complete`。11 月 30 日 Ice Breaker 在 12 步预算内用六步完成。运行日志位于 `artifacts/b01-daily-irregular-run.log`、`artifacts/b01-daily-irregular-resume.log` 和 `artifacts/b01-daily-ice-run.log`。普通局与各类型挑战的完整通关经验见 [单局 MVP 验收](2026-12-10-mvp-acceptance.md)。
