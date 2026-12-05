# Windows 版进度 / Handoff

更新：2026-12-03

## 现状

Windows 0.1.0 功能完整，代码、数据、测试、文档、CI、安装脚本均已入库（9 个提交，`main` 分支）。

- `src/Cham.Core`：国家/时区/语言目录、IP 共识（4 个接口）、时区与语言系统调用、设置存储、Helper 协议与客户端。
- `src/Cham.Helper`：按需 UAC 提权的 tzutil 执行器，命名管道白名单 4 个操作，空闲 15 分钟退出。
- `src/Cham.App`：主窗（列表 + Hero/IP/时区/语言/应用）、设置窗、托盘浮窗、Toast、深/浅主题、中英双语、托盘/自启/单实例。
- `tests/Cham.Core.Tests`：57 个测试全绿。
- `data/` 247 国、139 时区、438 语言；`flags/` 494 张 PNG。
- 离屏截图：`docs/screenshots/main-{light,dark}.png`、`settings-{light,dark}.png`、`flyout-{light,dark}.png`、`toast-{light,dark}.png`（由 `--render=` 生成，非实机截图）。
- 已验证：`dotnet build Cham.sln -c Release` 0 警告 0 错误；`dotnet publish`（self-contained、单文件、win-x64）产物可从 `publish/` 离屏渲染，`data/` 与 `flags/` 正常加载。

## 环境限制（会再次遇到）

- 本机只有 .NET 10 SDK，net8 目标包已放在 `packages/feed`；`dotnet restore/build` 必须 `-m:1`（并行 MSBuild 在沙箱里静默失败）。
- dotnet/curl 的 TLS 被 Schannel 阻断，联网下载走 Python `requests`；因此发布所需的 runtime pack（`microsoft.net.illink.tasks`、`microsoft.aspnetcore.app.runtime.win-x64`、`microsoft.netcore.app.runtime.win-x64`、`microsoft.windowsdesktop.app.runtime.win-x64`，均 8.0.32）是手工放进 `packages/feed` 的。
- `dotnet test` 在本沙箱因 testhost 打开父进程句柄被拒（Win32Exception 5）而中止；用 `dotnet tools\runner-net\xunit.console.dll ...` 跑测试（`DOTNET_ROLL_FORWARD=Major`）。
- `Start-Process` 挂起；启动 GUI 用 `cmd.exe /c start "" Cham.exe ...`，父 pwsh 命令结束后进程会被沙箱杀掉，需要 `run_in_background` 保活。

## 未完成 / 下一步

1. 实机人工验证：按 `docs/TESTING.md` 的清单在 Win10 1809 与 Win11 上跑（UAC、helper、tzutil、语言 cmdlet、Toast、多显示器托盘、DPI、安装/卸载）。
2. Inno Setup 未在本机构建（未安装 ISCC）；`installer/cham.iss` 与 `release.yml` 需在 CI 或装有 Inno 6 的机器上验证一次。
3. 未验证 GitHub Actions 实跑（网络与仓库推送受限）。
4. 规格中的“历史”页与“预设（命名分组）”按 `docs/DECISIONS.md` D-012 推迟；`FindByIana` 共享时区归属见 D-011。
5. 托盘图标当前为品牌变色龙（D-010），不是国旗；若要恢复国旗，需要把 PNG 转 HICON 的路径换成 `CreateIconFromResourceEx` 或预生成多尺寸 ICO。
6. 下一步是 Android 版：可复用 `Cham.Core` 的数据模型与共识逻辑（net8.0，无 Windows 依赖）。
