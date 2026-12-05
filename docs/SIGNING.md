# 代码签名与 SmartScreen / Code signing and SmartScreen

Cham 的发布物目前**没有代码签名**：Windows 会用 SmartScreen 拦截首次运行，显示
“Windows 已保护你的电脑 / 发布者未知”。这不是病毒告警，而是“这个二进制没有可信的发布者签名”。

> 本地自签名证书**不能**消除 SmartScreen。SmartScreen 只认由受信任 CA 签发、且已有一定下载信誉的证书。

## 终端用户：如何运行

1. 在警告窗口点 **“更多信息” → “仍要运行”**。
2. 如果文件被标了“来自其他计算机”（MOTW），先解除锁定：

```powershell
Unblock-File .\Cham.exe
```

3. 校验 SHA-256（与 Release 里的 `SHA256SUMS.txt` 对比）：

```powershell
Get-FileHash .\Cham.exe -Algorithm SHA256
```

以上步骤不需要管理员权限，也不会关闭 SmartScreen 或 Defender。

## 维护者：如何让警告消失

按推荐程度排序：

1. **SignPath.io 的开源签名**（免费）：为公开 OSS 项目提供 EV/OV 代码签名。
   申请通过后，在 release 工作流里加一步 SignPath GitHub Action，对
   `Cham.exe`、`Cham.Helper.exe`、`Cham-Setup-*.exe` 签名。
2. **Azure Trusted Signing**（按量付费，个人/小团队可用）：CI 中用
   `azure/trusted-signing-action`，需要 Azure 订阅与身份验证。
3. **传统 OV/EV 证书**（Sectigo、DigiCert 等）：EV 证书可较快建立信誉，但成本高。
4. **不签名**：保留当前做法，依靠 README/Release 说明 + SHA-256 + GitHub 构建可复现性。

### 签名后的检查清单

- `signtool verify /pa /v Cham.exe`
- 在干净的 Windows 10 1809 与 Windows 11 上各下载一次，确认 SmartScreen 不再拦截
- Release 附件包含 `SHA256SUMS.txt`，且与签名后的二进制一致

## 为什么便携版是 zip

直接把 `Cham.exe` 发给别人，浏览器会加 MOTW，SmartScreen 更容易拦。
把 exe + `data/` + `flags/` 打成一个 zip，让用户**解压后运行**，可以避开一部分
“单个可执行文件”的启发式拦截；安装包（Inno Setup）则走正常的“安装 → 运行”路径。

```powershell
Compress-Archive -Path publish\* -DestinationPath Cham-0.1.0-win-x64.zip
```
