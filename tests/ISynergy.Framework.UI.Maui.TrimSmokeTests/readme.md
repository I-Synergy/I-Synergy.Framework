# ISynergy.Framework.UI.Maui.TrimSmokeTests

A MAUI app that runs the shared trim smoke scenarios (`Scenarios/`, also linked into
`ISynergy.Framework.UI.Maui.Windows.Tests`, which runs them on the JIT). Publish it fully trimmed, start it, and it runs
every scenario, writes a result file and logs the result.

It is not an MSTest project and is excluded from the `dotnet test` loop in `.github/workflows/ci.yml`.

## Status (verification)

| Head | Build | Trimmed publish | Run | Who verified |
|---|---|---|---|---|
| Windows (`net11.0-windows10.0.26100.0`, win-x64, unpackaged, self-contained) | Debug build succeeds | trimmed publish, 1 MAUI-internal ILLink warning (`IL2070`, `MauiItemsView.DragDrop`), 0 from our assemblies | trimmed 39/39 (exit 0); untrimmed control 39/39 (2026-12-04, `scripts/Invoke-TrimSmoke.ps1`). CI job `trim-smoke`: not yet green | Windows host (see the progress file) |
| Android (`net11.0-android`) | not built | not built | not run | **unverified**: user runs it on a Mac |
| iOS (`net11.0-ios`) | not built | not built | not run | **unverified**: user runs it on a Mac |
| Mac Catalyst (`net11.0-maccatalyst`) | not built | not built | not run | **unverified**: user runs it on a Mac |

Nothing in the table is a support claim. A platform is claimed only after a green run is recorded here.

## Scenarios

The scenario list is in `Scenarios/SmokeCatalog.cs`. A scenario marked as needing the running application
(`RequiresRunningApp`) cannot run in the MSTest host, which has no `IPlatformApplication.Current`. The JIT test reports
those by name as inconclusive; the trimmed app runs them.

## Windows

Publish fully trimmed (the trim and self-contained settings are in the app project only):

```powershell
$env:MSBUILDDISABLENODEREUSE = "1"
dotnet publish tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj `
  -c Release -f net11.0-windows10.0.26100.0 -nodeReuse:false `
  -o .ai/tmp/spikes/maui-trimmed
```

Run it (exit code 0 = all passed, 1 = a scenario failed, 2 = timed out):

```powershell
.ai/tmp/spikes/maui-trimmed/ISynergy.Framework.UI.Maui.TrimSmokeTests.exe --result .ai/tmp/spikes/maui-trim-result.txt --timeout-seconds 120
echo $LASTEXITCODE
```

Do not pass `PublishTrimmed`, `TrimMode` or `WindowsAppSDKSelfContained` on the command line: they reach the referenced
libraries and break them.

The untrimmed control (same app, trimming off globally). After a trimmed publish, first delete
`obj/Release/net11.0-windows10.0.26100.0/win-x64/ISynergy.Framework.UI.Maui.TrimSmokeTests.deps.json` and the
`.genpublishdeps.cache` next to it, otherwise the control reuses the trimmed `deps.json` and fails to load `System.Runtime`:

```powershell
dotnet publish tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj `
  -c Release -f net11.0-windows10.0.26100.0 -nodeReuse:false -p:PublishTrimmed=false `
  -o .ai/tmp/spikes/maui-control
```

`scripts/Invoke-TrimSmoke.ps1` starts each published app several times (`-Launches`, default 10) and fails on any launch
without a passing result.

## Android (unverified)

```bash
dotnet publish tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj \
  -c Release -f net11.0-android -nodeReuse:false
adb install -r tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/bin/Release/net11.0-android/*-Signed.apk
adb logcat -s "ISynergy.Framework.UI.Maui.TrimSmokeTests:*" -s "mono-stdout:*" -s "Console:*"
```

The result is logged as `Run: trimmed Android`, `Summary: n/m passed` and `RESULT: PASS` or `RESULT: FAIL`. The result file
is `trim-smoke-result.txt` in the app's data directory (`FileSystem.AppDataDirectory`). The app keeps running after the log
line, because an Android app cannot return an exit code.

## iOS and Mac Catalyst (unverified, run on a Mac)

```bash
dotnet publish tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj \
  -c Release -f net11.0-ios -nodeReuse:false
dotnet publish tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj \
  -c Release -f net11.0-maccatalyst -nodeReuse:false
```

Start the app and read the console or system log for `RESULT: PASS` / `RESULT: FAIL` (for example
`log stream --predicate 'eventMessage CONTAINS "RESULT:"'` for Mac Catalyst). The result file is in the app's data
directory. As on Android, the app keeps running after the log line.

The Apple heads are listed only on a macOS host, and Windows only on a Windows host.
