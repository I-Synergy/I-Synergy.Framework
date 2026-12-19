# Build warnings cleanup

Source: CI run 50346218530 (PR #193 head), `Build, test and pack`: 251 warnings, 157 unique. Full list: `.ai/tmp/warnings.txt` (gitignored).

## Scope
- Library: 4x XC0022 in `src/ISynergy.Framework.UI.Maui/Resources/Styles/Generic.xaml` (set `x:DataType`).
- Workflow: `actions/upload-artifact` v5 -> v7.0.2 (Node 20 deprecation warning).
- Samples: IL2026/IL3050 (trim/AOT analyzers on samples that are not published AOT), Sonar S2068, S1075, S3881, S6672, S9422, S6966, S2325, S4*, etc.

## Decisions
- IL2026/IL3050: samples that are not AOT-published set `EnableTrimAnalyzer`/`EnableAotAnalyzer` to false in their own csproj with a comment. `Sample.Api.Aot` (PublishAot) is fixed in code, not silenced.
- S2068 in the generated `Sample.Maui/Extensions/FluentUI.cs`: excluded as generated code, not edited by hand.
- Third-party warnings (IL2104 Syncfusion, NETSDK1187 DYMO) are not fixable here and stay.
- No repo-wide `NoWarn`; no `Directory.Build.props` change.

## Reused types
No new types. Existing code only.

## Split
- Agent A: UI.Maui library, Sample.Maui, Sample.WinUI, Sample.WPF, Sample.Blazor, Sample.Syncfusion, Sample.Shared.
- Agent B: Sample.Api, Sample.Api.Aot, Sample.EventSourcing.Api, Sample.EventSourcing.Web, Sample.MessageBus.Subscriber, Sample.Monitor.SignalR.
