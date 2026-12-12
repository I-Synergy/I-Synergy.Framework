using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.MessageBus.Abstractions.Messages.Base;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using ISynergy.Framework.MessageBus.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    /// <typeparam name="TMessage">The type of the message received from the queue.</typeparam>
    /// <typeparam name="TImplementation">
    /// The concrete subscriber. It derives from <see cref="SubscriberServiceBus{TEntity, TOption}"/> with
    /// <typeparamref name="TMessage"/> and <see cref="AzureSubscriberOptions"/>, and it must not be abstract.
    /// </typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TMessage"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.
    /// Registered as a singleton so that the constructor of <typeparamref name="TImplementation"/> can take it.
    /// Required for Native AOT publishing.
    /// </param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The subscriber is registered as a singleton, both as <typeparamref name="TImplementation"/> and as
    /// <c>ISubscriberServiceBus&lt;TMessage&gt;</c>. The constructor of <typeparamref name="TImplementation"/> must accept
    /// <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TMessage"/> and pass it to the base constructor, for example
    /// <c>: base(options, logger, jsonTypeInfo)</c>.
    /// </remarks>
    /// <exception cref="ArgumentException"><typeparamref name="TImplementation"/> is abstract.</exception>
    public static IServiceCollection AddAzureMessageBusSubscribeIntegration<TMessage, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(
        this IServiceCollection services,
        IConfiguration configuration,
        JsonTypeInfo<TMessage> jsonTypeInfo,
        string prefix = "")
        where TMessage : class, IBaseMessage
        where TImplementation : SubscriberServiceBus<TMessage, AzureSubscriberOptions>
    {
        ValidateSubscriberImplementation<TImplementation>();

        services.AddOptions();
        services.ConfigureFromSection<AzureSubscriberOptions>(configuration.GetSection($"{prefix}{nameof(AzureSubscriberOptions)}"), BindOptions);
        services.TryAddSingleton(jsonTypeInfo);
        services.AddSubscribingQueueMessageBus<TMessage, TImplementation>();
        return services;
    }

    /// <summary>
    /// Adds azure messagebus subscribe integration using reflection-based JSON deserialization.
    /// </summary>
    /// <typeparam name="TMessage">The type of the message received from the queue.</typeparam>
    /// <typeparam name="TImplementation">
    /// The concrete subscriber. It derives from <see cref="SubscriberServiceBus{TEntity, TOption}"/> with
    /// <typeparamref name="TMessage"/> and <see cref="AzureSubscriberOptions"/>, and it must not be abstract.
    /// </typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The subscriber is registered as a singleton, both as <typeparamref name="TImplementation"/> and as
    /// <c>ISubscriberServiceBus&lt;TMessage&gt;</c>. The constructor of <typeparamref name="TImplementation"/> uses the
    /// reflection-based base constructor, which takes the options and the logger only.
    /// This overload uses the reflection-based <see cref="System.Text.Json.JsonSerializer"/> path and is not
    /// compatible with Native AOT publishing. Use the overload that accepts a <see cref="JsonTypeInfo{T}"/>
    /// for AOT scenarios.
    /// </remarks>
    /// <exception cref="ArgumentException"><typeparamref name="TImplementation"/> is abstract.</exception>
    [RequiresUnreferencedCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when trimming.")]
    [RequiresDynamicCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when publishing with Native AOT.")]
    public static IServiceCollection AddAzureMessageBusSubscribeIntegration<TMessage, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(
        this IServiceCollection services,
        IConfiguration configuration,
        string prefix = "")
        where TMessage : class, IBaseMessage
        where TImplementation : SubscriberServiceBus<TMessage, AzureSubscriberOptions>
    {
        ValidateSubscriberImplementation<TImplementation>();

        services.AddOptions();
        services.ConfigureFromSection<AzureSubscriberOptions>(configuration.GetSection($"{prefix}{nameof(AzureSubscriberOptions)}"), BindOptions);
        services.AddSubscribingQueueMessageBus<TMessage, TImplementation>();
        return services;
    }

    private static void ValidateSubscriberImplementation<TImplementation>()
    {
        if (typeof(TImplementation).IsAbstract)
            throw new ArgumentException(
                $"{typeof(TImplementation).Name} is abstract. Register a concrete subscriber that derives from SubscriberServiceBus.");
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
