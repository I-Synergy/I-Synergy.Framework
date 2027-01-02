# Session Context - I-Synergy.Framework

**Written By:** Claude Code
**Next Session May Use:** Any
**Last Updated:** 2027-01-02

## How to Keep This File Useful

- Current state only. Keep it **under 8,000 characters**: Claude Code replaces `SessionStart` hook output over 10,000 characters with a 2,000-character preview, and the hook adds a header and a list of completed tasks.
- Update the sections in place; do not stack a new handoff on top. Remove what is finished.
- Details of a task belong in `.ai/progress/{task}.md`, then `.ai/completed/{task}.md`. Release notes belong in `CHANGELOG.md`.
- Everything up to 2026-12-12 is in `.ai/completed/archive/session-context-2026-12-12.md`. Search it when a topic below points there; do not load it whole (about 185 KB).

## Current State (2026-12-24)

- `main` is at `84f2b952` (PR 196). Its CI run passed: build and tests, Native AOT library compatibility, trim smoke (WinUI and MAUI on Windows) and release publishing.
- Latest release by version: `v2026.11220.11040`.
- Targets are `net10.0` and `net11.0`; the SDK is pinned in `global.json`.

## Recently Completed

- **Notifications** (branch `claude/project-thread-997d0u`): five new packages that send messages from a server to application users, also through FCM, APNs, WNS and Web Push (`AspNetCore.Notifications`, `Notifications`, `.Client`, `.Blazor`, `.Maui`), plus options and group providers on the monitor hub. See `.ai/completed/notifications.md`.
- **Service lifetimes** (breaking for UI.Blazor): the Blazor messenger, busy, common, exception handler and cancellation services are scoped, and `MonitorHub` is transient. See `Changed` and `Fixed` under `Unreleased` in `CHANGELOG.md`.
- **Faster CI** (pipeline only): the build job runs four test projects at a time and the package audit next to the upload to SonarCloud (`scripts/Test-PackageAudit.ps1`). The desktop test projects (WinUI, MAUI, WPF) run one after another.
- **MAUI close with an open dialog** (Windows): `Application` closes the modal pages before the main window. See `.ai/completed/maui-close-with-open-dialog.md`. PR 219, not merged yet.
- **MAUI dialogs** (PR 218): the templates bind to the window's `BindingContext`, light dialogs use `TintedGray000` on a dimmed page, selected rows are visible, and `Controls.Window` disables its lists before it clears its binding context (a MAUI 11 / WinUI crash). A dialog on top of another closes only itself (`DialogService.WaitUntilOnTopAsync`).
- **Token storage removed** (breaking): `ITokenStorageService`, `TokenStorageService` and `SecureValueEnvelope` are gone from UI and the three heads; unused in the organization. Pull request from `development` to `main`.
- **Security hardening** (on `development`, PR 199): secure-by-default changes across the libraries and CI, listed under `Security hardening` in `CHANGELOG.md`.
- **MasterData** (PR 195, 196): new package `I-Synergy.Framework.MasterData` with ISO-keyed countries, currencies, continents and cultures, plus dynamic collections. `Country`, `Culture` and `Currency` are removed from Core. A country has a single `Name`; `NameDutch`, `GetName` and `DisplayLanguages` are gone. See `.ai/completed/master-data-service.md`; the application migration list is the appendix of `.ai/plans/master-data-merge-layer.md`.
- **Build warnings** (PR 194): `.ai/completed/build-warnings.md`, including the warnings left on purpose.
- **GitHub Actions bump** (PR 193): all actions on current majors, SonarCloud skipped for Dependabot.
- **Security audit fixes** (PR 187): WPF update service, NumPy reader, NuGet unlister, Android tokens, Key Vault, proxy headers, event-store tenant guard, release job limited to `main`. Proof tests are in `security-audit/`; the tenant guard decision is in `.ai/plans/event-store-tenant-guard.md`.
- **Runtime language change** (PR 184): `ApplyCulture` updates the running UI. `GetString` in XAML stays one-time text by design.
- **Consumer skills**: `skills/isynergy-framework-<family>/` with compiled examples, checked by `scripts/check-consumer-skills.py`.

## Standing Decisions

