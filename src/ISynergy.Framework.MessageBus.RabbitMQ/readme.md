# I-Synergy Framework MessageBus RabbitMQ

RabbitMQ integration for the message bus.

## Subscribing

`SubscriberServiceBus<TEntity, TOption>` is the base class of a subscriber. It is public and abstract: derive a concrete
subscriber from it, implement `ProcessDataAsync` and `ValidateMessage`, and register the subscriber type with the subscribe
extensions. The second type argument of the extension is the subscriber, not the abstract base class.

AOT-safe registration, with a `JsonTypeInfo<T>` from a `[JsonSerializable]` context. The subscriber constructor takes the
`JsonTypeInfo<T>` and passes it to the base constructor:

```csharp
public sealed class OrderSubscriber(
    IOptions<RabbitMQSubscriberOptions> options,
    ILogger<SubscriberServiceBus<OrderMessage, RabbitMQSubscriberOptions>> logger,
    JsonTypeInfo<OrderMessage> jsonTypeInfo)
    : SubscriberServiceBus<OrderMessage, RabbitMQSubscriberOptions>(options, logger, jsonTypeInfo)
{
    public override Task<bool> ProcessDataAsync(OrderMessage queueMessage) => Task.FromResult(true);

    public override bool ValidateMessage(OrderMessage message) => message is not null;
}

services.AddRabbitMQMessageBusSubscribeIntegration<OrderMessage, OrderSubscriber>(configuration, OrderJsonContext.Default.OrderMessage);
```

Reflection-based registration. The subscriber constructor takes the options and the logger only, and the overload is not
compatible with Native AOT publishing:

```csharp
services.AddRabbitMQMessageBusSubscribeIntegration<OrderMessage, OrderSubscriber>(configuration);
```

The subscriber is registered as a singleton and is resolved as `ISubscriberServiceBus<OrderMessage>`. Its constructor only
validates the options; the connection to the broker is opened by `SubscribeToMessageBusAsync`.

## Transport security

The publisher and the subscriber refuse a plain `amqp://` connection string to a host other than `localhost` or a
loopback address. Use `amqps://`, or set `AllowInsecureTransport` to `true` in `RabbitMQPublisherOptions` or
`RabbitMQSubscriberOptions` for a broker on a trusted network.

A delivery that cannot be deserialized, or whose validation returns `false` or throws, is rejected without requeue.
