---
name: isynergy-framework-message-bus
description: "I-Synergy Framework: Use when a project publishes or consumes queue messages with ISynergy.Framework.MessageBus through the Azure Service Bus provider (ISynergy.Framework.MessageBus.Azure) or the RabbitMQ provider (ISynergy.Framework.MessageBus.RabbitMQ). Typical requests - register a publisher or subscriber, IPublisherServiceBus, ISubscriberServiceBus, SubscriberServiceBus, AddAzureMessageBusPublishIntegration, AddAzureMessageBusSubscribeIntegration, AddRabbitMQMessageBusPublishIntegration, AddRabbitMQMessageBusSubscribeIntegration, queue configuration keys, acknowledgement and dead-lettering, duplicate or lost messages, message ordering, sessions."
---

# Message bus

## Packages

- `ISynergy.Framework.MessageBus`: abstractions (`IPublisherServiceBus<T>`, `ISubscriberServiceBus<T>`, `IBaseMessage`, `IQueueMessage<T>`, `QueueMessageActions`) and the generic registration helpers. It registers nothing by itself.
- `ISynergy.Framework.MessageBus.Azure`: Azure Service Bus queues. `AzurePublisherOptions`, `AzureSubscriberOptions`, and the abstract `SubscriberServiceBus<TEntity, TOption>`.
- `ISynergy.Framework.MessageBus.RabbitMQ`: RabbitMQ queues, optionally through an exchange. `RabbitMQPublisherOptions`, `RabbitMQSubscriberOptions`, and the same abstract subscriber base.

Install the abstractions and one provider. Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below. Breaking changes in the CHANGELOG `Unreleased` section that affect these packages:

- `AddAzureMessageBusSubscribeIntegration<TMessage>` and `AddRabbitMQMessageBusSubscribeIntegration<TMessage>` are replaced by the `<TMessage, TImplementation>` overloads. `TImplementation` is a concrete subclass of the subscriber base.
- `SubscriberServiceBus<TEntity, TOption>`, `AzureSubscriberOptions`, `AzureQueueOptionBase`, `IAzureQueueOption` and `RabbitMQSubscriberOptions` are public.
- The RabbitMQ subscriber refuses plain `amqp://` to a non-loopback host unless `AllowInsecureTransport` is set, like the publisher.
- The subscriber implementation is registered once. `ISubscriberServiceBus<T>` and `IPublisherServiceBus<T>` forward to it.

## Message type

A message implements `IBaseMessage` (`Tag` and `ContentType`) and is serialized through a `JsonSerializerContext`. The publisher and the subscriber take the `JsonTypeInfo<T>` of that context:

<!-- example: message-bus.message -->
```csharp
/// <summary>The message published when an order is placed.</summary>
public sealed class OrderPlacedMessage : IBaseMessage
{
    /// <inheritdoc />
    public string Tag { get; set; } = "OrderPlaced";

    /// <inheritdoc />
    public string ContentType { get; set; } = "application/json";

    /// <summary>Gets or sets the order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Gets or sets the order amount.</summary>
    public decimal Amount { get; set; }
}
```

<!-- example: message-bus.json-context -->
```csharp
/// <summary>Source-generated JSON metadata for the queue messages.</summary>
[JsonSerializable(typeof(OrderPlacedMessage))]
public sealed partial class OrderMessageJsonContext : JsonSerializerContext
{
}
```

`Tag` becomes the Azure `Subject` and the RabbitMQ `Type` property. `ContentType` becomes the message content type.

## Register

Usings for the snippets below:

<!-- example: message-bus.usings -->
```csharp
using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Azure.Extensions;
using ISynergy.Framework.MessageBus.RabbitMQ.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
```

Azure reads the `AzurePublisherOptions` and `AzureSubscriberOptions` sections. Each section takes `QueueName`, `FullyQualifiedNamespace` (identity, preferred), `ConnectionString` (fallback) and `ManagedIdentityClientId`. With no namespace and no connection string, the constructor throws `InvalidOperationException`. Identity uses the managed identity when `ManagedIdentityClientId` is set, otherwise `DefaultAzureCredential`, which is not trim-safe.

