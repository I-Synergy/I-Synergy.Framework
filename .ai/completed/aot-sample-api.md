# Small Native AOT API sample
Status: DONE
**Status:** DONE. Smoke script run by the user on `run3-publish`: PASS, 11 of 11 checks (2026-12-06).
Started: 2026-12-06
Plan: `.ai/plans/aot-sample-api.md` (approved)

## Steps
- [x] Create samples/Sample.Api.Aot and add it to the solution
- [x] Endpoints, JSON context and health checks
- [x] Debug build with 0 warnings
- [x] Native AOT publish from a fresh copy: warning list
- [x] Fix every warning from our code at the root
- [x] scripts/Invoke-AotApiSmoke.ps1
- [x] Docs, CHANGELOG, readme
- [x] Verify the health policy claim (ASP.NET Core behaviour for unknown named policies): timeout middleware throws, output cache does not
- [x] Add the helper that registers the health policies (AddDefaultHealthPolicies)
- [x] MapDefaultHealthEndpoints: Produces metadata 200 and 503 on /health and /alive
- [x] Update callers: Sample.Api.Aot, library readme (Sample.Api and Sample.EventSourcing.Api do not call the helper, unchanged)
- [x] MSTest tests in tests/ISynergy.Framework.AspNetCore.Tests (WebApplicationExtensionsTest.cs, 7 tests; WebApplicationExtensionsTests.cs is an empty leftover to delete)
- [x] Run the AspNetCore tests (26/26 passed)
- [x] Debug builds of the changed samples (Sample.Api.Aot 0 warnings)
- [x] Fresh source copy run3-src and Native AOT publish of Sample.Api.Aot (0 warnings, run3-publish)
- [x] Library AOT compatibility publish (0 IL warnings, publish-run3)
- [x] Smoke script: no change needed (checks status codes only)
- [x] CHANGELOG and docs/AOT-READINESS-REVIEW.md updated

## Notes
- Publish fresh copies: `.ai/tmp/aot-sample-api/run1-src` (4 IL2026 from MaxLength, fixed) and `run2-src` (0 warnings). Output `run2-publish/Sample.Api.Aot.exe`.
- Smoke script NOT run (by rule). Parse check of the script via pwsh was denied by the permission system; not retried.
- Library finding: MapDefaultHealthEndpoints needs the output-cache and request-timeout policy "HealthChecks", not registered by the library (sample registers it).
- Health routes from the library do not declare Produces metadata.
- Status stays IN PROGRESS until the user runs the smoke script.

- [x] Smoke script run by the user: PASS 11/11
