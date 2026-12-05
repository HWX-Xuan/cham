# Decisions

Architecture decisions that are not obvious from the code. Newest first; each entry keeps the reason, not just the choice.

## D-012 — One main window, not a four-page navigation shell

The spec sketches four pages (home, countries/presets, history, settings). For 0.1 the usable surface is smaller: the main window already combines the current state, the country list with favourites and the apply panel, and settings open in a separate dialog. Splitting these into pages would add navigation chrome without adding capability, and the tray flyout covers the “switch quickly” case. History (a log of past switches) is intentionally deferred; the data model keeps `LastDetectedCountry`/`LastAutoSwitchUtc` so it can be added without migrations. Revisit when presets (named groups) land.

## D-011 — `FindByIana` prefers the primary zone owner

`tzdata` lists a few zones under several territories (2026f has `JP,AU` for `Asia/Tokyo` because of an Australian research station). Returning the alphabetically first pinyin country gave “Australia” for Tokyo. `CountryCatalog.FindByIana` now runs two passes: countries where the zone is the **default** zone first, then any country listing the zone. Shared zones such as `Europe/London` (GB, GG, IM, JE all treat it as primary) remain ambiguous by design; the app only uses this lookup for pre-selection, never for an automatic switch without confirmation.

## D-010 — Tray icon shows the brand chameleon, not the current flag

The spec asks for a dynamically generated flag tray icon. `H.NotifyIcon` converts an `ImageSource` to a Win32 icon by encoding it and calling `new System.Drawing.Icon(stream, size)`; PNG round-tripping fails with `ArgumentException: Argument 'picture' must be a picture that can be used as a Icon.` and the exception surfaces on a background task, so it cannot be caught by the caller. We render the current country in the tooltip and context menu instead, and use a multi-resolution `.ico` (`Assets/cham.ico`, 16–256 px) as the tray icon. This also keeps the tray recognizable when the country changes.

## D-009 — Custom toast window instead of `Microsoft.Toolkit.Uwp.Notifications`

Unpackaged Win32 apps need a registered AppUserModelID, a Start-menu shortcut and COM activation before toasts work on both 1809 and 11; the toolkit also adds a dependency that cannot be verified in this build environment. We ship a small top-right WPF toast (fade in/out, success/error variants, auto-dismiss). It is not click-actionable, which is acceptable because no action is required after a switch. Revisit if feedback asks for actionable notifications.

## D-008 — Helper is an on-demand elevated process, not an installed LocalSystem service

The specification describes a service registered at install time. We chose a per-request helper because:

- installing a service requires a separate MSI-like step and an uninstall path that can strand a running service;
- the helper only needs two privileged operations (`tzutil /s`, `sc config tzautoupdate`), so living only during a switch keeps the privileged surface near zero;
- the named pipe is created by the elevated process and accepts exactly four operations with strict argument validation, which is easier to audit than a long-running service endpoint.

Trade-off: every apply costs one UAC prompt unless the helper is still running (it stays 15 minutes after the last request). If this becomes annoying, the service variant can be added behind the same `HelperClient` protocol. Documented deviation from the spec.

## D-007 — Flags are pre-rendered PNGs, not runtime SVG

Rendering `circle-flags`/`flag-icons` SVGs at runtime would require SharpVectors (large, slower startup) and would produce inconsistent rendering across DPI. `tools/build_data.py` renders a 96 px circle PNG and a 192×144 rect PNG per country at build time; the app only decodes resized bitmaps. Assets are committed so contributors can build offline.

## D-006 — Hand-drawn theme instead of restyling every WPF-UI control

WPF-UI 4.0.3 pulls its control colours from Fluent theme resources, and overriding each control's template is fragile across versions. `Themes/Brand.xaml` defines all brushes and styles (cards, buttons, chips, list rows, slim scrollbar) and we only reuse WPF-UI for windows, text boxes, combo boxes, toggles, progress rings and icons. Known cosmetic gap: `ToggleSwitch` keeps the system accent colour (blue); deliberately not templated yet.

## D-005 — No Mica/Acrylic

`WindowBackdropType=None` everywhere. Mica is unavailable on Windows 10 and would make the two supported systems look different, which the spec forbids.

## D-004 — Time zone data keeps IANA aliases

CLDR still emits `Asia/Calcutta`/`Europe/Kiev` while `tzdata` uses `Asia/Kolkata`/`Europe/Kyiv`. The data pipeline parses `tzdata`'s `backward` links and normalizes both spellings when joining; `windows-zones.json` keeps an `aliases` map so the runtime can canonicalize user/system values without a second data file.

## D-003 — IP consensus, not “first answer wins”

Four providers answer concurrently with a 5 s per-request and 8 s overall budget. Any disagreement produces `Conflict` with candidates ordered by vote count; the UI then asks the user. Silent switching is opt-in, 10-minute cooldown, and only fires when the detected country differs from the current one.

## D-002 — Bundled data instead of a runtime download

Country names, time zones, language lists and flags are generated at build time and shipped in `data/` and `flags/`. This keeps startup offline, deterministic and testable, and avoids runtime dependency on CLDR mirrors.

## D-001 — .NET 8 + WPF + WPF-UI

WPF gives a mature tray/taskbar API on both Windows 10 and 11; .NET 8 is the current LTS with a bundled runtime for self-contained publishing. WPF-UI provides Fluent window chrome and controls without pulling WinUI 3 (which does not target 1809).