```json
{
  "AzurePublisherOptions": {
    "FullyQualifiedNamespace": "<namespace>.servicebus.windows.net",
    "QueueName": "orders"
  },
  "AzureSubscriberOptions": {
    "FullyQualifiedNamespace": "<namespace>.servicebus.windows.net",
    "QueueName": "orders"
  }
}
```

<!-- example: message-bus.azure-registration -->
```csharp
services.AddAzureMessageBusPublishIntegration<OrderPlacedMessage>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
services.AddAzureMessageBusSubscribeIntegration<OrderPlacedMessage, OrderPlacedAzureSubscriber>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
```

RabbitMQ reads the `RabbitMQPublisherOptions` and `RabbitMQSubscriberOptions` sections: `ConnectionString` (an `amqp://` URI, required), `QueueName` (required), and the optional `ExchangeName` and `ExchangeType` (default `direct`). The queue is declared durable; with an exchange it is bound with the queue name as routing key. The publisher and the subscriber refuse a plain `amqp://` URI to a host other than `localhost` or a loopback address with `ArgumentException`, because credentials and messages would travel unencrypted. Use `amqps://`, or set `AllowInsecureTransport` to `true` (a breaking change: earlier versions accepted any scheme) to opt in on a trusted network. The exception never includes the connection string. Both options classes have their own `AllowInsecureTransport`. The check runs in the constructor.

```json
{
  "RabbitMQPublisherOptions": {
    "ConnectionString": "amqp://<user>:<password>@localhost:5672/",
    "QueueName": "orders"
  },
  "RabbitMQSubscriberOptions": {
    "ConnectionString": "amqp://<user>:<password>@localhost:5672/",
    "QueueName": "orders"
  }
}
```

<!-- example: message-bus.rabbitmq-registration -->
```csharp
services.AddRabbitMQMessageBusPublishIntegration<OrderPlacedMessage>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
services.AddRabbitMQMessageBusSubscribeIntegration<OrderPlacedMessage, OrderPlacedRabbitMqSubscriber>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
```

Publishers are singletons. Subscribers are singletons unless the `isScoped` overloads of `AddSubscribingQueueMessageBus` are used; the provider overloads use singletons. A subscriber is not started by the registration. Nothing in the library starts it, so call `SubscribeToMessageBusAsync` at startup. Registering a second provider for the same message type is ignored silently (`TryAdd`), so register one provider per message type.

## Publish

Publish through `IPublisherServiceBus<TMessage>`. The second argument is a session identifier. Azure uses it as the session id; RabbitMQ uses it as the correlation id. `Guid.Empty` sends no session. The method has no cancellation token.

<!-- example: message-bus.publish -->
```csharp
await publisher.SendMessageAsync(new OrderPlacedMessage { OrderId = orderId, Amount = amount }, Guid.Empty);
```

## Subscribe

Derive from the subscriber base for the provider, implement `ValidateMessage` and `ProcessDataAsync`, and register the concrete class. `ProcessDataAsync` returns `true` to acknowledge the message and `false` to reject it.

Azure subscriber:

<!-- example: message-bus.azure-subscriber -->
```csharp
/// <summary>Receives OrderPlaced messages from Azure Service Bus.</summary>
public sealed class OrderPlacedAzureSubscriber : SubscriberServiceBus<OrderPlacedMessage, AzureSubscriberOptions>
{
    /// <summary>Initializes a new instance of the subscriber.</summary>
    public OrderPlacedAzureSubscriber(
        IOptions<AzureSubscriberOptions> options,
        ILogger<OrderPlacedAzureSubscriber> logger,
        JsonTypeInfo<OrderPlacedMessage> jsonTypeInfo,
        TokenCredential? credential = null)
        : base(options, logger, jsonTypeInfo, credential)
    {
    }

    /// <inheritdoc />
    public override bool ValidateMessage(OrderPlacedMessage message) => message.OrderId != Guid.Empty;

    /// <inheritdoc />
    /// <remarks>Return true to complete the message, false to dead-letter it.</remarks>
    public override Task<bool> ProcessDataAsync(OrderPlacedMessage queueMessage) => Task.FromResult(queueMessage.Amount > 0m);
}
```

RabbitMQ subscriber:

