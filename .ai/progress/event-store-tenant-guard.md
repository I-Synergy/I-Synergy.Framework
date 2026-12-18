# Event store tenant guard
Status: DONE (not committed)
Started: 2026-12-18

## Steps
- [x] Add TenantGuardModes enum and EventSourcingTenantGuardOptions (EF project)
- [x] Add EventSourcingSystemScope (AsyncLocal, IDisposable) (EF project)
- [x] Add EventSourcingTenantGuard shared guard (EF project)
- [x] Wire guard into EventStore (append, snapshot, version-detail messages) and DI registration
- [x] Wire guard into EventArchiveReader and Storage DI; EventArchiver doc comment only
- [x] Update EventStoreTests; add guard tests (EF) and EventArchiveReader tests (Storage)
- [x] Build and test EF and Storage test projects, plus sample if affected
- [x] Update skill doc and tests/skills example; run scripts/check-consumer-skills.py

## Notes
- Council decision: Ambient default, Strict and Off opt-in, explicit system scope. No commit.
