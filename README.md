# SudokuPilot

SudokuPilot 是一个 Windows 命令行工具，可以帮你在 Microsoft Sudoku 里填完一局、按指定难度连打几局，或清掉日历里尚未完成的每日挑战。

## 下载

在 Windows x64 上下载 ZIP，解压后在该目录打开 PowerShell。[GitHub Releases](https://github.com/dhssingle/SudokuPilot/releases/latest)

- `win-x64-aot.zip` 结尾的是 Native AOT 版，解压就能运行。
- `win-x64-framework-dependent.zip` 结尾的是框架依赖版，需要先安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)。

把 Microsoft Sudoku 切到英文界面和数字主题，并确认 Windows 已安装英语（美国）的 OCR 组件。

## 先试一局

在游戏里打开一张棋盘，然后运行下面的命令。命令启动后，在 20 秒内切回游戏。`--dry-run` 只读盘和求解，全程零点击。

```powershell
.\SudokuPilot.exe run --mode auto --dry-run
```

确认识别结果后，去掉 `--dry-run` 就会开始填数。也可以用 `--mode classic`、`--mode irregular` 或 `--mode ice-breaker` 指定棋盘类型。

```powershell
.\SudokuPilot.exe run --mode auto
```

> [!IMPORTANT]
> 自动游玩期间请保持游戏在前台，别操作鼠标或键盘。需要临时用电脑时，先按 `F8`，等到出现暂停提示再操作。用完切回原来的游戏画面，再按 `F8` 继续。按 `Esc` 可停止。

游玩时切到其他窗口、切换虚拟桌面或锁屏可能中断任务。如果回到游戏后原棋盘还在，可以重新运行 `run` 接着填。

## 连打普通局

先回到游戏主菜单。要连玩 10 局 Classic Easy，运行下面的命令。

```powershell
.\SudokuPilot.exe play --mode classic --difficulty easy --count 10
```

`play` 默认会请求 Windows 把游戏切到前台，随后最多等 45 秒让主菜单加载完成。想自己切回时，加 `--no-activate`。

`--mode` 可选 `classic` 或 `irregular`。难度从低到高是 `easy`、`medium`、`hard`、`expert`、`master` 和 `grandmaster`。

每次确认胜利后才计一局。还有下一局时，工具会点击跳过结算动画，选择 `Play Again` 开同一难度的新题。最后一局停在结算页。命令结束时会输出已完成的局数和停止原因。

想加快普通局填数，可以在 `play` 或 `run` 后加 `--speed balanced` 或 `--speed fast`。默认用 `safe`。加速档会缩短等待，每次填数后仍会核对完整棋盘。Ice Breaker 和每日挑战沿用原来的等待时间。

## 清每日挑战

从主菜单、Daily Challenges 概览或日历启动。程序会检查**当月已开放**的日期，跳过已完成的挑战。Classic、Irregular 和 Ice Breaker 都支持。

```powershell
.\SudokuPilot.exe daily --all-unfinished
```

中途停了，可以回到日历再跑一次。程序会重新读取完成标记。如果游戏还显示上个月的日历，先重启游戏刷新日期。

`play` 和 `daily` 也支持 `--dry-run`。游戏切换页面或加载较慢时，可以加 `--timeout-seconds 60` 延长每一步的等待时间。

## 截图和离线求解

打开棋盘，运行 `capture` 后切回游戏。输出目录需为空或尚未创建。随后可以把保存的 `frame.png` 交给 `recognize`，检查识别到的数字和区域。

```powershell
.\SudokuPilot.exe capture --output .\capture
.\SudokuPilot.exe recognize --input .\capture\frame.png
```

已知棋盘也可以直接用 `solve --input board.json` 求解。JSON 里的 `0` 表示空白，`null` 表示未知。[棋盘 JSON 示例](samples/classic/board.json)

## 参数速查

用 `.\SudokuPilot.exe --help` 查看全部命令，也可以直接运行或用 `help`。在命令后加 `--help` 就能查看它的参数，例如 `.\SudokuPilot.exe play --help`。