<!-- example: message-bus.rabbitmq-subscriber -->
```csharp
/// <summary>Receives OrderPlaced messages from RabbitMQ.</summary>
public sealed class OrderPlacedRabbitMqSubscriber : SubscriberServiceBus<OrderPlacedMessage, RabbitMQSubscriberOptions>
{
    /// <summary>Initializes a new instance of the subscriber.</summary>
    public OrderPlacedRabbitMqSubscriber(
        IOptions<RabbitMQSubscriberOptions> options,
        ILogger<OrderPlacedRabbitMqSubscriber> logger,
        JsonTypeInfo<OrderPlacedMessage> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }

    /// <inheritdoc />
    public override bool ValidateMessage(OrderPlacedMessage message) => message.OrderId != Guid.Empty;

    /// <inheritdoc />
    /// <remarks>Return true to acknowledge the message. False requeues it once; a second failure rejects it without requeue.</remarks>
    public override Task<bool> ProcessDataAsync(OrderPlacedMessage queueMessage) => Task.FromResult(queueMessage.Amount > 0m);
}
```

Start and stop the subscriber from the host's lifecycle:

<!-- example: message-bus.start -->
```csharp
await subscriber.SubscribeToMessageBusAsync(cancellationToken);
```

<!-- example: message-bus.stop -->
```csharp
await subscriber.UnSubscribeFromMessageBusAsync(cancellationToken);
```

## Acknowledgement and failures

| Case | Azure | RabbitMQ |
|---|---|---|
| `ProcessDataAsync` returns `true` | Completed | Acknowledged |
| `ProcessDataAsync` returns `false` | Dead-lettered | Requeued once; rejected without requeue if it fails again |
| `ProcessDataAsync` throws | Abandoned by the processor; redelivered until the queue's maximum delivery count, then dead-lettered by the broker. The processor keeps running | Requeued once; rejected without requeue if it fails again |
| `ValidateMessage` returns `false` or throws, or the body is `null` | Dead-lettered with reason `ValidationFailed` | Rejected without requeue at once |
| The body cannot be deserialized (invalid JSON, or the message type throws) | Dead-lettered with reason `DeserializationFailed` | Rejected without requeue at once |

Delivery is at least once. A message can be processed twice after a redelivery or a lost acknowledgement, so make processing idempotent. Neither publisher sets a message id, so the broker cannot detect duplicates.

## Behavior that surprises

- **RabbitMQ failures are retried once.** A message whose processing fails is requeued once. If it fails again after the redelivery, it is rejected without requeue and discarded, unless the broker applies a dead-letter policy to the queue. A transient outage that lasts longer than one redelivery therefore loses the message. Add a dead-letter policy on the broker (`rabbitmqctl set_policy`); the subscriber does not declare a dead-letter argument, so existing queues keep working.
- **RabbitMQ publishes are mandatory and confirmed.** A message that no queue receives is returned by the broker, and the publish throws `PublishException` with `IsReturn` set. The publisher logs an error first. The publisher does not declare the queue, so the queue must already exist.
- **Azure processor errors do not stop the subscription.** The error handler logs the error and the processor keeps receiving. A subscriber that is subscribed again stops the previous processor first.
- **Azure publishers reuse one client.** Each Azure publisher creates its `ServiceBusClient` and sender once, on first use. Publishers are singletons, so the client lives as long as the application.
- **Ordering is not guaranteed on Azure.** A session id puts a message in a session, but the order inside a session is only kept on a session-enabled queue read by a session-aware receiver. The built-in subscriber does not use sessions and processes two messages at a time. Do not rely on order.
- **No tenant in the message.** Neither `IBaseMessage` nor the provider envelope carries a tenant. Put the tenant id in the payload, and validate it in the handler before you set the tenant context for a tenant-filtered store.
- **Singleton subscribers.** The default registration is a singleton. A subscriber that depends on scoped services (such as a DbContext) must create a scope per message, or be registered with the scoped overload.
- **Serialization.** Use a `JsonSerializerContext` for every message type. The reflection overloads are not trim or Native AOT safe.

## Checklist

- One provider per message type, with the subscriber started on application startup.
- Each handler is idempotent and returns `false` only for failures that retrying cannot fix.
- RabbitMQ queues have a dead-letter policy on the broker, and publishers verify delivery by other means if loss matters.
- Azure queues are not session-enabled unless the subscriber supports sessions; do not depend on order.
- Tenant ids travel in the payload.
