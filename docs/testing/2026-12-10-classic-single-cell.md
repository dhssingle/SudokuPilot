# Classic Easy 单格回读验证

2026-12-10 在 Microsoft Sudoku 2.13.10222.0 的 Classic Easy 普通局验证。使用数字主题，游戏客户区为 1284×925 物理像素，DPI 120。

1. 前台运行 SudokuPilot `capture`，自动定位 81 格。R1C1 的屏幕中心为 (480,428)。
2. 根据同一画面手工录入整盘，运行 `solve` 确认唯一解。R1C1 的建议为 `9`。
3. 通过 Windows Computer Use 选中目标格，确认高亮位置后按 `9`。游戏在 R1C1 显示蓝色 `9`，同数字高亮随之更新。
4. 再次运行 `capture`。回读的目标格与游戏可见结果一致。最小化游戏后复测捕获，命令报告游戏不在前台，并在生成截图前停止。

| 输入前 | 输入后 |
| --- | --- |
| ![R1C1 为空白](assets/classic-single-cell/before.png) | ![R1C1 已填入蓝色的 9](assets/classic-single-cell/after.png) |

Windows 图形捕获可用于桌面检查工具的目标窗截图。CLI 采用验证通过的前台 GDI 捕获以复用同一物理像素坐标系。CLI 自身的 `SendInput` 执行与失焦保护由 T08 接入和验收。
