# EventSourcing reflection trim (council decision items 1-5)
Status: DONE
Started: 2026-12-04

**Status:** DONE (all steps verified; open items listed in Notes)

Plan: .ai/plans/eventsourcing-reflection-trim.md (Decision section, items 1-5)

## Steps
- [x] Step 1: Derive golden data from the old reflection serializer and resolver (EF test project, before deletion). Old-code run: 31/31 pass
- [x] Step 2: EventSourcing core: IEventTypeResolver default GetTypeNames (in EF); IEventStore typed GetEventsByTypeAsync<TEvent>
- [x] Step 3: EntityFramework: DictionaryEventTypeResolver read aliases + write names; JsonSourceGeneratedEventSerializer(IJsonTypeInfoResolver) owns options; eager scan registration (annotated); EventStore typed overload
- [x] Step 4: EntityFramework: deleted DefaultEventTypeResolver.cs, JsonReflectionEventSerializer.cs; reflection registration overload removed
- [x] Step 5: Storage: DictionaryAggregateFactory.Register<T>; aggregate scan NOT added (needs IL2072 suppression); deleted ReflectionAggregateFactory.cs; EventArchiver reflection ctor removed; csproj comment fixed
- [x] Step 6: Tests: EF (AggregateRepositoryTests, EventStoreTests, EventCompatibilityGoldenTests, DictionaryEventTypeResolverTests), Storage (AggregateFactoryTests, ServiceCollectionExtensionsTests)
- [x] Step 7: Sample.EventSourcing.Api updated (OrderEventJsonContext, scan registration, Register<Order>, typed query)
- [x] Step 8: Release clean rebuilds (-t:Rebuild) of the three libraries: 0 IL, 0 CS
- [x] Step 9: EF tests 41/41, Storage tests 13/13, EventSourcing core tests 45/45, sample Release build 0 errors
- [x] Step 10: Readmes (EF, Storage, Azure, S3), CHANGELOG [BREAKING], docs/AOT-READINESS-REVIEW.md, .ai/session-context.md. No docs/libraries page exists for EventSourcing
- [x] Step 11: IsAotCompatible not set on EventSourcing.Storage (depends on EventSourcingDbContext, EF contract)

## Notes
- Deleted (approved): src/ISynergy.Framework.EventSourcing.EntityFramework/Services/DefaultEventTypeResolver.cs,
  src/ISynergy.Framework.EventSourcing.EntityFramework/Services/JsonReflectionEventSerializer.cs,
  src/ISynergy.Framework.EventSourcing.Storage/Services/ReflectionAggregateFactory.cs.
- No test file solely tests a deleted type; tests of deleted types are replaced in place.
- Not changed (report only): AggregateRepository skips unresolved events (AggregateRepository.cs lines 125-129 area).
