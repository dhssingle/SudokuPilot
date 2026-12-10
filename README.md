# SudokuPilot

SudokuPilot 是面向 Windows x64 的 Microsoft Sudoku CLI。开发状态见 [MVP 任务清单](docs/tasks/mvp/tasks.md)。

## 离线求解

```powershell
dotnet run --project src/SudokuPilot -- solve --input samples/classic/board.json
```

`cells` 为九行九列的 JSON 数组。数字 `1` 到 `9` 表示已知值，`0` 表示确认空白，`null` 表示状态未知。Irregular 棋盘使用同样大小的 `regions` 数组，区域 ID 为 `0` 到 `8`，每个区域含九个上下左右连通的格子。省略 `regions` 时使用 Classic 的 3×3 宫。结果中行列从 `1` 开始编号。存在多个解时，`suggestions` 只列出所有可行解中取值一致的确认空白格。
