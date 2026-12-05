<div align="center">

![Cham for Windows](docs/screenshots/main-light.png)

# Cham · 查无

**一个开关，切换时区与语言。**  
**One switch for your time zone and language.**

[English](README.en.md) · 中文

![License](https://img.shields.io/badge/license-MIT-0F9D74.svg)

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-19A7B8.svg)

![.NET](https://img.shields.io/badge/.NET-8.0-7B61FF.svg)

![Release](https://img.shields.io/badge/release-0.1.3-FFB547.svg)

</div>

---

## 这是什么

Cham 是一个 Windows 小工具：选一个国家，一次把 **系统时区** 和 **显示语言** 换成对应国家，或者只换其中一项。

它不驻留后台服务、不写驱动、不联网上传任何东西——所有数据都在本机。

一键✈，无需多言。

<span style="color:rgb(133, 133, 133)">（使用deepseek v4.1 flash 1017和Claude双打，能工智人鞭策与许愿，安卓和Windows卡发总花费2亿token）</span>

## 功能

- **247 个国家 / 139 个时区**，每个国家带官方语言候选，中文名 + 当地语言名 + ISO 代码。
- **IP 定位**：同时请求 4 个以上的第三方地理接口（每个 5 秒超时），只采信它们**一致**的国家；有分歧时会把候选国家列出来。支持手动输入 IP。
- **常用国家**：星标收藏，首页默认只看常用；列表里用 ▲ / ▼ 直接调顺序，托盘图标顺序也会变。
- **每个国家一份配置**：可以分别关掉「切换时区」「切换语言」，切换前先看清楚会发生什么。
- **语言精细化**：「同时切换 Windows 显示语言」是**按语言**记住的——日语要换、英语不换，各存各的。还可以直接选「不切换语言」。
- **托盘常驻**：右键托盘图标可直接切到前 1–5 个常用国家；图标可显示变色龙 logo 或常用国家国旗。
- **自动切换（可选，默认关闭）**：检测到国家变化时自动切换，10 分钟内最多触发一次；也可以设成「先询问」，只发通知不动系统。
- **深色 / 浅色主题**，中英双语界面，跟随系统或手动固定。
- **管理员权限**：启动时直接申请提权（改系统时区和显示语言需要），不成功会明确告知原因。

## 截图

| 首页 · Home                                                 | 设置 · Settings                                                 |
| --------------------------------------------------------- | ------------------------------------------------------------- |
| <img src="docs/screenshots/main-light.png" width="420" /> | <img src="docs/screenshots/settings-light.png" width="420" /> |
| <img src="docs/screenshots/main-dark.png" width="420" />  | <img src="docs/screenshots/settings-dark.png" width="420" />  |

## 系统要求

- Windows 10 1809 (17763) 及以上，或 Windows 11
- 无需安装 .NET 运行时（release 包是自包含单文件）
- 需要管理员权限运行

## 下载与安装

1. 到 [Releases](../../releases) 下载 `Cham-0.1.3-win-x64.zip`。
2. 解压到任意目录（不要只把 `Cham.exe` 单独拿出来，它需要同目录的 `data\` 和 `flags\`）。
3. 双击 `Cham.exe`，在 UAC 弹窗里点「是」。

> **SmartScreen 提示**：安装包没有购买代码签名证书，首次运行可能出现「Windows 已保护你的电脑」。点「更多信息」→「仍要运行」即可。源码全部在本仓库，可以自己 `dotnet build` 复现。

## 用法

1. 打开后默认在「常用」。没有常用国家时点「全部」，长按/点星标收藏。
2. 点一个国家，右侧会显示它的时区与语言；需要的话在「本国家配置」里关掉不想改的那一项。
3. 点 **应用到系统**。
4. 只想换时区不想动语言：语言下拉选「不切换语言」。
5. IP 定位：点右上角「识别我的位置」；输出了多个国家时，点候选国家即可选中。

## 实现方式

| 目标    | 做法                                                                                                            |
| ----- | ------------------------------------------------------------------------------------------------------------- |
| 时区    | `tzutil /s "<Windows 时区 ID>"`，先把「自动设置时区」关掉                                                                    |
| 显示语言  | PowerShell 调用 `Set-WinUserLanguageList` / `Set-WinUILanguageOverride` / `Set-Culture` / `Set-WinHomeLocation` |
| 提权    | 主程序以管理员启动；需要时由同目录的 `Cham.Helper.exe` 执行单条命令                                                                   |
| IP 定位 | 多个 HTTPS 接口并行查询，多数一致才采信                                                                                       |
| 数据    | 构建期从 IANA tzdata + CLDR 生成 `data/*.json` 与国旗 PNG，运行时不联网                                                       |

## 隐私

Cham 不收集遥测、不写注册表以外的系统位置、不上传任何数据。仅会在IP 定位时会把你的公网 IP 发给所选的第三方地理接口（ipwho.is、ipapi.co、ipinfo.io、geojson 等），可自由选择关闭。详见 [PRIVACY.md](PRIVACY.md)。

## 从源码构建

需要 .NET 8 SDK（或更高版本的 SDK，目标框架仍是 net8.0）。

```powershell
git clone https://github.com/HWX-Xuan/cham.git
cd cham
dotnet build Cham.sln -c Release
dotnet test tests\Cham.Core.Tests\Cham.Core.Tests.csproj
```

发布单文件版本：

```powershell
dotnet publish src\Cham.App\Cham.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish src\Cham.Helper\Cham.Helper.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

生成数据（需要 Python 3 + Pillow）：

```powershell
python tools\build_data.py
```

## 目录结构

```
src/Cham.Core      核心模型、IP 共识、系统切换实现（不含 UI）
src/Cham.App       WPF 界面、托盘、浮窗、Toast
src/Cham.Helper    提权助手，只接受白名单命令
tests/             单元测试
data/              国家、时区、语言数据（构建期生成）
flags/             国旗 PNG（圆形 + 矩形）
tools/             数据构建与打包脚本
docs/              截图、决策记录、签名说明
```

## 已知限制

- 切换**显示语言**后，部分系统界面要注销/重启才完全生效。
- Windows 10 与 Windows 11 的时区 ID 有少量差异，程序用 CLDR 的映射表兼容。
- 没有代码签名证书，所以会有 SmartScreen 提示。

## 贡献

欢迎提 Issue 和 PR。提交前请跑一遍 `dotnet test`，UI 改动附截图更好。详见 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 许可

MIT，见 [LICENSE](LICENSE)。第三方数据与图标来源见 [THIRD\_PARTY\_NOTICES.md](THIRD_PARTY_NOTICES.md)。

<div align="center"><sub>Made with WPF, caffeine and an unreasonable number of time zone edge cases.</sub></div>
