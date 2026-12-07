# Sonar suppression removal
Status: IN PROGRESS
Started: 2026-12-07

## Steps
- [x] Group 1 Mathematics NOSONAR
- [ ] Group 2 Maui/UI/Blazor NOSONAR
- [ ] Group 3 WinUI/WPF NOSONAR
- [ ] Group 4 remaining NOSONAR
- [ ] Group 5 S2436 bootstrapper pragmas
- [ ] Group 6 Android OnBackPressed CA1422
- [ ] Group 7 NoWarn list + MSTEST0001
- [ ] Group 8 unreachable code + EuclidianCoordinateBase null
- [ ] Group 9 push and verify

## Notes
Inventory of NOSONAR lines: .ai/tmp/nosonar.txt
- Group 1 (Mathematics): PARTIAL, 18 of 47 NOSONAR removed by root fixes (Special.cs, Octave Pi/Eps/Elements/_dimensionOffset/GetHashCode, REnvironment CreateVector/CreateMatrix/Elements, NpzDictionary LINQ, Entropy LINQ Sum). Build and Mathematics tests green (977 passed, 1 skipped). 29 remain unresolved: the Sonar rule could not be confirmed (no Sonar issue export for Mathematics; the Sonar analyzer injected into the build reported nothing), so no fix was guessed. Remaining sites are listed in the session report.
