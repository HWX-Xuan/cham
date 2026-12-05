<div align="center">

![Cham for Windows](docs/screenshots/main-light.png)

# Cham

**One switch for your time zone and language.**

[English](README.en.md) · [中文](README.md)

![License](https://img.shields.io/badge/license-MIT-0F9D74.svg)

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-19A7B8.svg)

![.NET](https://img.shields.io/badge/.NET-8.0-7B61FF.svg)

![Release](https://img.shields.io/badge/release-0.1.3-FFB547.svg)

</div>

---

## What is this

Cham is a small Windows utility: pick a country and it switches your **system time zone** and **display language** to that country in one go — or just one of the two.

It runs no background service, installs no driver and uploads nothing. All data stays on your machine.

One click ✈️. Say no more.

<span style="color:rgb(133, 133, 133)">(Built by pairing deepseek v4.1 flash 1017 with Claude, egged on by a very patient human; Android and Windows together burned about 200M tokens.)</span>

## Features

- **247 countries / 139 time zones**, each with its official language candidates, local name, Chinese name and ISO code.
- **IP detection**: queries four or more third-party geo APIs in parallel (5 s timeout each) and only trusts the country they **agree** on; when they disagree it lists the candidates. Manual IP entry is supported too.
- **Favourites**: star the countries you use; the home list shows favourites by default. Use ▲ / ▼ to reorder them, and the tray icon order follows.
- **Per-country profile**: turn off “switch time zone” or “switch language” for a country, so you always know what a click will do.
- **Language granularity**: “also switch Windows display language” is remembered **per language** — Japanese switches, English doesn’t, each stored separately. You can also pick “don’t switch language” outright.
- **Tray**: right-click the tray icon to jump straight to the first 1–5 favourites; the icon can show the chameleon logo or a favourite’s flag.
- **Auto switch (optional, off by default)**: switch when the detected country changes, at most once every 10 minutes; or set it to “ask first” and only send a notification.
- **Dark / light themes**, Chinese and English UI, following the system or pinned manually.
- **Administrator**: asks for elevation at launch, because changing the system time zone and display language needs it. If that fails it tells you why.

## Screenshots

| Home                                                        | Settings                                                        |
| ----------------------------------------------------------- | --------------------------------------------------------------- |
| <img src="docs/screenshots/main-light.png" width="420" />   | <img src="docs/screenshots/settings-light.png" width="420" />   |
| <img src="docs/screenshots/main-dark.png" width="420" />    | <img src="docs/screenshots/settings-dark.png" width="420" />    |

## Requirements

- Windows 10 1809 (17763) or later, or Windows 11
- No .NET runtime needed — the release build is self-contained
- Administrator rights

## Download and install

1. Grab `Cham-0.1.3-win-x64.zip` from [Releases](../../releases).
2. Extract it anywhere (don’t pull `Cham.exe` out on its own — it needs the `data\` and `flags\` folders next to it).
3. Double-click `Cham.exe` and accept the UAC prompt.

> **SmartScreen**: the build isn’t code-signed, so Windows may show “Windows protected your PC” the first time. Click **More info** → **Run anyway**. The full source is in this repo, so you can `dotnet build` it yourself.

## Usage

1. The app opens on **Favourites**. If you have none, switch to **All** and click the star.
2. Click a country and the right panel shows its time zone and language; use **This country’s profile** to turn off whatever you don’t want changed.
3. Click **Apply to this device**.
4. Only want the time zone? Pick **Don’t switch language** in the language dropdown.
5. IP detection: click **Detect my location** in the top right. If several countries come back, click the one you want.

## How it works

| Goal | Approach |
| --- | --- |
| Time zone | `tzutil /s "<Windows time zone ID>"`, after turning off “set time zone automatically” |
| Display language | PowerShell calling `Set-WinUserLanguageList` / `Set-WinUILanguageOverride` / `Set-Culture` / `Set-WinHomeLocation` |
| Elevation | the app starts elevated; `Cham.Helper.exe` next to it runs single allow-listed commands when needed |
| IP detection | several HTTPS endpoints queried in parallel; only a majority is trusted |
| Data | `data/*.json` and flag PNGs generated at build time from IANA tzdata + CLDR; no network at runtime |

## Privacy

Cham collects no telemetry and uploads nothing. The only outbound traffic is during IP detection, when your public IP is sent to the selected third-party geo APIs (ipwho.is, ipapi.co, ipinfo.io, geojson, and so on) — and you can turn IP detection off entirely. See [PRIVACY.md](PRIVACY.md).

## Build from source

You need the .NET 8 SDK (a newer SDK works too; the target framework stays net8.0).

```powershell
git clone https://github.com/HWX-Xuan/cham.git
cd cham
dotnet build Cham.sln -c Release
dotnet test tests\Cham.Core.Tests\Cham.Core.Tests.csproj
```

Publish the single-file build:

```powershell
dotnet publish src\Cham.App\Cham.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish src\Cham.Helper\Cham.Helper.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Regenerate the data (needs Python 3 + Pillow):

```powershell
python tools\build_data.py
```

## Layout

```
src/Cham.Core      models, IP consensus, system switching (no UI)
src/Cham.App       WPF UI, tray, flyout, toasts
src/Cham.Helper    elevated helper with an allow-listed command surface
tests/             unit tests
data/              country, time zone and language data (generated at build time)
flags/             flag PNGs (circular + rectangular)
tools/             data build and packaging scripts
docs/              screenshots, decisions, signing notes
```

## Known limitations

- After switching the **display language**, some system UI only updates after signing out or rebooting.
- Windows 10 and 11 differ in a few time zone IDs; the app maps them via CLDR.
- No code-signing certificate, hence the SmartScreen warning.

## Contributing

Issues and pull requests are welcome. Run `dotnet test` before sending one; screenshots help for UI changes. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

MIT — see [LICENSE](LICENSE). Third-party data and icon sources are listed in [THIRD\_PARTY\_NOTICES.md](THIRD_PARTY_NOTICES.md).

<div align="center"><sub>Made with WPF, caffeine and an unreasonable number of time zone edge cases.</sub></div>
