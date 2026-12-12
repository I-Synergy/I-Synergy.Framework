#region message-bus.usings
using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Azure.Extensions;
using ISynergy.Framework.MessageBus.RabbitMQ.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.MessageBus.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-message-bus/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class MessageBusExamples
{
    public static void RegisterAzure(IServiceCollection services, IConfiguration configuration)
    {
#region message-bus.azure-registration
        services.AddAzureMessageBusPublishIntegration<OrderPlacedMessage>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
        services.AddAzureMessageBusSubscribeIntegration<OrderPlacedMessage, OrderPlacedAzureSubscriber>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
#endregion
    }

    public static void RegisterRabbitMQ(IServiceCollection services, IConfiguration configuration)
    {
#region message-bus.rabbitmq-registration
        services.AddRabbitMQMessageBusPublishIntegration<OrderPlacedMessage>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
        services.AddRabbitMQMessageBusSubscribeIntegration<OrderPlacedMessage, OrderPlacedRabbitMqSubscriber>(configuration, OrderMessageJsonContext.Default.OrderPlacedMessage);
#endregion
    }

    public static async Task PublishAsync(IPublisherServiceBus<OrderPlacedMessage> publisher, Guid orderId, decimal amount)
    {
#region message-bus.publish
        await publisher.SendMessageAsync(new OrderPlacedMessage { OrderId = orderId, Amount = amount }, Guid.Empty);
#endregion
    }

    public static async Task StartAsync(ISubscriberServiceBus<OrderPlacedMessage> subscriber, CancellationToken cancellationToken)
    {
#region message-bus.start
        await subscriber.SubscribeToMessageBusAsync(cancellationToken);
#endregion
    }

    public static async Task StopAsync(ISubscriberServiceBus<OrderPlacedMessage> subscriber, CancellationToken cancellationToken)
    {
#region message-bus.stop
        await subscriber.UnSubscribeFromMessageBusAsync(cancellationToken);
#endregion
    }
}
