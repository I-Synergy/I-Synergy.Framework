# Native AOT for samples, tools and tests

Status: APPROVED by the user 2026-12-05: phases and order as written; samples that cannot be AOT are left as they are.
Starts after `winui-aot-intermittent-failure` is done (no parallel builds on this machine).

## Goal
Prove with real Native AOT publishes and runs that the framework and its dependencies work. No warning suppression of
any kind; what cannot be AOT is reported with the reason, not forced.

## Phase 1: library compatibility app (the dependency check)
A console app (plus one per UI head) with `PublishAot` that references every library claiming `IsAotCompatible` and
roots each one with `TrimmerRootAssembly`, so ILC analyses all of its code and its dependencies, not only what an app
happens to call. Gate: 0 warnings from our code; third-party warnings listed per package. Add to CI.

## Phase 2: samples
| Sample | Expectation (to be measured) |
|---|---|
| Sample.WinUI | Candidate. Third-party packages (Syncfusion, Sentry) may warn |
| Sample.Maui (Windows here; Android/iOS/Mac by the user) | Candidate. Same third-party risk |
| Sample.MessageBus.Publisher / Subscriber, Sample.Storage.Azure, Sample.Syncfusion | Candidates |
| Sample.Monitor.SignalR, Sample.Automation | To be assessed |
| Sample.Api, Sample.EventSourcing.Api | Blocked in part: EF Core is not AOT compatible; NSwag to be assessed |
| Sample.Blazor, Sample.EventSourcing.Web | Not possible for Blazor Server (ASP.NET Core does not support it with Native AOT) |
| Sample.WPF | Not possible: WPF does not support trimming or Native AOT |
| Sample.AppHost | Not useful: development-time orchestrator |
| Sample.Shared, Sample.MessageBus.Shared | Libraries; covered through the apps |
| tools/NugetUnlister | To be assessed (NuGet client libraries) |
| performance/* | Out of scope: BenchmarkDotNet hosts |

## Phase 3: tests under Native AOT
MSTest supports Native AOT from 4.4 (repository: 4.5.3), through `PublishAot` and Microsoft.Testing.Platform.
40 test projects: 21 use Moq (runtime proxy generation, does not run under AOT), 7 use Reqnroll (AOT support
unverified), plus Playwright, WPF and EF Core based ones.
1. Pilot: Mathematics.Tests (no Moq/Reqnroll). Measure publish time, memory, pass count against the JIT run.
2. If worthwhile: the other projects without Moq/Reqnroll/EF (EventSourcing, Financial, Geography, IO, Storage, ...),
   as an additional CI job. JIT test runs stay as they are.
3. Not planned: replacing Moq across 21 projects only to run tests under AOT.

## Decisions for the user
- Approve phases and order.
- Samples that cannot be AOT: leave as they are (recommended), or rewrite (e.g. API sample without EF Core).
- Phase 3 beyond the pilot: decide on the pilot's numbers.

## Reuses
`scripts/Invoke-TrimSmoke.ps1` (warning attribution and AOT gate), existing trim smoke apps.

## Scope change (user, 2026-12-06)
"disable aot for winui sample and focus only aot for maui, asp.net and maybe blazor".
- Sample.WinUI: no Native AOT (Syncfusion charts crash under AOT, reproduced without our code). The `x:Bind` and library trim work stays.
- In scope: MAUI (Windows done; Android/iOS/Mac by the user), ASP.NET (Sample.Api first, Sample.EventSourcing.Api assessed).
- Blazor: both web samples are Blazor Server, which Native AOT does not support; a WebAssembly route needs a decision by the user.
- Deferred: console samples, tools, other samples, Phase 3 test pilot.
- User decision (2026-12-06): "skip blazor". No AOT work for Blazor; the scope is MAUI and ASP.NET.
