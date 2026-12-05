# Changelog

All notable changes are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [0.1.3] — 2026-12-05

Tray shortcuts and favourites polish.

### Added

- Right-click the tray icon to switch straight to one of the first favourite countries (1-5, same as the favourites order).
- The language picker has a "No language change" entry, so a country can switch its time zone but keep the current language.
- "Also switch the Windows display language" is stored per language, so each language remembers its own choice.
- Cham now asks for administrator rights when it starts, because changing the machine time zone and display language needs them.
- Favourites can be reordered with the visible up/down buttons in the list.

### Fixed

- The repository link in About now opens the browser (and points at the Cham repository).
- The blocking "Detecting IP" overlay is now only shown on the first startup lookup; later lookups show inline progress so countries stay clickable.

### Removed

- "Switch theme" and "Switch interface language" are no longer in the tray menu; both live in Settings.

## [0.1.2] — 2026-12-03

Tray and automation refinements.

### Added

- The tray icon can show favourite flags instead of the Cham logo, with a count setting (1-5) and the same order as the favourites list.
- Favourites can be reordered from the right-click menu (Move up / Move down) and the new order is persisted.
- An automation master switch turns every IP lookup off and greys out the dependent options.
- "Ask before switching" keeps automatic switching to a notification, so the change only happens when you confirm.

## [Unreleased]

## [0.1.1] — 2026-12-03

Field-test fixes reported on a real Windows desktop.

### Fixed

- The window has a title bar again, so it can be dragged, minimised, maximised and closed; the settings window is recreated on every open instead of reusing a closed instance.
- `Detect`, `Detect IP` and `Apply` were bound to command names that did not exist, so the buttons silently did nothing.
- ComboBox text (theme, UI language, provider) no longer clips at the top and bottom on CJK fonts.
- Duplicate resource keys aborted startup with a misleading `DeferrableContent` parse error.
- A read-only settings folder no longer prevents the app from starting.
- Favourites are filtered first by default and the "Favourites" chip now comes before "All".

### Added

- Right-click a country to add or remove it from favourites, or to apply it directly.
- The theme button shows a moon in dark mode and a sun in light mode.
- The GitHub link in About opens the repository in the browser.
- The tray icon is retried for 30 seconds if Explorer is not ready, and a one-time toast explains the Windows 11 overflow area.
- `docs/SIGNING.md` explains the SmartScreen warning and the code-signing options.

## [0.1.0] — 2026-12-03

First Windows release.

### Added

- Switch the Windows time zone (`tzutil`) and region/language (`Set-Culture`, `Set-WinUserLanguageList`, `Set-WinHomeLocation`, `Set-WinUILanguageOverride`) for 247 countries.
- IP location through four public providers with a consensus rule, candidate selection on conflict, and manual IP input.
- Country search by Chinese, English, native name, pinyin, initials and ISO codes; favourites pinned to the top.
- Real PNG flags (circle and 4:3), light/dark themes, English and Simplified Chinese UI following the OS.
- Tray icon with tooltip, left-click flyout, right-click menu, run-at-login and minimize-to-tray.
- Elevated on-demand `Cham.Helper.exe` reached over a restricted named pipe.
- Generated, versioned data set for time zones (with IANA aliases and legacy Windows ids) and languages.
- 57 xUnit tests, GitHub Actions CI and a tagged release pipeline producing an installer, a portable zip and SHA256 checksums.

### Known limitations

- Display language changes require the language pack to be installed and a sign-out to take effect.
- The tray icon is the Cham logo rather than the current flag (see `docs/DECISIONS.md` D-010).
- The helper is started on demand instead of being installed as a service (D-008).
- First-run SmartScreen warning because builds are not code-signed.
