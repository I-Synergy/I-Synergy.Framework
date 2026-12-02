using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.MessageBus.Abstractions.Messages.Base;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using ISynergy.Framework.MessageBus.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.Azure.Extensions;

/// <summary>
/// Service collection extensions for azure messagebus.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds azure messagebus publish integration using AOT-safe source-generated JSON serialization.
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
    public static IServiceCollection AddAzureMessageBusPublishIntegration<TQueuePublishMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        JsonTypeInfo<TQueuePublishMessage> jsonTypeInfo,
        string prefix = "")
        where TQueuePublishMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<AzurePublisherOptions>(configuration.GetSection($"{prefix}{nameof(AzurePublisherOptions)}"), BindOptions);
        services.AddPublishingQueueMessageBus<TQueuePublishMessage, PublisherServiceBus<TQueuePublishMessage, AzurePublisherOptions>>(
            sp => new PublisherServiceBus<TQueuePublishMessage, AzurePublisherOptions>(
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AzurePublisherOptions>>(),
                jsonTypeInfo));
        return services;
    }

    /// <summary>
    /// Adds azure messagebus publish integration using reflection-based JSON serialization.
    /// </summary>
    /// <typeparam name="TQueuePublishMessage">The type of the queue publish message.</typeparam>
    /// <param name="services">The service collection.</param>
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
    public static IServiceCollection AddAzureMessageBusPublishIntegration<TQueuePublishMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        string prefix = "")
        where TQueuePublishMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<AzurePublisherOptions>(configuration.GetSection($"{prefix}{nameof(AzurePublisherOptions)}"), BindOptions);
        services.AddPublishingQueueMessageBus<TQueuePublishMessage, PublisherServiceBus<TQueuePublishMessage, AzurePublisherOptions>>();
        return services;
    }

    /// <summary>
    /// Adds azure messagebus subscribe integration using AOT-safe source-generated JSON deserialization.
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
    public static IServiceCollection AddAzureMessageBusSubscribeIntegration<TQueueSubscribeMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        JsonTypeInfo<TQueueSubscribeMessage> jsonTypeInfo,
        string prefix = "")
        where TQueueSubscribeMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<AzureSubscriberOptions>(configuration.GetSection($"{prefix}{nameof(AzureSubscriberOptions)}"), BindOptions);
        services.AddSubscribingQueueMessageBus<TQueueSubscribeMessage, SubscriberServiceBus<TQueueSubscribeMessage, AzureSubscriberOptions>>();
        return services;
    }

    /// <summary>
    /// Adds azure messagebus subscribe integration using reflection-based JSON deserialization.
    /// </summary>
    /// <typeparam name="TQueueSubscribeMessage">The type of the queue subscribe message.</typeparam>
    /// <param name="services">The service collection.</param>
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
    public static IServiceCollection AddAzureMessageBusSubscribeIntegration<TQueueSubscribeMessage>(
        this IServiceCollection services,
        IConfiguration configuration,
        string prefix = "")
        where TQueueSubscribeMessage : class, IBaseMessage
    {
        services.AddOptions();
        services.ConfigureFromSection<AzureSubscriberOptions>(configuration.GetSection($"{prefix}{nameof(AzureSubscriberOptions)}"), BindOptions);
        services.AddSubscribingQueueMessageBus<TQueueSubscribeMessage, SubscriberServiceBus<TQueueSubscribeMessage, AzureSubscriberOptions>>();
        return services;
    }

    private static void BindOptions(AzurePublisherOptions o, IConfiguration s)
    {
        o.ConnectionString = s.GetString(nameof(AzurePublisherOptions.ConnectionString), o.ConnectionString);
        o.QueueName = s.GetString(nameof(AzurePublisherOptions.QueueName), o.QueueName);
        o.FullyQualifiedNamespace = s.GetNullableString(nameof(AzurePublisherOptions.FullyQualifiedNamespace), o.FullyQualifiedNamespace);
        o.ManagedIdentityClientId = s.GetNullableString(nameof(AzurePublisherOptions.ManagedIdentityClientId), o.ManagedIdentityClientId);
    }

    private static void BindOptions(AzureSubscriberOptions o, IConfiguration s)
    {
        o.ConnectionString = s.GetString(nameof(AzureSubscriberOptions.ConnectionString), o.ConnectionString);
        o.QueueName = s.GetString(nameof(AzureSubscriberOptions.QueueName), o.QueueName);
        o.FullyQualifiedNamespace = s.GetNullableString(nameof(AzureSubscriberOptions.FullyQualifiedNamespace), o.FullyQualifiedNamespace);
        o.ManagedIdentityClientId = s.GetNullableString(nameof(AzureSubscriberOptions.ManagedIdentityClientId), o.ManagedIdentityClientId);
    }
}
