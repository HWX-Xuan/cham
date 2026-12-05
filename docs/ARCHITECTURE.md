# Architecture

```
src/
  Cham.Core            net8.0, cross-platform, all logic and data access
  Cham.App             net8.0-windows WPF host (views, view models, tray)
  Cham.Helper          net8.0-windows elevated process for tzutil
tests/
  Cham.Core.Tests      xUnit tests for Core only
data/                  generated JSON (countries, languages, windows zones)
flags/                 generated PNG flags (circle/ and rect/)
tools/                 data and asset generators (Python)
docs/                  decisions, testing checklist, brand, screenshots
installer/             Inno Setup script
```

## Core

| Area | Files | Notes |
| --- | --- | --- |
| Models | `Models/CountryModels.cs`, `Models/AppSettings.cs` | JSON shapes; `AppSettings` is the persisted preference object. |
| Data | `Data/CountryCatalog.cs`, `Data/TimeZoneCatalog.cs` | Load once at startup; search, lookup, alias canonicalization. |
| Geo | `Geo/GeoModels.cs`, `Geo/IpGeoProviders.cs`, `Geo/GeoResolver.cs` | Four providers, 5 s each / 8 s total, consensus + candidates. |
| System | `SystemIntegration/*` | `ProcessRunner` (no shell string concatenation), `SystemStateProbe` (one PowerShell call returning JSON), `TimeZoneService`, `LanguageService`, `SystemSwitcher`, `AutoSwitchPolicy`. |
| Storage | `Storage/SettingsStore.cs` | `%APPDATA%\Cham\settings.json`, atomic replace, `.broken` quarantine. |
| Helper protocol | `Helper/HelperProtocol.cs`, `Helper/HelperClient.cs` | Named pipe `cham.helper.v1`, JSON lines, 4 allowed operations. |

`SystemSwitcher.ApplyAsync` applies the time zone first and the language second; the result carries both outcomes so the UI can report partial success.

## App

- `AppHost` is the composition root and the only place that knows concrete paths. It is also the single `Settings` owner so every view model observes the same object.
- `MainViewModel` holds the country list plus its filtered `ICollectionView`, the current system snapshot, detection candidates and the apply command. `CountryItemViewModel` wraps one country for display (flag, offsets, primary language).
- Views are plain WPF windows with explicit styles from `Themes/Brand.xaml`. `FluentWindow` is used for chrome; its background is replaced by wrapping the content in a `Border` bound to `Cham.WindowBg`.
- `Loc` is a singleton indexer over merged `Strings/{lang}.xaml` dictionaries; changing the UI language swaps the merged dictionary and raises `LanguageChanged`.
- `ThemeService` applies light/dark (or follows the registry) and rewrites the brush resources at runtime.
- `TrayController` owns the `TaskbarIcon` and the flyout; it listens to settings changes to rebuild its menu.
- `--render=<path>` is a developer hook that renders the current view off-screen and exits, used to produce the screenshots in `docs/screenshots/` without an interactive desktop.

## Data pipeline

`tools/build_data.py` downloads tzdata, CLDR (core, localenames, legacy), circle-flags and flag-icons, then writes:

- `data/countries.json` — 247 countries with zh/en/native names, pinyin, ISO codes, zones, languages, flag paths.
- `data/windows-zones.json` — 139 Windows zones, representative IANA ids, legacy ids, plus the alias table.
- `data/languages.json` — 438 language tags with localized names.
- `flags/circle/*.png`, `flags/rect/*.png` — one pair per country.

Everything is deterministic; rerun only when bumping CLDR/tzdata versions, then rerun the tests.
