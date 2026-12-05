# WinUI Native AOT smoke app: intermittent early exit
**Status:** DONE (default trimmed mode of the smoke script not yet run; see Notes)
Started: 2026-12-05

Known: 16 of 40 win-x64 launches of the WinUI AOT smoke app (commit c43da655c) ended after about 0.6 s with exit code 0
and no result file; one stderr held only "Unhandled exception.". MAUI AOT: 0 of 22. Raw data: `.ai/tmp/perf-2/results/`.

## Steps
- [x] Reproduce with repeated launches of an existing AOT publish and record the failure rate
- [x] Make the smoke app record the full exception and never exit 0 without a passing result
- [x] Find the root cause and attribute it (framework, smoke app, WinUI / Windows App SDK, runtime)
- [x] Fix it if the fix needs no public contract break; otherwise report options
- [x] Make the smoke script launch the app repeatedly and fail on any bad launch
- [x] Verify with repeated AOT launches and the existing tests
- [x] Update docs and session context

## Notes
- Reproduced: existing perf-2 AOT publish 31 of 40 launches without a passing result (`.ai/tmp/winui-aot-rc/repro-perf2`).
- Root cause (smoke app): scenarios close the only window; default `DispatcherShutdownMode.OnLastWindowClose` ends the
  message loop once the runner yields in the Preferences storage IO. Deterministic with a 1 s delay: 0/10 pass; with
  explicit shutdown 10/10; with a window kept open 10/10 (instrumented AOT build); trimmed JIT 0/5 vs 5/5.
- Final code, fresh AOT publish: 100/100 launches pass (`.ai/tmp/winui-aot-rc/final2/runs`). `src/` and shared scenarios
  unchanged, so the WinUI test project was not re-run.
- A parse-only check of the changed script was denied by the permission classifier. Later (2026-12-05, user request):
  `-SelfTest` passed and `-Aot` passed 10/10 launches for both heads. The default trimmed mode has not been run.
