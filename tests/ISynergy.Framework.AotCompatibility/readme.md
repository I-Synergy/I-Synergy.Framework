# ISynergy.Framework.AotCompatibility

Native AOT compatibility check for every library under `src/` that claims `IsAotCompatible`.

The project references each claiming library and roots it with `TrimmerRootAssembly`. Rooting keeps all of a library's code, so the trimmer (ILLink) and the Native AOT compiler (ILC) analyse the whole library and its dependencies, not only the code this app calls. The publish output is the gate. Running the binary only shows that it starts and exits 0.

Not a smoke test and not an MSTest project. It is excluded from the `dotnet test` loop in CI.

## Commands

Run from the repository root. Native AOT needs the MSVC C++ build tools (Visual Studio Installer, "Desktop development
with C++"). The Visual Studio Installer folder may need to be on `PATH` for the process:

```bash
export MSBUILDDISABLENODEREUSE=1
export PATH="$PATH:/c/Program Files (x86)/Microsoft Visual Studio/Installer"   # only if the linker is not found

dotnet publish tests/ISynergy.Framework.AotCompatibility/ISynergy.Framework.AotCompatibility.csproj \
  -c ReleaseNativeAot -r win-x64 -o .ai/tmp/aot-compatibility/publish -nodeReuse:false -maxcpucount:1

.ai/tmp/aot-compatibility/publish/ISynergy.Framework.AotCompatibility.exe   # expect exit code 0
```

Use a new output folder for each publish. The configuration is `ReleaseNativeAot` so that the obj folders are not
shared with the `Release` (JIT) or trimmed builds of the same libraries.

Reading the gate in the publish log:

```bash
grep -E "warning IL[0-9]{4}" .ai/tmp/aot-compatibility/publish.log
```

- A warning whose method is declared in `ISynergy.*`, or whose source line is in `src/ISynergy.Framework.*`, is ours.
  It fails the gate and must be fixed. Nothing is suppressed.
- Every other warning belongs to a dependency. It is listed per package and counted, and it is reported, not hidden.
  A library whose code reaches such a warning through a non-annotated public API does not hold its claim.

Do not set `NoWarn`, `SuppressMessage`, `UnconditionalSuppressMessage`, pragmas or `TrimmerSingleWarn` to collapse
the output. `TrimmerSingleWarn` is set to `false` here so that each warning is listed.

## Completeness check

The project file carries a `VerifyAotClaimCoverage` target that runs before every build. It globs `src/*/*.csproj`,
finds the projects whose text carries `<IsAotCompatible>true</IsAotCompatible>`, and fails the build when:

- a claiming library has no `ProjectReference` in this app,
- a claiming library has no `TrimmerRootAssembly`,
- this app references a library that does not claim.

To add a library, add its `ProjectReference` and its `TrimmerRootAssembly`. The check is textual: it matches the
literal claim, so a conditional or property-based claim is not detected. The claims were confirmed with
`dotnet msbuild -getProperty:IsAotCompatible` on every project (35 `true`, 12 without the property).

## Result (2026-12-05, win-x64, net11.0)

This result covers the 35 libraries that still claim. The run before the four claims were withdrawn (39 libraries,
186 warnings) is recorded in `docs/AOT-READINESS-REVIEW.md`.

- 35 claiming libraries, all referenced and rooted. Publish exit code 0. Binary starts and exits 0.
- 157 IL warnings in total; **0 originate in our code**.
- Dependency warnings, by package:

| Origin | Warnings | Reached through |
|---|---:|---|
| ASP.NET Core framework (`Microsoft.AspNetCore.Mvc.*`, `Microsoft.Extensions` MVC internals) | 157 | MVC: `AddControllerWithDefaultJsonSerialization` in `ISynergy.Framework.AspNetCore` (annotated `RequiresUnreferencedCode` / `RequiresDynamicCode`) |

The 157 MVC warnings are reached only through the annotated opt-in method, so they appear in this rooted analysis but
not in a consumer that does not call it.

`ISynergy.Framework.AspNetCore` holds only while the MVC opt-in method is not called. Its claim is conditional on that.

## Libraries removed from the claim (2026-12-05)

These four carried `IsAotCompatible`, but a non-annotated public API reaches a dependency that has trim or Native AOT
warnings. The claim is withdrawn and the libraries are no longer referenced or rooted here:

| Library | Dependency warnings before removal | Reached through |
|---|---:|---|
| `ISynergy.Framework.AspNetCore.Monitoring` | 2 (SignalR, `IL2026`/`IL3050`) | `UseMonitorSignalR` / `AddMonitorSignalR` (not annotated) |
| `ISynergy.Framework.Printer.Label.Dymo` | 17 (`DYMO.Connect.SDK`) | `AddDymoPrinterLabelIntegration` / `LabelPrinterService` (not annotated) |
| `ISynergy.Framework.KeyVault.OpenBao` | 8 (`VaultSharp`) | `OpenBaoKeyVaultService` (not annotated) |
| `ISynergy.Framework.UI.Blazor` | 2 (`IL2072`, Components reflection) | component base classes such as `LocalizedComponentBase` (not annotated); Razor components are not a Native AOT target |

The 29 warnings of these four are absent from the publish because the libraries are no longer analysed, not because they
were fixed. None of the four carries `IsTrimmable`, so none was added or kept. Each now has no `IsAotCompatible`, the same
as `Mail.SendGrid` and `Documents.Syncfusion`.

## Libraries that do not claim IsAotCompatible (not in this app)

| Library | Reason |
|---|---|
| `ISynergy.Framework.EntityFramework` | EF Core's `DbContext` is annotated for trimming and Native AOT; follows EF Core's contract |
| `ISynergy.Framework.EventSourcing.EntityFramework` | EF Core |
| `ISynergy.Framework.EventSourcing.Storage` | EF Core (`EventSourcingDbContext`) |
| `ISynergy.Framework.Mail.SendGrid` | SendGrid SDK uses Newtonsoft.Json |
| `ISynergy.Framework.Documents.Syncfusion` | Syncfusion SDK is documented as not AOT compatible |
| `ISynergy.Framework.AspNetCore.Monitoring` | Claim withdrawn 2026-12-05: SignalR (`UseMonitorSignalR` / `AddMonitorSignalR`) |
| `ISynergy.Framework.Printer.Label.Dymo` | Claim withdrawn 2026-12-05: DYMO.Connect.SDK |
| `ISynergy.Framework.KeyVault.OpenBao` | Claim withdrawn 2026-12-05: VaultSharp |
| `ISynergy.Framework.UI.Blazor` | Claim withdrawn 2026-12-05: Razor component reflection |
| `ISynergy.Framework.UI.WinUI`, `ISynergy.Framework.UI.Maui` | Platform heads: `IsTrimmable` only; no `IsAotCompatible` claim. Their Native AOT smoke apps are in `tests/ISynergy.Framework.UI.WinUI.TrimSmokeTests` and `tests/ISynergy.Framework.UI.Maui.TrimSmokeTests` |
| `ISynergy.Framework.UI.WPF` | WPF does not support trimming or Native AOT |

## Not verified

- Android, iOS and Mac Catalyst: not built here. Those heads are not part of this check.
- The completeness check was not tested with a negative case (a library that claims but is not referenced).
- The CI job has not run on GitHub.
- The four removed libraries were not published or analysed in this app after the change. Their warnings were measured
  before the removal only. Their own test projects were not run for this change.
