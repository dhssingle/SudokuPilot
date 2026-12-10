# SudokuPilot MVP 真机验收

2026-12-10 完成 [MVP 任务清单](../tasks/mvp/tasks.md) 的验收。测试使用 Windows x64 10.0.26200、.NET SDK 10.0.401、Windows Desktop Runtime 10.0.12，以及 Microsoft Sudoku 2.13.10222.0 的英文界面和数字主题。Windows 英语（美国）OCR 用于读取挑战目标、计数及结果提示。

## 通关与误填

下表以游戏结果页判定通关，客户区尺寸以物理像素记录。各通关场景均在 DPI 120 下执行。

| 模式与入口 | 关卡与客户区 | 通关结果 | 误填观察 |
| --- | --- | --- | --- |
| Classic 普通局 | Easy，1284×925 单格验证，2560×1389 自动执行 | `Congratulations!`。先完成一次单格试验，随后从保留盘面自动填完。 | 结果页显示 0 次失误、0 次提示 |
| Classic Daily Challenge | 2026-12-10 Easy，2560×1389 | 自动填入 14 格，完成三列并读到 `Challenge Complete`。 | 14 次输入均已确认，未观察到误填 |
| Irregular 普通局 | Easy，2560×1389 开始，1284×884 完成 | 动态识别区域。回读拒绝后从保留盘面继续，最后读到 `Congratulations!`。 | 结果页显示 0 次失误、0 次提示 |
| Irregular Daily Challenge | 2026-12-10 Medium，2560×1389 | 从实际盘面累计填入 10 格，完成三行并读到 `Challenge Complete`。 | 两行完成时失误计数为 `0/3`，后续未观察到误填 |
| Ice Breaker Daily Challenge | 2026-12-09 Medium，2560×1389 | 在 11 步预算内填入六格并清除七块冰，读到 `Challenge Complete`。 | 六次尝试均得到回读确认，未观察到误填 |

每日挑战的历史关卡、胜利判据和破冰规则见 [游戏规则实测](../GameRules.md)。已入库的证据包含 [Classic 单格输入前后截图](2026-12-10-classic-single-cell.md)、[三种模式识别样本](../../samples/recognition/README.md) 和 [Ice Breaker Easy 规则试验的通关画面](assets/ice-challenge-complete.png)。

## 安全停止与 DPI

| 场景 | 结果 |
| --- | --- |
| Classic 普通局 F8 暂停与继续、Esc 停止 | 暂停期间无输入。继续后重新校验盘面。Esc 终止后游戏保留已接收的数字，可重新运行。 |
| 游戏离开前台 | 捕获拒绝，并提示重新进入游戏窗口。 |
| 棋盘识别或输入回读不确定 | Classic 受到指针遮挡时停止。Irregular 遇到低置信度蓝色数字时停止，核对游戏已接受上次输入后从现有棋盘恢复。 |
| 同时启动两个真机执行进程 | 第二个执行进程拒绝开始，输入次数为 0。 |
| DPI 120 窗口最大化 | Classic 客户区从 1284×925 变为 2560×1389，两次都定位到 81 格，首格屏幕中心从 (480,428) 更新为 (497,299)。 |
| DPI 96 窗口与真机 Dry-run | Irregular Easy 客户区为 1026×739，棋盘为 494×494。定位 81 格，首末格屏幕中心为 (453,385) 与 (892,824)。自动识别模式，生成 38 个动作，输入次数为 0，前后 81 格识别结果一致。 |

真机原始证据保存在验收机器的 `artifacts/`。Classic 暂停及完成日志为 `t08-classic-controls-recheck.log` 与 `t08-classic-ordinary-finish.log`。Irregular 回读与窗口模式完成日志为 `t09-irregular-ordinary-live.log` 与 `t09-irregular-windowed-root-check.log`。Ice Breaker Medium 日志为 `t10-ice-medium-live.log`。DPI 96 的前后帧在 `t11-irregular-dpi96-grid/` 与 `t11-irregular-dpi96-after/`，对应执行结果为 `t11-irregular-dpi96-dry-run.json`。

## 构建与离线回归

Release 构建为 0 警告、0 错误。41 项 xUnit 测试全部通过，覆盖共享求解器、数字和区域识别、挑战进度与完成提示、破冰策略、回读校验及离线 Dry-run。执行 [README](../../README.md) 中的发布命令后，发布版 PE 标识为 AMD64（`0x8664`）。

| 发布版命令 | 验证结果 |
| --- | --- |
| `--help` | 列出 `capture`、`recognize`、`solve`、`run`。 |
| `solve --input samples/classic/board.json` | 返回唯一解及 51 个填数建议。 |
| `capture --input IMAGE --output DIRECTORY` | 在 DPI 96 的真机截图中定位并切出 81 格。 |
| `recognize --mode irregular --input IMAGE` | 显式模式下识别整盘。 |
| `run --mode auto --dry-run --input IMAGE` | 同一截图自动识别为 Irregular，返回 38 个动作、0 次输入。 |

真机通关覆盖表中的难度、日期、英文数字主题和 DPI 120。DPI 96 覆盖捕获、坐标、识别及 Dry-run。其他界面语言、主题、缩放值和挑战组合待实测。
