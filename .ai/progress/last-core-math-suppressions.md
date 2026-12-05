# Last Core and Mathematics suppressions
**Status:** DONE (council decision in .ai/plans/core-math-last-suppressions.md implemented; the analysis below is superseded by it)
Started: 2026-12-04

## Implementation steps (council decision)
- [x] Impl 1a: DefaultJsonSerializers: remove CreateEnumConverter suppression; enum converter only in CreateDefault/CreateWeb; WithContext adds none
- [x] Impl 1b: Repo-wide WithContext / AspNetCore context consumers: searched (src, samples, tests, docs). Only in-repo consumers of WithContext: TrimSmokeTests SmokeJsonContext (opt-in added in Impl 4a) and AspNetCore.Tests TestJsonContext (no enum properties, no change needed). No sample passes a context to the AspNetCore overloads.
- [x] Impl 1c: XML docs (Core DefaultJsonSerializers, AspNetCore JsonSerializerExtensions, 4 context overloads) and JIT tests in tests/ISynergy.Framework.Core.Tests/Serializers (run pending)
- [x] Impl 2a: ElementSize via RuntimeHelpers.SizeOf(RuntimeTypeHandle) (present in net10.0 and net11.0 ref packs), reference-type NotSupportedException, suppression removed
- [x] Impl 2b: ElementSize tests (ElementSizeTest.cs: primitives, decimal, Half, enum, struct, struct with bool, Complex, reference type, null) and GetNumberOfBytesTest.cs (run pending)
- [x] Impl 3: NpzDictionary classes: class-level RequiresUnreferencedCode/RequiresDynamicCode, suppressions removed, OpenEntry comment fixed (build pending)
- [x] Impl 4a: Trim smoke extension (SmokeJsonContext opt-in, Mathematics reference, GetNumberOfBytes primitive/enum/struct): JIT 16/16 PASS (the count is 16 checks; an earlier note said 27, which was wrong). Release --no-incremental Core + Mathematics: 0 warnings, 0 errors. No IL code and no AOT suppression left in Core or Mathematics (ILanguageService doc that advised suppressing IL2026 reworded).
- [x] Impl 4b: Core 716/716 (incl. 6 new serializer tests), Mathematics 977 passed / 1 skipped / 0 failed, AspNetCore 19/19 (Release build of Core and Mathematics: 0 warnings, 0 errors, --no-incremental; tests run Debug)
- [x] Impl 4c: Native AOT publish (ReleaseNativeAot config, win-x64, props .ai/tmp/aot-core-math-1/aot.props, log .ai/tmp/aot-core-math-1/publish.log, exit 0); run from empty .ai/tmp/aot-core-math-1/run-empty: ALL TRIM SMOKE CHECKS PASSED, 16/16 checks, exit 0. Repeated on the final code with IsAotCompatible restored (.ai/tmp/aot-core-math-2, publish exit 0, run exit 0, 16 PASS, 0 FAIL). 0 IL warnings originate in Core or Mathematics (warnings only in the smoke app's own Program.cs)
- [x] Impl 4d: IsAotCompatible restored on Core and Mathematics (EnableSingleFileAnalyzer removed as redundant); Release --no-incremental Core and Mathematics 0 warnings; Release Mvvm, AspNetCore, Globalization 0 warnings
- [x] Impl 5: CHANGELOG (claim bullet replaced; [BREAKING] WithContext, GetNumberOfBytes, NpzDictionary entries), docs/AOT-READINESS-REVIEW.md (rows, Phase 2 status, dependency row), Core readme trimming section, docs/libraries DefaultJsonSerializers page, .ai/session-context.md (Written By: Claude Code, new block above the existing ones)

## Steps (analysis, superseded)
- [x] Step 1: Read the three suppression sites and their call graphs (Core DefaultJsonSerializers; Mathematics ElementSize; Mathematics NpzDictionary.OpenEntry)
- [x] Step 2: DefaultJsonSerializers IL3050: no AOT-safe fix without a behaviour change or public contract break. Suppression KEPT
- [x] Step 3: ElementSize IL3050: no fix without changing public GetNumberOfBytes behaviour for struct arrays (pinned by ElementSizeTest Complex case). Suppression KEPT
- [x] Step 4: NpzDictionary OpenEntry IL2026/IL3050: all six callers sit in public or interface members (IL3051 forbids the attributes); no fix without a contract change. Suppressions KEPT
- [ ] Step 5: Release IL diagnostic check: not run (no source changed, so no new evidence)
- [ ] Step 6: Restore IsAotCompatible for Core and Mathematics: NOT APPLICABLE (suppressions remain; the all-or-nothing gate is not met)
- [ ] Step 7: Native AOT smoke extension and Core.Tests / Mathematics.Tests run: NOT APPLICABLE (no code changed)
- [ ] Step 8: CHANGELOG, AOT-READINESS-REVIEW, readmes, session-context: NOT APPLICABLE (no state change; findings recorded here)

## Notes

### Measured counts
- ElementSize.Of call expressions: 9 occurrences in 5 files (MatNode.cs:154, NpyFormat.Writer.cs:183, Matrix.Common.cs:80, Matrix.Conversions.cs:600, Matrix.Tensor.cs:72, 204, 205, 238, 239). The brief said 8; the 204/205 pair accounts for the difference. GetNumberOfBytes (public, Matrix.Common.cs:77) reaches it transitively from Matrix.Tensor.cs:23 and :48.
- NpzDictionary<T>.OpenEntry: 6 callers (lines 62, 150, 162, 193, 204, 210). Public or interface members: IEnumerable<T>.GetEnumerator, Values, this[string], TryGetValue, GetEnumerator, IEnumerable.GetEnumerator; CopyTo and Contains reach it through enumeration.

### Core DefaultJsonSerializers (IL3050)
- The suppressed call is `new JsonStringEnumConverter()` in the shared CreateOptions, used by CreateDefault/CreateWeb (already RequiresDynamicCode) and by WithContext (the AOT path).
- Generic `JsonStringEnumConverter<TEnum>` needs one registration per enum type. A library-side fix would therefore leave enums serialized as numbers on the WithContext path until every consumer registers each enum. That is a behaviour change.
- Option B: consumers add `[JsonSourceGenerationOptions(UseStringEnumConverter = true)]` to their context. This is AOT-safe, but it moves the fix to consumers. Removing the runtime converter from WithContext changes output for any consumer that does not opt in. Behaviour change.
- Keep: the existing Native AOT run (aot-core-1) proves string enum round-trip through WithContext.

### Mathematics ElementSize (IL3050)
- The MarshalSizeOf fallback runs only for non-primitive types other than decimal and Half, i.e. custom structs.
- Buffer.BlockCopy callers (Matrix.Conversions:600, Matrix.Tensor:72/204/205/238/239) only accept primitive arrays, so struct arrays already fail there.
- NpyFormat.Writer.cs:183 computes bytes, then throws NotSupportedException for any type outside its dtype list, so the value is discarded. Replacing the fallback with a throw would not change the exception type there.
- The live behaviour change is public `GetNumberOfBytes(this Array)`: for a struct array it returns the Marshal.SizeOf value today. ElementSizeTest.cs:40 pins the Complex case (Marshal.SizeOf(Complex)). A closed switch that adds Complex=16 keeps that value but leaves arbitrary user structs without a managed size, so the public method's behaviour for them must change (throw) or the suppression stays. Behaviour change.
- Options for council: (A) closed switch plus throw for other structs (public behaviour change for GetNumberOfBytes on struct arrays); (B) additive generic overload `GetNumberOfBytes<T>` using Unsafe.SizeOf<T>, with the Array overload unchanged (suppression still needed for the runtime-typed path); (C) keep.

### Mathematics NpzDictionary.OpenEntry (IL2026/IL3050)
- OpenEntry calls the protected virtual Load, which carries RequiresUnreferencedCode/RequiresDynamicCode, and then NpyFormat.Load<T>.
- The reaching members are interface implementations, so IL3051 forbids the attributes on them.
- Option A: eager load in the constructor (already annotated RUC/RDC) removes the call from OpenEntry. Behaviour change: arrays load at construction rather than on access, memory use changes, and calling the virtual Load from the base constructor runs before any subclass state is set. Council.
- Option B: drop IReadOnlyDictionary / ICollection<T> from the class. Public contract break. Council.
- Keep: as the brief states.

## Verification
- No source file was edited in this run, so no build, test or AOT run was performed for these libraries. The Release IL state is the one already recorded in .ai/progress/remove-trim-suppressions.md (Core 0, Mathematics 0 for the non-suppressed diagnostics).
