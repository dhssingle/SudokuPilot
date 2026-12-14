# 发布 Windows x64 版本

推送形如 `v0.1.2` 的版本标签后，GitHub Actions 会从标签对应的提交构建 Windows x64 发布包。先把要发布的提交推送到远端，再给该提交打标签。

```powershell
git tag -a v0.1.2 -m "v0.1.2"
git push origin v0.1.2
```

`Release Windows x64` 会运行测试，解压两种发布包并验证启动、离线求解和盘面识别。都通过后才发布 GitHub Release，附带 Native AOT ZIP、框架依赖版 ZIP 和 `SHA256SUMS.txt`。AOT 版解压即可运行，框架依赖版需要 .NET 10 Desktop Runtime x64。

想先检查发布包，可以从 Actions 页面手动运行这个 workflow。手动运行会生成可下载的构建产物，不发布 Release。上传中断时可重跑 GitHub Actions，流程会继续处理同一标签的草稿。已经发布的 Release 会保留原有附件。

游戏的前台操作和批量游玩仍需在 Windows 真机验收。
