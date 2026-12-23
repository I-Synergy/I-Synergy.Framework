# I-Synergy Framework MessageBus Azure

Azure Service Bus integration for the message bus.

## Subscribing

`SubscriberServiceBus<TEntity, TOption>` is the base class of a subscriber. It is public and abstract: derive a concrete
subscriber from it, implement `ProcessDataAsync` and `ValidateMessage`, and register the subscriber type with the subscribe
extensions. The second type argument of the extension is the subscriber, not the abstract base class.

AOT-safe registration, with a `JsonTypeInfo<T>` from a `[JsonSerializable]` context. The subscriber constructor takes the
`JsonTypeInfo<T>` and passes it to the base constructor:

```csharp
public sealed class OrderSubscriber(
    IOptions<AzureSubscriberOptions> options,
    ILogger<SubscriberServiceBus<OrderMessage, AzureSubscriberOptions>> logger,
    JsonTypeInfo<OrderMessage> jsonTypeInfo)
    : SubscriberServiceBus<OrderMessage, AzureSubscriberOptions>(options, logger, jsonTypeInfo)
{
    public override Task<bool> ProcessDataAsync(OrderMessage queueMessage) => Task.FromResult(true);

    public override bool ValidateMessage(OrderMessage message) => message is not null;
}

services.AddAzureMessageBusSubscribeIntegration<OrderMessage, OrderSubscriber>(configuration, OrderJsonContext.Default.OrderMessage);
```

Reflection-based registration. The subscriber constructor takes the options and the logger only, and the overload is not
compatible with Native AOT publishing:

```csharp
services.AddAzureMessageBusSubscribeIntegration<OrderMessage, OrderSubscriber>(configuration);
```

The subscriber is registered as a singleton and is resolved as `ISubscriberServiceBus<OrderMessage>`. Its constructor only
validates the options; the connection to Azure Service Bus is opened by `SubscribeToMessageBusAsync`.

A message that cannot be deserialized, or whose validation returns `false` or throws, is dead-lettered.
