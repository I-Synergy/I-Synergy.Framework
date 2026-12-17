# Security audit proofs

Proof tests for the red-team audit of the framework libraries. They live outside `src/` and `tests/` and are not in `I-Synergy.Framework.slnx`. No application code was changed.

Each test asserts the **secure** behaviour, so it **fails while the flaw exists** and passes once it is fixed. `Control_*` tests pass today and show the guard that works.

| Finding | Test class | What it proves |
|---|---|---|
| 1, 10 | `WpfUpdateServiceProof` | Plain-http unsigned file is launched; a failed download launches a stale planted file; a short download leaves a hybrid file; the download filename escapes `%TEMP%` |
| 7 | `NpzHeaderAllocationProof` | A 181-byte zip makes the reader allocate ~576 MB before it reads data (`6000 x 6000` float64; the same header at `46000 x 46000` asks for ~17 GB) |
| 9 | `NugetUnlisterArgumentProof` | A package id injects a second `-src`, and the API key is on the process command line |

## Safety

- The `.cmd` payload only writes a marker file under `%TEMP%`. All files use random `isyn-audit-*` names and are deleted afterwards.
- NugetUnlister runs against `FakeNuget`, a stub `nuget.exe` that only records its command line. The key is a made-up marker. No feed is contacted.
- The `.npz` proof uses a 288 MB shape, not the 17 GB one.
- The WPF proofs ping `dns.google` through the service's own internet check and are `Inconclusive` when offline.

## Run

```powershell
$env:MSBUILDDISABLENODEREUSE = "1"
dotnet build security-audit/ProofTests/ProofTests.csproj -nodeReuse:false
dotnet test security-audit/ProofTests/ProofTests.csproj --no-build -nodeReuse:false
```

Run it again after each fix. The matching test should turn green.
