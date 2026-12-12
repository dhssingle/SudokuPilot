# SudokuPilot

SudokuPilot 是面向 Windows x64 的 Microsoft Sudoku CLI。它可以识别并自动求解已打开的棋盘，也可以连续游玩 Classic、Irregular 普通局，或批量完成 Classic、Irregular 和 Ice Breaker 每日挑战。单局验证见 [MVP 验收记录](docs/testing/2026-12-10-mvp-acceptance.md)。

## 构建与运行

从源码构建需要 Windows x64 和 .NET 10 SDK。下方命令生成依赖框架的发布版，运行时需要 .NET 10 Desktop Runtime x64。真机操作使用 Microsoft Sudoku 的英文界面和数字主题，游戏状态读取需要 Windows 安装英语（美国）OCR。

```powershell
dotnet build SudokuPilot.slnx -c Release
dotnet test SudokuPilot.slnx -c Release --no-build
dotnet publish src/SudokuPilot/SudokuPilot.csproj -c Release --self-contained false -o artifacts/publish/win-x64
.\artifacts\publish\win-x64\SudokuPilot.exe --help
```

下面的示例均从仓库根目录执行。使用发布版时，将 `dotnet run --project src/SudokuPilot --` 替换为 `.\artifacts\publish\win-x64\SudokuPilot.exe`。

### Windows x64 Native AOT

Native AOT 发布需要已更新的 .NET 10 SDK、Visual Studio 的 C++ 桌面开发工具及 Windows SDK。验证使用 SDK 10.0.405 和 ILCompiler 10.0.16。[Native AOT 部署要求](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/?tabs=windows)

```powershell
dotnet publish src/SudokuPilot/SudokuPilot.csproj -c Release -r win-x64 -p:PublishAot=true -o artifacts/publish/win-x64-aot
.\artifacts\publish\win-x64-aot\SudokuPilot.exe --help
```

在 Windows x64 上可直接运行 AOT 版的 `SudokuPilot.exe`，无需安装 .NET 运行时。两种发布版使用相同的命令参数。验证环境和各场景的结果见 [Native AOT 验收记录](docs/testing/2026-12-12-native-aot-acceptance.md)。

## 离线求解

```powershell
dotnet run --project src/SudokuPilot -- solve --input samples/classic/board.json
```

`cells` 为九行九列的 JSON 数组。数字 `1` 到 `9` 表示已知值，`0` 表示确认空白，`null` 表示状态未知。Irregular 棋盘使用同样大小的 `regions` 数组，区域 ID 为 `0` 到 `8`，每个区域含九个上下左右连通的格子。省略 `regions` 时使用 Classic 的 3×3 宫。结果中行列从 `1` 开始编号。存在多个解时，`suggestions` 只列出所有可行解中取值一致的确认空白格。

## 捕获棋盘

```powershell
dotnet run --project src/SudokuPilot -- capture --output artifacts/live
dotnet run --project src/SudokuPilot -- capture --input artifacts/live/frame.png --output artifacts/offline
```

真机截图时先进入棋盘，再运行命令并切回游戏前台。默认等待 20 秒。结果包含原始帧、棋盘裁图、单元格图片、网格叠加图和坐标报告。自动定位失败时，可检查 `frame.png` 后使用 `--board X,Y,WIDTH,HEIGHT` 指定完整棋盘区域，坐标以图像左上角为原点。输出目录应为空或尚未创建。

## 识别棋盘

```powershell
dotnet run --project src/SudokuPilot -- recognize --mode auto --input artifacts/live/frame.png
```

识别结果包含数字、空白、候选笔记、未知格、冰块、置信度及区域映射。用 `--output DIRECTORY` 保存区域编号叠加图和未知格图片。用 `--mode classic`、`--mode irregular` 或 `--mode ice-breaker` 显式指定模式。`--corrections FILE` 可提供 `cells` 修正项数组，每项支持 `row`、`column`、`state` 和相应的 `digit`，也可提供完整的 `regions` 矩阵。区域修正经过九区连通性校验，冰遮挡格保留为未知状态。

