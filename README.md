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

填数时让游戏保持在前台。按 `F8` 暂停或继续，按 `Esc` 停止。切到其他窗口、切换虚拟桌面或锁屏都会中断游玩。如果回到游戏后原棋盘还在，可以重新运行 `run` 接着填。

## 连打普通局

先回到游戏主菜单。要连玩 10 局 Classic Easy，运行下面的命令。

```powershell
.\SudokuPilot.exe play --mode classic --difficulty easy --count 10
```

`play` 默认会请求 Windows 把游戏切到前台，随后最多等 45 秒让主菜单加载完成。想自己切回时，加 `--no-activate`。

`--mode` 可选 `classic` 或 `irregular`。难度从低到高是 `easy`、`medium`、`hard`、`expert`、`master` 和 `grandmaster`。每次确认胜利后才计一局。命令结束时会输出已完成的局数和停止原因。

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

用 `.\SudokuPilot.exe --help` 查看全部命令，或用 `.\SudokuPilot.exe play --help` 查看某条命令的参数。

## 从源码运行

安装 .NET 10 SDK 后，在仓库根目录运行下面的命令。

```powershell
dotnet run --project src/SudokuPilot -- --help
```

从源码运行其他命令时，把示例里的 `.\SudokuPilot.exe` 换成 `dotnet run --project src/SudokuPilot --`。如果要自己打包 AOT 版，可以参考 [Native AOT 发布命令](docs/testing/2026-12-12-native-aot-acceptance.md)。
