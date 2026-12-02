using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.MessageBus.Abstractions.Messages.Base;
using ISynergy.Framework.MessageBus.Extensions;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Extensions;

/// <summary>
/// Service collection extensions for RabbitMQ message bus.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds RabbitMQ message bus publish integration using AOT-safe source-generated JSON serialization.
    /// </summary>
    /// <typeparam name="TQueuePublishMessage">The type of the queue publish message.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TQueuePublishMessage"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.
    /// Required for Native AOT publishing.
    /// </param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddRabbitMQMessageBusPublishIntegration<TQueuePublishMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        JsonTypeInfo<TQueuePublishMessage> jsonTypeInfo,
        string prefix = "")
        where TQueuePublishMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<RabbitMQPublisherOptions>(configuration.GetSection($"{prefix}{nameof(RabbitMQPublisherOptions)}"), BindOptions);
        services.AddPublishingQueueMessageBus<TQueuePublishMessage, PublisherServiceBus<TQueuePublishMessage, RabbitMQPublisherOptions>>(
            sp => new PublisherServiceBus<TQueuePublishMessage, RabbitMQPublisherOptions>(
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RabbitMQPublisherOptions>>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PublisherServiceBus<TQueuePublishMessage, RabbitMQPublisherOptions>>>(),
                jsonTypeInfo));
        return services;
    }

    /// <summary>
    /// Adds RabbitMQ message bus publish integration using reflection-based JSON serialization.
    /// </summary>
    /// <typeparam name="TQueuePublishMessage">The type of the queue publish message.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// This overload uses the reflection-based <see cref="System.Text.Json.JsonSerializer"/> path and is not
    /// compatible with Native AOT publishing. Use the overload that accepts a <see cref="JsonTypeInfo{T}"/>
    /// for AOT scenarios.
    /// </remarks>
    [RequiresUnreferencedCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when trimming.")]
    [RequiresDynamicCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when publishing with Native AOT.")]
    public static IServiceCollection AddRabbitMQMessageBusPublishIntegration<TQueuePublishMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        string prefix = "")
        where TQueuePublishMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<RabbitMQPublisherOptions>(configuration.GetSection($"{prefix}{nameof(RabbitMQPublisherOptions)}"), BindOptions);
        services.AddPublishingQueueMessageBus<TQueuePublishMessage, PublisherServiceBus<TQueuePublishMessage, RabbitMQPublisherOptions>>();
        return services;
    }

    /// <summary>
    /// Adds RabbitMQ message bus subscribe integration using AOT-safe source-generated JSON deserialization.
    /// </summary>
    /// <typeparam name="TQueueSubscribeMessage">The type of the queue subscribe message.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TQueueSubscribeMessage"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.
    /// Required for Native AOT publishing.
    /// </param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddRabbitMQMessageBusSubscribeIntegration<TQueueSubscribeMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        JsonTypeInfo<TQueueSubscribeMessage> jsonTypeInfo,
        string prefix = "")
        where TQueueSubscribeMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<RabbitMQSubscriberOptions>(configuration.GetSection($"{prefix}{nameof(RabbitMQSubscriberOptions)}"), BindOptions);
        services.AddSubscribingQueueMessageBus<TQueueSubscribeMessage, SubscriberServiceBus<TQueueSubscribeMessage, RabbitMQSubscriberOptions>>();
        return services;
    }

    /// <summary>
    /// Adds RabbitMQ message bus subscribe integration using reflection-based JSON deserialization.
    /// </summary>
    /// <typeparam name="TQueueSubscribeMessage">The type of the queue subscribe message.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// This overload uses the reflection-based <see cref="System.Text.Json.JsonSerializer"/> path and is not
    /// compatible with Native AOT publishing. Use the overload that accepts a <see cref="JsonTypeInfo{T}"/>
    /// for AOT scenarios.
    /// </remarks>
    [RequiresUnreferencedCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when trimming.")]
    [RequiresDynamicCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when publishing with Native AOT.")]
    public static IServiceCollection AddRabbitMQMessageBusSubscribeIntegration<TQueueSubscribeMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        string prefix = "")
        where TQueueSubscribeMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<RabbitMQSubscriberOptions>(configuration.GetSection($"{prefix}{nameof(RabbitMQSubscriberOptions)}"), BindOptions);
        services.AddSubscribingQueueMessageBus<TQueueSubscribeMessage, SubscriberServiceBus<TQueueSubscribeMessage, RabbitMQSubscriberOptions>>();
        return services;
    }

    private static void BindOptions(RabbitMQPublisherOptions o, IConfiguration s)
    {
        o.ConnectionString = s.GetString(nameof(RabbitMQPublisherOptions.ConnectionString), o.ConnectionString);
        o.QueueName = s.GetString(nameof(RabbitMQPublisherOptions.QueueName), o.QueueName);
        o.ExchangeName = s.GetString(nameof(RabbitMQPublisherOptions.ExchangeName), o.ExchangeName);
        o.ExchangeType = s.GetString(nameof(RabbitMQPublisherOptions.ExchangeType), o.ExchangeType);
    }

    private static void BindOptions(RabbitMQSubscriberOptions o, IConfiguration s)
    {
        o.ConnectionString = s.GetString(nameof(RabbitMQSubscriberOptions.ConnectionString), o.ConnectionString);
        o.QueueName = s.GetString(nameof(RabbitMQSubscriberOptions.QueueName), o.QueueName);
        o.ExchangeName = s.GetString(nameof(RabbitMQSubscriberOptions.ExchangeName), o.ExchangeName);
        o.ExchangeType = s.GetString(nameof(RabbitMQSubscriberOptions.ExchangeType), o.ExchangeType);
    }
}
