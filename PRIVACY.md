# Privacy

Cham 不做统计、不做广告、不要求账号，也不在任何地方上传你的设置。

Cham collects nothing: no analytics, no ads, no account, and no upload of your settings or history.

## 网络请求 / Network requests

只有在以下两种情况下 Cham 才会联网 / Cham only makes network requests when:

1. **你点击“识别我的位置”或启动时开启了自动识别** — 会并行向下列接口发起一次 HTTPS GET，参数只有你的公网 IP（自动识别时由对方根据连接地址判断，不附加设备标识）：
   - `https://ipapi.co/json/`
   - `https://ipwho.is/`
   - `https://ipinfo.io/json`
   - `https://freeipapi.com/api/json`

   请求头仅包含 `User-Agent: Cham/<version>`。响应中只使用国家代码、地区、城市与时区字段，其余字段被丢弃，不写入磁盘。

2. **检查更新**（当前版本未实现）。若将来加入，会在本文件与设置页同时说明。

## 本地存储 / Local storage

- `%APPDATA%\Cham\settings.json`：界面语言、主题、收藏、自动化开关、最近一次自动切换时间。删除该文件即可恢复默认。
- `%TEMP%\Cham\app.log`：仅记录启动/退出与未处理异常，用于排查问题；不包含 IP 或国家信息。
- 卸载程序默认保留上述设置；如需彻底清除，删除 `%APPDATA%\Cham` 即可。

## 位置数据 / Location data

IP 定位结果只保留在你自己的机器上，用于填充界面并（在你开启后）切换系统设置。Cham 不保存历史位置，也不发送给第三方。

## 联系方式 / Contact

通过 GitHub Issues 联系，不要在 Issue 中粘贴完整公网 IP；如需提供，请打码后三位。
