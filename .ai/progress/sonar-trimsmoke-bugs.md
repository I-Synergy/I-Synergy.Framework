# SonarCloud reliability bugs in TrimSmokeTests Program.cs
**Status:** DONE
Started: 2026-12-07

## Steps
- [x] Find references to moved type names and to TrimSmokeTests outside the project (done: only ci.yml paths, scripts for WinUI/MAUI, csproj comment; none depend on global type names)
- [x] Move the 11 Smoke* types verbatim to SmokeTypes.cs (file-scoped namespace ISynergy.Framework.TrimSmokeTests, CRLF)
- [x] Add `using ISynergy.Framework.TrimSmokeTests;` to Program.cs
- [x] Replace captured `failures` list with a SmokeResults class (S2583), CRLF in new file
- [x] Build: MSBUILDDISABLENODEREUSE=1, dotnet build -c Release -nodeReuse:false -maxcpucount:1
- [x] Run built dll once with dotnet, check for ALL TRIM SMOKE CHECKS PASSED

## Notes
- No SonarAnalyzer package in the build, so Sonar rules are verified by reasoning only.
- View/enum lookups key on type.Name and short-name registration; namespace move does not change output.