完整游戏帧可用 Windows 英语 OCR 读取英文游戏标题、每日挑战进度和完成提示。棋盘数字仍由内置模板处理。识别报告的 `hud` 字段记录读到的进度，可用 `recognize` 复查挑战结束截图。

## 自动填数

```powershell
dotnet run --project src/SudokuPilot -- run --mode auto --dry-run
dotnet run --project src/SudokuPilot -- run --mode classic
dotnet run --project src/SudokuPilot -- run --mode irregular
dotnet run --project src/SudokuPilot -- run --mode ice-breaker
```

先进入数字主题棋盘，启动命令后切回游戏并保持在前台。Dry-run 只输出计划，也可以用 `--input IMAGE` 从本地截图生成计划。实际填数会先确认游戏窗口、已选中的空格和游戏数字按钮，然后逐步回读。`F8` 暂停或继续，`Esc` 紧急停止。`--interval-ms` 可调整操作间隔。JSON 结果包含确认填数次数、尝试次数和停止原因，逐步日志写入标准错误。

Ice Breaker 每步根据实测的横纵冲击规则、冰块状态和剩余步数重新规划。用包含挑战状态栏的完整图片做 Ice Breaker Dry-run 时，报告当前可验证的下一步以及该步所在计划的步数。

## 批量游玩

普通局从游戏主菜单启动。用 `play` 指定 `classic` 或 `irregular`、难度和局数，每次确认结果页胜利后计一局。难度包括 Easy、Medium、Hard、Expert、Master 和 Grandmaster。

```powershell
dotnet run --project src/SudokuPilot -- play --mode classic --difficulty grandmaster --count 10
dotnet run --project src/SudokuPilot -- play --mode irregular --difficulty grandmaster --count 10
dotnet run --project src/SudokuPilot -- daily --all-unfinished
```

`daily` 可从主菜单、每日挑战详情或日历启动。程序检查 Windows 版日历已开放的当月日期，游玩尚未完成的三种挑战，通关后返回日历复核对应标记。批次中止后可回到日历重新运行，程序重新读取已完成状态。如果游戏长期挂起后仍显示上月日期，先重启游戏刷新日历。

两个命令都支持 `--dry-run`，只报告当前画面可确认的信息，菜单和棋盘均零输入。启动命令后切回游戏并保持在前台，按 F8 暂停或继续，按 Esc 或 Ctrl+C 停止。JSON 结果记录完成数量、输入次数和停止原因。每日挑战结果另列出未扫描日期。

### 真机验收

2026 年 12 月 12 日在 Microsoft Sudoku 2.13.10222.0 上使用 Windows x64 发布版及默认超时验证。

| 场景 | 结果 |
| --- | --- |
| Classic Grandmaster 普通局 | 连续胜利 10/10 局，537 次填数均通过回读。 |
| Irregular Grandmaster 普通局 | 连续胜利 10/10 局，540 次填数均通过回读。 |
| 当日全部未完成的每日挑战 | Classic Easy、Irregular Easy 和 Ice Breaker Hard 均通关，3/3 项在日历复核，未扫描日期为 0。 |

Irregular 空白格的区域阴影识别修复和真机复测见 [批量游玩验收记录](docs/testing/2026-12-10-batch-gameplay-acceptance.md)。

## 等待超时

启动后等待游戏切到前台默认 20 秒。等待棋盘就绪默认 10 秒，确认菜单或日历页面切换默认 45 秒，单次填数回读默认 12 秒，胜利结果确认默认 15 秒。

`capture`、`recognize`、`run`、`play` 和 `daily` 支持 `--timeout-seconds N`。指定 1 到 300 的整数后，本次命令涉及的各项等待分别使用该时限。`run` 的 `--interval-ms` 用于调整操作间隔。

```powershell
.\artifacts\publish\win-x64\SudokuPilot.exe daily --all-unfinished --timeout-seconds 60
```
