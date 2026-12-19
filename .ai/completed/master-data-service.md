# Master data service: dynamic collections
Status: DONE
**Status:** DONE
Started: 2026-12-19
Plan: .ai/plans/master-data-merge-layer.md

## Steps
- [x] 1. Abstractions: IMasterDataCollection<TItem, TKey>, IMasterDataProvider<TItem>
- [x] 2. MasterDataCollection<TItem, TKey>: snapshot, single-flight load, failure handling, duplicate-key error, expiry, search
- [x] 3. Extend IMasterDataService and MasterDataService: GetCollection, LoadAsync, EnsureLoadedAsync, Clear
- [x] 4. AddMasterData(Action<MasterDataBuilder>), AddCollection<TItem, TKey, TProvider>; TryAdd semantics kept
- [x] 5. Tests to 100% line and branch coverage of the new code
- [x] 6. README, consumer skill (compiled example), CHANGELOG
- [x] 7. Release build 0 warnings, AOT claim check, check-consumer-skills.py, vulnerable and deprecated checks, Core and MasterData tests
- [x] 8. Report the application migration list to the owner

## Notes
- Open questions A (titles/salutations/units fixed or dynamic) and B (key types) do not block step 1; the abstractions are generic.
- Plan said "builder interface"; the builder becomes a concrete class in step 4 (Extensions), so step 1 has no builder abstraction.

- Step 2 also carried the collection tests; step 3 carried the service tests (187 tests, 100% line and branch so far).
- Step 3 split the interface: non-generic IMasterDataCollection (loading side) and IMasterDataCollection<TItem, TKey> (reads), file naming as IResult{T}.cs. The fixed lookups are now shared statics so a DI-built service does not rebuild them.
- Step 4: MasterDataBuilder is in Services/ (like SupportedCulturesBuilder), AddMasterData(configure) in Extensions. TProvider carries [DynamicallyAccessedMembers(PublicConstructors)] for the trim analyzer. Registration tests written with it (194 tests, 100% line and branch). Step 5 now only needs a final coverage and edge review.
- Step 5: edge review added guards for a null item and a null key from the provider (clear InvalidOperationException instead of a NullReferenceException), documented that Clear does not cancel a load in progress, and added tests for cancelled reload, list copying and both guards. 198 tests, 100% line and branch, 5 repeat runs stable.
- Step 6: package README section, skill section with three compiled examples (core.masterdata-provider/-register/-read), CHANGELOG entry extended. check-consumer-skills OK (137 blocks).
- Step 7: Release build 0 warnings; MasterData 198 tests, 100% line+branch; Core 837 tests; check-consumer-skills OK; vulnerable/deprecated clean; AOT claim 36 libraries OK; real Native AOT publish (win-arm64, ReleaseNativeAot) exit 0, no IL warnings, binary exit 0.
- Step 8: migration list written as an appendix to the plan and reported to the owner. The application itself is not changed (separate repository, separate session).
