# Testing

## Automated

```powershell
dotnet restore Cham.sln
dotnet build Cham.sln -c Release
dotnet test tests/Cham.Core.Tests/Cham.Core.Tests.csproj -c Release
```

57 tests cover: the generated data set (countries, zones, aliases, flags, pinyin search), IP consensus states (unanimous, conflict, failed, hung provider), manual IP validation, settings persistence and corruption quarantine, the auto-switch cooldown policy, and BCP-47 validation/qualification/installed-tag resolution.

> If `dotnet test` aborts with `System.ComponentModel.Win32Exception (5): Access is denied` from `testhost`, the parent-process watcher is being blocked (sandboxed terminals do this). Run the same assembly with the console runner instead: `dotnet tools/runner-net/xunit.console.dll tests/Cham.Core.Tests/bin/Debug/net8.0/Cham.Core.Tests.dll`. CI uses plain `dotnet test` on `windows-latest`.

## What still needs a real machine

These could not be verified in the build environment (no interactive desktop, no elevation, restricted IPC). Check them on Windows 10 1809 and Windows 11 before a release:

1. **UAC flow** — first apply shows one prompt, helper starts, time zone changes; declining cancels only the time zone.
2. **Helper lifecycle** — second apply within 15 minutes does not prompt; helper exits after idle and the next apply prompts again.
3. **`tzutil` results** — verify a sample of zones including a renamed one (`FLE Standard Time` on 1809 vs newer).
4. **Auto time zone** — `sc config tzautoupdate start= demand` before setting; the Windows Settings toggle reflects the change.
5. **Language path** — `Set-WinUserLanguageList`, `Set-Culture`, `Set-WinHomeLocation`, `Set-WinUILanguageOverride` on 1809 and 11; each cmdlet exists on 1809 (fallbacks documented in code).
6. **Missing language pack** — message, “open language settings” button, no silent download.
7. **Sign-out prompt** — display-language change offers immediate sign-out; cancelling leaves settings applied after next sign-in.
8. **Toast** — appears top-right on the monitor with the focused window, fades out, never steals focus.
9. **Tray** — icon, tooltip, left-click flyout position on multi-monitor and taskbar on any edge; right-click menu; drag out of the Windows 11 overflow.
10. **DPI** — 125 %, 150 %, 200 % on the main window, flyout, settings and toast.
11. **Startup** — `HKCU\...\Run` entry created/removed by the settings toggle.
12. **Installer** — install, launch, upgrade over previous version, uninstall removes files (and leaves user settings unless the user opts in).

## Manual smoke test (5 minutes)

1. Launch; confirm current time zone and language in the status bar.
2. Search “riben”, select Japan, apply; confirm `tzutil /g` reports `Tokyo Standard Time`.
3. Toggle “also switch Windows display language”; apply; confirm the sign-out prompt.
4. Detect by IP; confirm candidates appear when providers disagree.
5. Enter `203.0.113.7` manually; confirm invalid input is rejected.
6. Star a country, close the window, right-click the tray icon and switch from the menu.
7. Switch theme and UI language from the header; restart and confirm both persist.
