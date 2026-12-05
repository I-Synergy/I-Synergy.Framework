---
applyTo: "**/*Tests*/**,**/*.Tests.*"
---

# Testing Guide

## Test Framework

- **MSTest** (`MSTest.TestAdapter`) with `Microsoft.NET.Test.Sdk`. Do not add xUnit or NUnit.
- **Moq** for mocks
- **Reqnroll** (`Reqnroll.MSTest`) for BDD scenarios in the projects that have a `Features/` folder
- **Playwright** (`Microsoft.Playwright.MSTest`) for the Blazor UI tests in `tests/Sample.Blazor.UI.Tests/`
- **coverlet.collector** for code coverage

Package versions are managed centrally in `Directory.Packages.props`; a `PackageReference` carries no version.

Full patterns and examples: `.ai/patterns/testing-patterns.md`.

## Test Projects

A library's tests live in `tests/{LibraryName}.Tests/` (not every library under `src/` has one). Projects that need
extra care:

| Test project | Notes |
|---|---|
| `tests/ISynergy.Framework.UI.Maui.Windows.Tests/` | MAUI, Windows target |
| `tests/ISynergy.Framework.UI.Maui.Mac.Tests/` | MAUI, Mac Catalyst target; needs macOS, excluded from the CI test step |
| `tests/ISynergy.Framework.UI.WinUI.Tests/` | WinUI, Windows only |
| `tests/ISynergy.Framework.UI.WPF.Tests/` | WPF, Windows only |
| `tests/Sample.Blazor.UI.Tests/` | End-to-end tests for the Blazor sample |

## Trim Smoke Tests

MSTest finds tests by reflection and runs on the JIT, so it cannot show that code survives trimming. These projects are
apps, **not** MSTest projects. They are published fully trimmed and executed; a non-zero exit code is a failure.

| Project | Covers |
|---|---|
| `tests/ISynergy.Framework.TrimSmokeTests/` | Console app for the libraries certified `IsAotCompatible` |
| `tests/ISynergy.Framework.UI.WinUI.TrimSmokeTests/` | WinUI head |
| `tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/` | MAUI heads; see its `readme.md` for the commands per platform |

- Exclude any new smoke app from the `dotnet test` loop in `.github/workflows/ci.yml`.
- The WinUI and MAUI apps share their `Scenarios/` source with the matching MSTest project. Some scenarios need a
  running application and are reported inconclusive under MSTest.
- Keep trim settings in the smoke app's project file. The WinUI and MAUI apps break their referenced libraries when
  `PublishTrimmed` or `WindowsAppSDKSelfContained` is passed on the command line.

## Running Tests

Do not reuse MSBuild nodes: set `MSBUILDDISABLENODEREUSE=1` and pass `-nodeReuse:false`.

```bash
# One project
dotnet test tests/ISynergy.Framework.Core.Tests/ISynergy.Framework.Core.Tests.csproj -nodeReuse:false

# One test
dotnet test tests/ISynergy.Framework.Core.Tests/ISynergy.Framework.Core.Tests.csproj -nodeReuse:false \
  --filter "FullyQualifiedName~MyTestClass.MyTestMethod"

# With verbose output
dotnet test tests/ISynergy.Framework.Core.Tests/ISynergy.Framework.Core.Tests.csproj -nodeReuse:false \
  --logger "console;verbosity=detailed"
```

CI runs `dotnet test` project by project with XPlat code coverage, then publishes and runs
`ISynergy.Framework.TrimSmokeTests` trimmed.

## Test Patterns

```csharp
[TestClass]
public class VersionParserTests
{
    [TestMethod]
    public void Parse_InvalidInput_ThrowsArgumentException()
    {
        Assert.ThrowsExactly<ArgumentException>(() => VersionParser.Parse("not-a-version"));
    }
}
```

### Naming Convention

- Test classes: `{TypeUnderTest}Tests`
- Test methods: `MethodName_Condition_ExpectedResult`

### What to Test

- **Do test**: public API methods, edge cases, error handling, serialization and deserialization
- **Do test**: behaviour that differs per platform head in that head's test project
- **Do not** weaken or skip a test silently; report what cannot run, and why
