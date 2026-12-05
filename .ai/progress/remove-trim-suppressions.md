# Remove trim/AOT suppressions (in-scope list)
Status: IN PROGRESS
Started: 2026-12-04

## Steps
- [x] Step 1: Repo-wide search for suppressions (src, samples, smoke apps, tests reported only)
- [x] Step 2: Core ObservableValidatedClass (IL2075, IL2026): IL2026 suppression removed (not needed); IL2075 on Validate KEPT (class-level DAM does not reach this.GetType(); RUC would reach 3 Mvvm call sites plus every consumer view model)
- [x] Step 3: Core ObservableClassExtensions (IL2075): KEPT. Equals is an override of object.Equals (RUC impossible); 2 call sites in ObservableClass
- [x] Step 4: Core BaseCollectionExtensions (IL2072): suppression replaced by RUC on the internal helper and on 4 public ToDataTable overloads (Core); no real annotation exists for PropertyInfo.PropertyType
- [x] Step 5: Core DefaultJsonSerializers (IL3050): KEPT, proven by run: Core TrimSmokeTests NativeAOT (aot-core-1) serializes enum as "Active" via WithContext, round-trip OK
- [x] Step 6: Physics EnumExtensions (IL2075): DAM(All) on the generic parameter, typeof(T); suppression removed; 0 diagnostics; test added
- [x] Step 7: EventSourcing.EntityFramework: EventSourcingDbContext ctor RUC+RDC (EF contract); interface implementations (IEventTypeResolver, IEventSerializer) KEPT suppressed (IL3051 forbids the attributes)
- [x] Step 8: EventSourcing.Storage ReflectionAggregateFactory.Create: KEPT suppressed (interface member, IL3051)
- [x] Step 9: Mathematics: Debug NoWarn removed (0 Debug diagnostics, 0 Release IL); ElementSize suppression KEPT (guarded Marshal.SizeOf fallback; 8 call sites in 5 files); NpzDictionary OpenEntry KEPT (interface members, IL3051)
- [x] Step 10: UI.WPF ConfigureServices: suppression replaced by RUC (same as WinUI scanning overload)
- [x] Step 11: Sample.WinUI GlobalSuppressions.Trimming.cs: NOT changed (XAML-generated code; no trimmed publish of Sample.WinUI run) - left, reported
- [x] Step 12: Sample.Blazor MainLayout.razor.cs: the attribute is a Sonar SuppressMessage (S3881), not a trim/AOT suppression - out of scope, unchanged
- [x] Step 13: Per-library Release builds: Core 0, Physics 0, ES.EntityFramework 0, ES.Storage 0, Mathematics 0 (Release and Debug), UI.WPF 0
- [x] Step 14: Test projects pass: Core, Physics (new test), Mathematics, ES.EntityFramework, ES.Storage, Mvvm, UI.WPF
- [x] Step 15: WinUI AOT 29/29 (aot-winui-2, 0 framework warnings); MAUI AOT 43/43 (aot-maui-2, 1 MAUI-internal IL2070); Core smoke AOT pass (aot-core-1)
- [x] Step 16: Reassessment written in the report
- [x] Step 17: CHANGELOG, docs/AOT-READINESS-REVIEW.md, readmes (Core, UI.WPF). WinUI tests (arm64) also pass after the EnumToBooleanConverter null guard.
- Open (not done, reported): Sample.WinUI GlobalSuppressions.Trimming.cs (no trimmed Sample.WinUI publish run); Validate, GetProperties(Equals), ElementSize, NpzDictionary.OpenEntry and EventSourcing interface members (contract or interface changes required).

## Notes
- Out of scope: IL2075 on EnumExtensions.GetDescription / GetLocalizedDescription (Core EnumExtensions.cs lines 20, 51). Not edited.
- Test-project suppressions (CQRS.Tests, EventSourcing.Storage.Tests, MessageBus.*.Tests, Mvvm.Tests, UI.Maui.Windows.Tests, UI.WinUI.Tests) are not in the listed scope; reported only.
- Mathematics: `NoWarn IL2026;IL3050` in ISynergy.Framework.Mathematics.csproj line 18 (per user: Debug-only).
