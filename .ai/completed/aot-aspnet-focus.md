# AOT focus: MAUI, ASP.NET (Blazor to be decided)
Status: DONE
**Status:** DONE (open decision for the user: how to prove ASP.NET under AOT, see session context)
Started: 2026-12-06
Plan: `.ai/plans/aot-samples-and-tests.md` (scope change at the end)

## Steps
- [x] Sample.WinUI: disable Native AOT
- [x] Sample.Api: Native AOT publish and warning list
- [x] Sample.Api: fix what can be fixed at the root
- [x] Sample.EventSourcing.Api: assess Native AOT
- [x] Docs and CHANGELOG

## Notes
- Sample.WinUI: `<PublishAot>false</PublishAot>` with reason comment added to `samples/Sample.WinUI/Sample.WinUI.csproj` (CRLF kept). Publish settings present: `PublishTrimmed` True and `PublishReadyToRun` True for non-Debug, False for Debug; `PublishProfile` win-$(Platform).pubxml. Debug build `-p:Platform=x64`: 0 warnings, 0 errors. Trimmed charts not verified.
- Sample.Api: fresh copy `.ai/tmp/aot-api-2026-12-06/src-copy` (git ls-files -co --exclude-standard, 4041 files), scratch props `aot-api.props` (PublishAot app-scoped). Publish 1 (`publish-api-1.log`): 39 raw warning lines, 34 unique; our code 8 unique (IL2026 x6, IL3050 x2, all `GetUriByName` with anonymous object in three Create endpoints and `TestDbContext` ctor). Fixed in `samples/Sample.Api/Endpoints/{Synchronous,Asynchronous,BadAsync}Endpoints.cs` (RouteValueDictionary; Location header unchanged). Publish 2 (`publish-api-2.log`): 33 raw, 30 unique; our code 4 unique (only `TestDbContext.cs:11`, EF Core ctor). Exit 0 both. Debug build of `samples/Sample.Api` in the repo: 0 warnings.
- Sample.Api blockers (not fixed, options in `docs/AOT-READINESS-REVIEW.md`): EF Core + InMemory (`TestDbContext`, `AddDbContext`), NSwag (`AddOpenApiDocument`, `UseSwaggerUi`) and its Newtonsoft/NJsonSchema/Namotion/YamlDotNet chain. Not set as permanent `PublishAot`: the sample cannot be AOT-publishable without a technology or feature change. `Microsoft.AspNetCore.OpenApi` not pinned (cache has 10.0.15 only): not added.
- Sample.EventSourcing.Api: `publish-es-2.log`, exit 0 with scratch `aot-es.props` (adds `GeneratePackageOnBuild=false`; the first attempt `publish-es-1.log` failed without it, a sample csproj issue). 71 raw, 55 unique. Own-code: JsonSerializer without context (Order.cs, OrderEndpoints.cs), MapPost/MapPut, scan overload of AddEventSourcingEntityFramework (Program.cs:71), EnsureCreatedAsync; framework `src/ISynergy.Framework.EventSourcing.Storage/Services/EventArchiver.cs:60` IL2026. No code changed.
- Scratch helpers: `classify.py`, `group.py` (run with `python -I`). Not run: any built or published app (the sample runs are for the user, see report). Nothing deleted. No commit.