| 参数 | 适用命令 | 作用 |
| --- | --- | --- |
| `--help`、`-h` | 全部 | 显示帮助。放在命令后时，单独使用这个参数。 |
| `--mode MODE` | `run`、`recognize` | 指定棋盘类型。默认 `auto`，也可选 `classic`、`irregular` 或 `ice-breaker`。 |
| `--mode MODE` | `play` | 必填。普通局类型，可选 `classic` 或 `irregular`。 |
| `--difficulty DIFFICULTY` | `play` | 必填。可选 `easy`、`medium`、`hard`、`expert`、`master` 或 `grandmaster`。 |
| `--count N` | `play` | 必填。指定要赢多少局，必须是正整数。 |
| `--activate` | `play` | 请求 Windows 把游戏切到前台。默认启用。 |
| `--no-activate` | `play` | 由你手动切回游戏。与 `--activate` 互斥。 |
| `--all-unfinished` | `daily` | 必填。游玩当月已开放、尚未完成的每日挑战。 |
| `--dry-run` | `run`、`play`、`daily` | 只检查当前画面，零点击。`run` 给出填数建议，`play` 检查主菜单入口，`daily` 报告当前可见的挑战信息。 |
| `--input FILE` | `solve` | 必填。读取含 9×9 `cells` 的棋盘 JSON。省略 `regions` 时使用 Classic 的 3×3 宫。 |
| `--input IMAGE` | `capture`、`recognize`、`run` | 读取已有截图。省略时读取前台游戏窗口。`run` 使用截图时须同时加 `--dry-run`。 |
| `--board X,Y,WIDTH,HEIGHT` | `capture`、`recognize`、`run` | 手动指定完整棋盘的位置。以图像左上角为原点，用逗号分隔四个像素值。区域须在图像内且接近正方形。省略时自动定位。 |
| `--output DIRECTORY` | `capture`、`recognize` | 保存图片和诊断文件。用新目录或空目录。`capture` 默认保存到 `artifacts/capture-时间戳`。`recognize` 可以保存区域标注图和未知格截图。 |
| `--corrections FILE` | `recognize` | 读取 JSON 修正文件，可纠正单元格读数或替换区域映射。 |
| `--speed SPEED` | `run`、`play` | 选择普通局速度。按 `safe`（默认）、`balanced`、`fast` 的顺序，填数后首次检查分别等 300、220、120 毫秒。 |
| `--interval-ms N` | `run` | 自定义填数后首次检查的等待时间，接受 100–2500 的整数。安全档至少等 280 毫秒，Ice Breaker 至少等 700 毫秒。 |
| `--timeout-seconds N` | `capture`、`recognize`、`run`、`play`、`daily` | 把该命令用到的各阶段等待上限分别设为 `N` 秒，接受 1–300 的整数。 |

默认超时分别为前台 20 秒、棋盘就绪 10 秒、菜单或日历切换 45 秒、填数回读 12 秒、胜利确认 15 秒。

`--corrections` 中的 `cells` 可按 `row` 和 `column` 指定要修正的格子，行列都从 1 开始。`state` 可选 `given`、`entered`、`blank`、`notes` 或 `unknown`。填 `given` 或 `entered` 时同时提供 `digit`（1–9），其余状态省略 `digit`。`solve` 和 `--corrections` 的 `regions` 都是 9×9 数组，使用 0–8 的区域编号，每个区域必须有九个上下左右连通的格子。

## 从源码运行

安装 .NET 10 SDK 后，在仓库根目录运行下面的命令。

```powershell
dotnet run --project src/SudokuPilot -- --help
```

从源码运行其他命令时，把示例里的 `.\SudokuPilot.exe` 换成 `dotnet run --project src/SudokuPilot --`。如果要自己打包 AOT 版，可以参考 [Native AOT 发布命令](docs/testing/2026-12-12-native-aot-acceptance.md)。
