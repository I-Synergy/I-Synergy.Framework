# Subscriber bus registration (public SubscriberServiceBus, two-generic subscribe extensions)
Status: DONE
Started: 2026-12-06

## Steps
- [x] Make SubscriberServiceBus<TEntity,TOption> public in Azure and RabbitMQ; make required option/interface types public
- [x] Replace one-generic subscribe extensions with <TMessage, TImplementation> overloads (Azure and RabbitMQ), remove old overloads
- [x] Update XML docs and project readmes
- [x] Update samples/Sample.MessageBus.Subscriber (concrete subscriber + two-generic call)
- [x] Rewrite Azure and RabbitMQ extension tests (concrete test subclass, build + resolve assertions, no workaround)
- [x] Grep solution for other callers of removed overloads and fix
- [x] CHANGELOG.md Unreleased entries (Changed/BREAKING, Fixed)
- [x] Build src Azure and RabbitMQ projects (Release)
- [x] Build and run Azure test project
- [x] Build and run RabbitMQ test project
- [x] Build Sample.MessageBus.Subscriber (Release)

## Notes
- Azure tests: 37 passed, 0 failed, 0 skipped. RabbitMQ tests: 41 passed, 0 failed, 0 skipped.
- The shared AddSubscribingQueueMessageBus registers TImplementation and ISubscriberServiceBus<T> as two singletons (not one shared instance). Left unchanged; the tests assert the interface resolves to a stable singleton of the subclass.
- No RabbitMQ subscriber sample exists; only the Azure subscriber sample was updated.
