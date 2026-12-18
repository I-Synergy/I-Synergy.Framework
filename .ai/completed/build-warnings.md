# Build warnings cleanup
**Status:** DONE
Started: 2026-12-18

## Steps
- [x] upload-artifact bumped to v7.0.2
- [x] Agent A: UI.Maui XC0022 and UI samples
- [x] Agent B: API and EventSourcing samples
- [x] Rebuild and count warnings (the sample projects that carried IL warnings build with 0 warnings locally)
- [x] Commit, push, PR

## Notes
- Trim/AOT analyzers are turned off per sample csproj (Sample.Api, EventSourcing.Api, EventSourcing.Web, WPF, Blazor, Syncfusion); Sample.Api.Aot keeps them on.
- Left on purpose: S2068 in generated FluentUI.cs; S6672 where the framework base constructor fixes the ILogger category (needs a change under src/); S2325 members referenced from XAML; S107 Blazor MainLayout; S1075 sample URIs.
- Sonar S-rules only come from the CI scanner, so those fixes are compile-verified. XC0022 could not be reproduced locally; the x:DataType fix is checked only by CI.
- Third-party warnings stay: IL2104 (Syncfusion packages), NETSDK1187 (DYMO.Connect.SDK).
