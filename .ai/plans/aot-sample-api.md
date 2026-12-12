# Small Native AOT API sample (option 1)

Status: APPROVED by the user 2026-12-06 ("go ahead"), details as written.

## Goal
Show, with a real Native AOT publish and a real run, that `ISynergy.Framework.AspNetCore` works in an AOT web app. Gate: 0 warnings from our code and 0 IL warnings in the publish of this sample.

## Design
- New project `samples/Sample.Api.Aot` (`Microsoft.NET.Sdk.Web`, `PublishAot=true`, `GeneratePackageOnBuild=false`, `InvariantGlobalization`), added to `I-Synergy.Framework.slnx`. `WebApplication.CreateSlimBuilder`.
- Minimal API endpoints with explicit `Produces` metadata (critical rule 10), one folder per feature, one type per file, handlers named `...CommandHandler`/`...QueryHandler` only if CQRS is used; otherwise plain endpoint classes as in Sample.Api. Data kept in a thread-safe in-memory collection (no EF Core).
- Endpoints (small): weather forecast list, create/get item (POST returns 201 with absolute `Location` via `GetUriByName` and a route value dictionary), health checks.
- JSON: a source-generated `JsonSerializerContext` registered through the existing `ConfigureDefaultJsonSerialization(...)`.
- No NSwag, no EF Core, no telemetry exporters in this sample (telemetry libraries can be added later, one at a time, with their own check).

## Reuses (rule 12)
`ISynergy.Framework.AspNetCore` (`ConfigureDefaultJsonSerialization`, health check extensions, `WebApplicationExtensions`), the endpoint pattern of `samples/Sample.Api/Endpoints`. New types: only the sample's own models and JSON context (a `Sample.Api` model type is not referenced, to avoid pulling in EF).

## Verification
1. Native AOT publish from a fresh source copy; unique warning list must be empty.
2. Run it: the permission system has denied agent runs of published apps, so a script `scripts/Invoke-AotApiSmoke.ps1` (starts the published exe with its own process handle, calls every endpoint, checks status codes and the Location header, stops its own process) is written for you to run, or for CI.
3. Optional CI job next to the existing AOT jobs (not run on GitHub from here).

## Decisions I take unless you object
- Project name `Sample.Api.Aot`; scope limited to the AspNetCore library (no OpenTelemetry/Sentry/Azure Monitor).
- The smoke script is part of the repo and wired into CI as a follow-up, not in this change.
