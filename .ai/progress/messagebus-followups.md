# MessageBus Follow-ups (IL2026/IL3050 pragmas, subscriber lifetime)
**Status:** DONE
Started: 2026-12-07

## Steps
- [x] Baseline build warnings for MessageBus.Tests, MessageBus.Azure.Tests, MessageBus.RabbitMQ.Tests
- [x] Task A: replace IL2026/IL3050 pragmas in Azure tests with RequiresUnreferencedCode/RequiresDynamicCode
- [x] Task A: replace IL2026/IL3050 pragmas in RabbitMQ tests (incl. Fixtures) with annotations
- [x] Task A: verify no pragma/SuppressMessage left in the two test projects, warning count after
- [x] Task B: AddSubscribingQueueMessageBus registers TImplementation once and forwards the interface (all overloads)
- [x] Task B: publishing helper checked for the same flaw (report only)
- [x] Task B: update tests to AreSame and add per-lifetime same-instance tests
- [x] CHANGELOG.md Unreleased Fixed entry
- [x] Build src/ISynergy.Framework.MessageBus and the three test projects, build samples/Sample.MessageBus.Subscriber
- [x] Run the three test projects

## Notes
- Pragma inventory (test projects): Azure ServiceCollectionExtensionsTests.cs (2 disables, 1 restore), Azure Services/ServiceBusConstructorTests.cs (CreatePublisher helper), RabbitMQ ServiceCollectionExtensionsTests.cs (2 blocks), RabbitMQ ServiceCollectionExtensionsOptionsTests.cs (2 blocks), RabbitMQ Fixtures/TestSubscriberServiceBus.cs and TestPublisherServiceBus.cs (ctors).
- Library reflection ctors/overloads are already annotated with RequiresUnreferencedCode/RequiresDynamicCode.
- Warnings (Release build): Azure.Tests 4 before, 0 after; RabbitMQ.Tests 0 before (pragmas hid them), 0 after; MessageBus.Tests 0 before, 0 after.
- Azure fixture ctor and the RabbitMQ fixture ctors are annotated; Azure CreatePublisher helper and RabbitMQ CreatePublisher/CreateSubscriber helpers moved to the JsonTypeInfo (AOT) overloads, with one annotated reflection-path publisher test kept in Azure.
- RabbitMQ: new TestPublisherServiceBusAot fixture. TestPublisherServiceBus is now unused by any test (left in place, not deleted).
- Test results: MessageBus.Tests 17 passed, 1 skipped (pre-existing Reqnroll scenario "Publishing to an empty topic name throws exception"), 0 failed. Azure.Tests 39 passed. RabbitMQ.Tests 42 passed.
- Samples: samples/Sample.MessageBus.Subscriber builds with 0 warnings (uses AddAzureMessageBusSubscribeIntegration). samples/Sample.MessageBus.Publisher builds with 2 pre-existing warnings (IL2026/IL3050 at Program.cs:28, reflection overload AddAzureMessageBusPublishIntegration<T>; not introduced here, not changed).
- Prior note in .ai/progress/subscriber-bus-registration.md (interface left as a second singleton) is superseded by this change.
