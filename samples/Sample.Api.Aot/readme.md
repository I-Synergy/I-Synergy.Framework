# Sample.Api.Aot

A small ASP.NET Core minimal API that is published with Native AOT and uses `ISynergy.Framework.AspNetCore`. It is the
smallest end-to-end example of the framework running under Native AOT: no EF Core, no NSwag, no OpenTelemetry or
other telemetry exporters.

## What it shows

| Feature | Where |
|---|---|
| Native AOT and invariant globalization in the project | `Sample.Api.Aot.csproj` (`PublishAot`, `InvariantGlobalization`) |
| Slim host builder | `Program.cs` (`WebApplication.CreateSlimBuilder`) |
| Source-generated JSON through the framework | `Serialization/SampleApiAotJsonContext.cs`, `ConfigureDefaultJsonSerialization(context)` |
| Health routes from the framework | `MapDefaultHealthEndpoints()`: `GET /health` and `GET /alive` |
| Create and read an item with an absolute `Location` | `Endpoints/ItemEndpoints.cs` (`LinkGenerator.GetUriByName` with a `RouteValueDictionary`) |
| Validation with Data Annotations | `Models/CreateItemRequest.cs`, `AddValidation()` in `Program.cs` |
| Explicit `Produces` metadata on every route | `Endpoints/*.cs` |
| Thread-safe in-memory data | `Data/ItemStore.cs` (`ConcurrentDictionary`) |

## Endpoints

| Method and route | Response |
|---|---|
| `GET /WeatherForecast` | 200, five forecast items |
| `POST /items` with `{"name": "...", "quantity": 1}` | 201, body is the item, `Location` is the absolute URI of the item |
| `GET /items/{id}` | 200 with the item, or 404 |
| `GET /health`, `GET /alive` | 200 when healthy |

`POST /items` returns 400 with a validation problem when `name` is empty or longer than 100 characters, or when
`quantity` is outside 1 to 1000.

Every route is in the `api` rate limit (1000 requests per minute per process). Data is kept in memory and is lost when
the process stops.

## Publish

From the repository root (Windows x64):

```powershell
dotnet publish samples/Sample.Api.Aot/Sample.Api.Aot.csproj -c Release -r win-x64 -o <absolute-output-folder>
```

`PublishAot` is set in the project, so no extra properties are needed. The output folder contains
`Sample.Api.Aot.exe`.

## Run

```powershell
& "<absolute-output-folder>\Sample.Api.Aot.exe" --urls http://127.0.0.1:5088
```

Then open `http://127.0.0.1:5088/WeatherForecast` or `http://127.0.0.1:5088/health`.

## Smoke test

`scripts/Invoke-AotApiSmoke.ps1` (PowerShell 7) starts the published executable, waits for `/health`, calls every
endpoint, checks the status codes, the `Location` header, the JSON shape and the 404 and validation cases, stops only
the process it started, and prints a PASS/FAIL summary. Exit code 0 means every check passed.

```powershell
pwsh -File scripts/Invoke-AotApiSmoke.ps1 -ExePath "<absolute-output-folder>\Sample.Api.Aot.exe" -Port 5088
```

## Notes

- The framework's `MapDefaultHealthEndpoints` caches and times out the health routes with the policy named
  `HealthChecks`. `AddDefaultHealthPolicies()` registers that policy; `Program.cs` calls it before the app is built.
  Without it, `UseRequestTimeouts` fails a health request at run time.
- Every type that an endpoint reads or writes must be listed in `SampleApiAotJsonContext`. A missing type fails at
  run time under Native AOT.
- Warnings are not suppressed anywhere in this project.
