# Microsoft Sudoku 游戏规则实测

目标版本为 Microsoft Sudoku 2.13.10222.0。以下记录来自 2026-12-10 在本机 Windows x64 的数字主题测试。对应 [实施计划](ImplementationPlan.md) 与 [任务清单](tasks/mvp/tasks.md)。

## Classic

- 普通局使用固定的 3×3 宫。开始后可选中空格并从键盘或游戏数字区输入。预设数字在采样画面为黑色，已接受的玩家数字为蓝色。[单格回读记录](testing/2026-12-10-classic-single-cell.md)
- 2026-12-10 的 Easy 每日挑战显示 `0/3 columns`、`Mistakes: 0/3`。SudokuPilot 自动填写 14 格完成三列后识别到 `Challenge Complete`。
- 普通 Classic Easy 填满后进入 `Congratulations!` 结果页，显示 `Best Time`、`Mistakes` 和 `Hints Used`。真机验收结果页的失误与提示均为 `0`。

## Irregular

2026-12-10 的 Medium 每日挑战显示 `0/3 rows` 和 `Mistakes: 0/3`。区域内细灰线与区域之间的深色描边及彩色光晕可区分。实测布局有九个上下左右连通的区域，每区九格。[标注棋盘](../samples/recognition/README.md)

SudokuPilot 自动填完第三行后显示 `Challenge Complete`，尚有空格时结束。Irregular Easy 普通局的不同区域布局经标注复核。逐格填完后显示 `Congratulations!`，结果页显示 0 次失误、0 次提示。

## Ice Breaker Daily Challenge

2026-12-10 的 Easy 挑战显示 `0/6 Cleared` 和 `13 Moves`。冰块遮住格子，当前截图无法确认下面的数字。冰块消失后，实测格子显示为空白。

| 操作 | 动画结束后的实测结果 |
| --- | --- |
| R1C2 填 `6` | 步数 13→12。R2C2 裂纹加重，R7C2 清除。冲击波同列经过其他数字和仍有冰的 R2C2。 |
| R2C4 填 `5` | 步数 12→11。同一行的 R2C2 清除，同一列的 R7C4 从完整变为有裂纹。 |
| R3C4 填 `1`，R3C5 填 `6` | R7C4 裂纹加重，R3C1 经两次命中后清除，R6C5 开始开裂。剩余 9 步。 |
| R4C5 填 `1` | R4C8 清除，R6C5 裂纹加重。剩余 8 步。 |
| R6C4 填 `3` | 同时清除 R6C5 和 R7C4。目标显示 `6/6 Cleared`、`7 Moves`，随后游戏显示 `Challenge Complete`，盘面尚有空格。 |

真机观察到完整、有一些裂纹和高度破裂三种外观，依次受击后清除。实测填数每次扣一步，同一行和列的多个冰块可被同一步击中。开始和首步后的标注裁图见 [真机识别样本](../samples/recognition/README.md)。本次操作由试验工具人工选格，SudokuPilot 自动规划的真机验收见 T10。

![Ice Breaker 显示 Challenge Complete](testing/assets/ice-challenge-complete.png)

作为独立自动验收，SudokuPilot 在 2026-12-09 的 Ice Breaker Medium 关卡读到 11 步内清除七块冰的目标。程序自动填入六格，每步按实际裂纹和剩余步数重新规划，最终读到 `Challenge Complete`。该关卡初始盘面也加入了离线识别回归。