- All documentation, code, comments, commit messages and pull requests are written in English, also when the user writes Dutch (user decision, 2026-12-21).
- Sonar and trim/AOT findings in the libraries are fixed, not suppressed; `.ai/completed/build-warnings.md` lists the exceptions from PR 194, mostly in samples. S107 is the only Sonar rule accepted repository-wide.
- API breaks are the user's decision; each one needs a `[BREAKING]` entry with migration in `CHANGELOG.md`.
- `AGENTS.md` is the only instruction file; there is no `CLAUDE.md` on purpose.
- Native AOT work is limited to MAUI and ASP.NET (2026-12-06). `Sample.WinUI` keeps `PublishAot=false`; `samples/Sample.Api.Aot` is the AOT API sample. EF Core and NSwag keep `Sample.Api` from being AOT-publishable.
- `UI.WinUI` and `UI.Maui` claim `IsTrimmable` only. `AspNetCore.Monitoring`, `Printer.Label.Dymo`, `KeyVault.OpenBao` and `UI.Blazor` do not claim AOT compatibility.
- A library that claims `IsAotCompatible` must be referenced and rooted in `tests/ISynergy.Framework.AotCompatibility`, or that build fails.
- The MAUI macOS/AppKit head was removed; Mac support is Mac Catalyst.

## Open Work

Taken from the progress files and pull requests; check the current code before starting.

- **Notifications, next step**: try the notifications of the system (FCM, APNs, WNS, Web Push) on real devices, once the user supplied the keys.
- **MAUI accent colours** (branch `claude/project-thread-4lsszt`): white or black text on accents by a 3:1 limit, calculated accent shades, and native Windows controls that follow the accent. `ControlAccentStyler` changes one shared brush and replaces a native theme dictionary, then refreshes the theme of the open windows. PR 227. Checked in the running sample on Windows (2027-01-02, arm64, Debug, .NET 11); high contrast, a real Tab key and `net10.0` were not.
- **MAUI sidebar selection** (PR 220): the selected-row triggers in `Sample.Maui` use the single-key `AppAccentSoft` token. Cause: in MAUI 11.0.20 an `AppThemeBinding` around `DynamicResource` in a setter keeps its resource subscription after the trigger or visual state is undone. `Style.xaml` in the sample and `NavigationItem.xaml` in UI.Maui still use that pattern in visual states. Checked in the running app on Windows (2026-12-30); not checked on Android, iOS or Mac.
- `.ai/progress/enum-description-trim-annotation.md`: documentation step still unticked.
- `.ai/progress/sonar-issues-cleanup.md`, `sonarcloud-backlog.md` and `sonarcloud-full-cleanup.md`: marked in progress; re-measure in SonarCloud first.
- `.ai/progress/aot-samples-and-tests.md`: console samples and Mathematics tests under AOT are deferred.
- Several other progress files are finished but still in `.ai/progress/`.
- `todo.md` lists UI defects in the WPF, WinUI and Blazor samples; not checked against the current code.
- MAUI: `Application.Windows.cs` can be removed once `net10.0` and `net11.0` both use a MAUI version with the fix for dotnet/maui issue 42215.
- MasterData: Kosovo (`XK`) is deliberately not included and remains an open point.

## Not Verified

- Notifications: the MAUI pop-up compiles and its logic is tested, but it was not run on a device or on Windows.
- MAUI close with an open dialog: a real app was closed on Windows on 2026-12-30 (MAUI 11.0.10, arm64, Debug); `net10.0`, x64 and Release were not run.
- Security hardening: the WPF signature check, the CI workflow changes and the CDN integrity hashes were not run on their real platforms.
- PR 187: the iOS change was not run on a device or Mac.
- PR 196: the MasterData generator was not re-run after the rename.
- Native AOT on Android, iOS and Mac Catalyst.

## Blocked Paths (Do Not Retry)

### Syncfusion charts in Sample.WinUI under Native AOT

- **Do NOT re-attempt:** running the chart page with Native AOT on Syncfusion 35.2.15.
- **Reason:** `SfCartesianChart` crashes, also in a minimal app without our code and with a valid license key.
- **Use instead:** the JIT build, or retest with a newer Syncfusion version.

### `dotnet build` with node reuse

- **Do NOT re-attempt:** builds with MSBuild node reuse, or a full-solution `-t:Rebuild`, on the Windows development machine.
- **Reason:** it runs out of memory.
- **Use instead:** the settings in `.ai/project/preferences.md` and per-project builds.
