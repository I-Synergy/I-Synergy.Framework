using System.Diagnostics.CodeAnalysis;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Abstractions.Messages.Base;
using ISynergy.Framework.MessageBus.Azure.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.Azure.Services.Queue;

/// <summary>
/// Message bus implementation on Azure Service Bus.
/// </summary>
/// <typeparam name="TQueueMessage">The type of the t queue message.</typeparam>
/// <typeparam name="TOption">The type of the t option.</typeparam>
internal class PublisherServiceBus<TQueueMessage, TOption> : IPublisherServiceBus<TQueueMessage>
    where TQueueMessage : class, IBaseMessage
    where TOption : class, IAzureQueueOption, new()
{
    private readonly TOption _option;
    private readonly Func<TQueueMessage, string> _serialize;
    private readonly TokenCredential? _credential;
    private readonly SemaphoreSlim _senderLock = new(1, 1);

    // One client and one sender per publisher instance. Both are thread-safe and costly to create per message; the
    // publisher is registered as a singleton, so the client lives for the application's lifetime, as the SDK recommends.
    private ServiceBusClient? _client;
    private ServiceBusSender? _sender;

    /// <summary>
    /// Constructor of service bus. Uses AOT-safe source-generated JSON serialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TQueueMessage"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>. Required for Native AOT publishing.
    /// </param>
    /// <param name="credential">
    /// Optional credential for identity-based authentication. When omitted, a credential is created
    /// from <see cref="IAzureQueueOption.ManagedIdentityClientId"/>.
    /// </param>
    public PublisherServiceBus(
        IOptions<TOption> options,
        JsonTypeInfo<TQueueMessage> jsonTypeInfo,
        TokenCredential? credential = null)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.QueueName);
        ValidateAuthenticationConfiguration();

        _serialize = message => JsonSerializer.Serialize(message, jsonTypeInfo);
        _credential = credential;
    }

    /// <summary>
    /// Constructor of service bus. Uses reflection-based JSON serialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="credential">
    /// Optional credential for identity-based authentication. When omitted, a credential is created
    /// from <see cref="IAzureQueueOption.ManagedIdentityClientId"/>.
    /// </param>
    /// <remarks>
    /// This overload uses the reflection-based <see cref="JsonSerializer"/> path and is not compatible with
    /// Native AOT publishing. Use the overload that accepts a <see cref="JsonTypeInfo{T}"/> for AOT scenarios.
    /// </remarks>
    [RequiresUnreferencedCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when trimming.")]
    [RequiresDynamicCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when publishing with Native AOT.")]
    public PublisherServiceBus(
        IOptions<TOption> options,
        ILogger<PublisherServiceBus<TQueueMessage, TOption>> logger,
        TokenCredential? credential = null)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.QueueName);
        ValidateAuthenticationConfiguration();

        _serialize = static message => JsonSerializer.Serialize(message);
        _credential = credential;
    }

    private void ValidateAuthenticationConfiguration()
    {
        if (!AzureServiceBusClientFactory.IsConfigured(_option))
        {
            throw new InvalidOperationException(
                "Azure Service Bus is not configured. Set FullyQualifiedNamespace for identity-based " +
                "authentication, or ConnectionString as a fallback.");
        }
    }

    /// <summary>
    /// Send message to queue.
    /// If sessionId is provided, the message is added to that session. Ordering within a session is only
    /// delivered to a session-enabled queue read by a session-aware receiver; the built-in subscriber does not
    /// use sessions, so it does not provide FIFO order.
    /// If sessionId is Guid.Empty, sessionId is not added and retrieval is random.
    /// </summary>
    /// <param name="queueMessage">The queue message.</param>
    /// <param name="sessionId">The session identifier.</param>
    /// <returns>Task.</returns>
    /// <exception cref="ArgumentException">Entity should be type of IQueueMessage{TModel} instead of {queueMessage.GetType().FullName}</exception>
    public virtual Task SendMessageAsync(TQueueMessage queueMessage, Guid sessionId)
    {
        if (queueMessage is null)
            throw new ArgumentException("Entity should be type of IQueueMessage<TModel>");

        return sendMessageAsync();

        async Task sendMessageAsync()
        {
            var sender = await GetSenderAsync().ConfigureAwait(false);

            var body = _serialize(queueMessage);

            var message = new ServiceBusMessage(Encoding.UTF8.GetBytes(body));

            //If a session id is provided, add message to session.
            if (sessionId != Guid.Empty)
                message.SessionId = sessionId.ToString();

            //If a ContentType is provided, add ContentType to session.
            if (!string.IsNullOrEmpty(queueMessage.ContentType))
                message.ContentType = queueMessage.ContentType;

            //If a Tag is provided, add label to session.
            if (!string.IsNullOrEmpty(queueMessage.Tag))
                message.Subject = queueMessage.Tag;

            await sender.SendMessageAsync(message);
        }
    }

    /// <summary>
    /// Returns the publisher's sender, creating it on first use.
    /// </summary>
    private async Task<ServiceBusSender> GetSenderAsync()
    {
        if (_sender is not null)
            return _sender;

        await _senderLock.WaitAsync().ConfigureAwait(false);
        try
        {
            _sender ??= CreateSender();
            return _sender;
        }
        finally
        {
            _senderLock.Release();
        }
    }

    /// <summary>
    /// Creates the sender for the queue, creating the client on first use. Internal and virtual so tests can replace it.
    /// </summary>
    internal virtual ServiceBusSender CreateSender()
    {
        _client ??= AzureServiceBusClientFactory.Create(_option, _credential);
        return _client.CreateSender(_option.QueueName);
    }
}
