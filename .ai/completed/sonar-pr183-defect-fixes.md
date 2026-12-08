# SonarCloud PR 183 code smells: root fixes (155 findings)
**Status:** DONE
Started: 2026-12-08

## Steps
- [x] G1 python scripts/check-consumer-skills.py (S3776 x2, S1192) + consumer skills check
- [x] G2 src/ISynergy.Framework.AspNetCore (CA1859, S3928, S3267)
- [x] G3 src/Automations S4487 ActionExecutorFactory
- [x] G4 src/CQRS IL2072 DecoratorFactory (already fixed by f92c7af76, verify only)
- [x] G5 src/Core S4136 EnumerableExtensions
- [x] G6 src/EntityFramework S3267 ModelBuilderExtensions
- [x] G7 src/Logging S6667 (EventSourcing.Storage.S3, KeyVault.OpenBao, Storage.S3)
- [x] G8 src/Mail.Microsoft365 + Storage.Azure S9422 (System.Threading.Lock)
- [x] G9 src/Monitoring.Client S4144 + S3881, Printer.Label.Dymo S3881
- [x] G10 src/OpenTelemetry S3776, UI.Blazor StaticAssetService S3776
- [x] G11 tests AspNetCore.Authentication, Globalization, MultiTenancy (MSTEST0068/0049)
- [x] G12 tests AspNetCore.Tests (ASP0015, CA1861, MSTEST0046/0049/0068, IL2026/IL3050)
- [x] G13 tests Automations, Core, EntityFramework, IO (S2699), KeyVault.Azure
- [x] G14 tests Mail.*, Mathematics (IL3050), Monitoring.Client (S2699), Mvvm, OpenTelemetry
- [x] G15 tests Printer.Label.Dymo, Storage.Azure, UI.Blazor (S2699 none, CA2012, BL0016), UI.Maui.Windows
- [x] G16 tests Documents.Syncfusion (IL2026)
- [x] G17 tests/skills examples (S1481, S1192, S1075, S108, S1144, S2094, S6672, S6608, S1075, CsWinRT1028) + SKILL.md sync
- [x] Build changed projects (Release, nodeReuse off), run changed test projects
- [x] AotCompatibility publish zero IL warnings
- [x] Final: CHANGELOG entries for public API / behavior changes

## Notes
- Approach for IL2026/IL3050 in tests: JsonTypeInfo overloads with a JsonSerializerContext (see .ai/completed/sonar-issues-cleanup plan group D).
- S2699: real assertion of the intended behavior.
- Untracked src/ISynergy.Framework.UI.WPF/*_wpftmp.csproj is not touched.
