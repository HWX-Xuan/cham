# Contributing

Thanks for helping. Cham is a small WPF app; keep changes focused and tested.

## Before you start

- Windows 10 1809+ or Windows 11, .NET 8 SDK (or newer with the net8 targeting packs).
- `dotnet build Cham.sln` and `dotnet test tests/Cham.Core.Tests/Cham.Core.Tests.csproj` must pass.
- For UI changes, include a screenshot (light **and** dark) in the pull request. `--render=<path> --theme=dark --view=main` produces one without an interactive session.

## Ground rules

- No new runtime dependency without a note in `THIRD_PARTY_NOTICES.md` and a line in `docs/DECISIONS.md` explaining the trade-off.
- All user-visible strings go through `Strings/*.xaml`; both `zh-Hans` and `en` must have the key.
- Never concatenate shell commands from user input. The helper only accepts the four documented operations and validates arguments against `TimeZoneCatalog`/BCP-47.
- Do not claim Windows 10/11 verification you did not perform; list what was and was not tested in the PR.
- Keep the data pipeline deterministic: rerun `tools/build_data.py` only when changing sources/versions and commit the regenerated files with the code that needs them.

## Commit style

Conventional Commits (`feat:`, `fix:`, `docs:`, `test:`, `chore:`). One logical change per commit; reference the milestone in the body when useful.

## Reporting bugs

Use the issue template and include: Windows version and build (`winver`), UI language, whether a language pack was installed, whether the UAC prompt appeared, and the relevant lines from `%TEMP%\Cham\app.log`. Redact IP addresses.
