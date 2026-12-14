# Windows 虚拟桌面后台截图与输入实验

2026-12-14 在 Windows 11 x64 Build 26200、Microsoft Sudoku 2.13.10222.0、.NET 10.0.401 上实测。游戏客户区为 1798 × 1316，DPI 为 120。

## 复现

在任务视图中将 Microsoft Sudoku 移到另一个虚拟桌面。保持游戏窗口展开，在当前桌面运行独立测试程序。

```powershell
dotnet run --project tools/background-desktop-probe -- artifacts/probe-capture
```

程序使用 Windows Graphics Capture 抓取游戏的 `CoreWindow`，用外层 `ApplicationFrameWindow` 确认游戏所属虚拟桌面，输出 `before.png`、`after.png` 和采集时间戳。默认只截图。

输入实验先从截图确认目标按钮，再使用新的输出目录并传入当前游戏客户区坐标。下面的坐标对应本次测试的 **Done** 按钮。

```powershell
dotnet run --project tools/background-desktop-probe -- artifacts/probe-click --click 709 941
```

程序要求游戏位于非当前桌面、未最小化，且首次截图成功。随后仅向游戏窗口提交一对鼠标按键消息，记录前台窗口，并在约 0.75 秒和 3 秒后抓图。退出码 0 表示采集成功。点击是否生效需要查看截图中的游戏状态。

## 实测结果

| 项目 | 观察 |
| --- | --- |
| 后台截图 | 游戏位于非当前桌面且被 Shell 隐藏。连续获得三张带新时间戳的有效图像，前后帧的结算动画区域有 1,024 个像素变化。 |
| 后台点击 | `WM_LBUTTONDOWN` 与 `WM_LBUTTONUP` 入队成功。两次试验均停留在结算页，复测约 3 秒后 **Done** 按钮区域与点击前逐像素一致。 |
| 当前桌面 | 前台窗口的采样值一致。测试程序只向目标窗口发消息，鼠标坐标在测试期间有变化。测试结束后已恢复游戏原来的桌面和最小化状态。 |

复测截图保存在本地 `artifacts/background-desktop-probe/20261214-092219-verdict/`。本次验证了跨桌面截图。定向鼠标消息未触发游戏操作，后台填数闭环未通过。
