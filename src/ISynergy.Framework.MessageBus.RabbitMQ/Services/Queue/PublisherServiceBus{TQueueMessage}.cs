using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Abstractions.Messages.Base;
using ISynergy.Framework.MessageBus.Abstractions.Options;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;

/// <summary>
/// Message bus publisher implementation on RabbitMQ.
/// </summary>
/// <typeparam name="TQueueMessage">The type of the queue message.</typeparam>
/// <typeparam name="TOption">The type of the option.</typeparam>
internal class PublisherServiceBus<TQueueMessage, TOption> : IPublisherServiceBus<TQueueMessage>, IAsyncDisposable
    where TQueueMessage : class, IBaseMessage
    where TOption : class, IQueueOption, new()
{
    private readonly TOption _option;
    private readonly ILogger _logger;
    private readonly Func<TQueueMessage, byte[]> _serialize;

    private IConnection? _connection;
    private IChannel? _channel;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    /// <summary>
    /// Initializes a new instance of <see cref="PublisherServiceBus{TQueueMessage, TOption}"/> using
    /// AOT-safe source-generated JSON serialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TQueueMessage"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>. Required for Native AOT publishing.
    /// </param>
    public PublisherServiceBus(
        IOptions<TOption> options,
        ILogger<PublisherServiceBus<TQueueMessage, TOption>> logger,
        JsonTypeInfo<TQueueMessage> jsonTypeInfo)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.ConnectionString);
        Argument.IsNotNullOrEmpty(_option.QueueName);

        EnsureSecureTransport(_option);

        _logger = logger;
        _serialize = message => JsonSerializer.SerializeToUtf8Bytes(message, jsonTypeInfo);
    }

    /// <summary>
    /// Initializes a new instance of <see cref="PublisherServiceBus{TQueueMessage, TOption}"/> using
    /// reflection-based JSON serialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <remarks>
    /// This overload uses the reflection-based <see cref="JsonSerializer"/> path and is not compatible with
    /// Native AOT publishing. Use the overload that accepts a <see cref="JsonTypeInfo{T}"/> for AOT scenarios.
    /// </remarks>
    [RequiresUnreferencedCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when trimming.")]
    [RequiresDynamicCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when publishing with Native AOT.")]
    public PublisherServiceBus(
        IOptions<TOption> options,
        ILogger<PublisherServiceBus<TQueueMessage, TOption>> logger)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.ConnectionString);
        Argument.IsNotNullOrEmpty(_option.QueueName);

        EnsureSecureTransport(_option);

        _logger = logger;
        _serialize = static message => JsonSerializer.SerializeToUtf8Bytes(message);
    }

    /// <summary>
    /// Refuses a plain <c>amqp://</c> connection string that points at a non-loopback host unless
    /// <see cref="RabbitMQPublisherOptions.AllowInsecureTransport"/> is set. <c>amqps://</c> is always accepted.
    /// The connection string is never included in the exception message, because it can carry a password.
    /// </summary>
    /// <param name="option">The publisher options to check.</param>
    /// <exception cref="ArgumentException">The connection string uses plain AMQP to a non-loopback host without opt-in.</exception>
    internal static void EnsureSecureTransport(TOption option)
    {
        var allowInsecure = option is RabbitMQPublisherOptions publisherOptions && publisherOptions.AllowInsecureTransport;
        if (allowInsecure)
            return;

        // An unparsable connection string is left to the RabbitMQ client, so this check does not change its error reporting.
        if (!Uri.TryCreate(option.ConnectionString, UriKind.Absolute, out var uri))
            return;

        if (!string.Equals(uri.Scheme, "amqp", StringComparison.OrdinalIgnoreCase))
            return;

        if (IsLoopbackHost(uri.Host))
            return;

        throw new ArgumentException(
            "The RabbitMQ connection string uses plain amqp:// to a non-loopback host, which sends credentials and messages unencrypted. " +
            "Use amqps:// or set RabbitMQPublisherOptions.AllowInsecureTransport to true to opt in.",
            nameof(option));
    }

    private static bool IsLoopbackHost(string host)
    {
        var trimmed = host.Trim('[', ']');
        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
            return true;

        return System.Net.IPAddress.TryParse(trimmed, out var address) && System.Net.IPAddress.IsLoopback(address);
    }

    private async Task EnsureConnectionAsync()
    {
        if (_channel is not null) return;

        await _semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_channel is not null) return;

            var exchangeName = _option is RabbitMQPublisherOptions publisherOptions
                ? publisherOptions.ExchangeName
                : string.Empty;

            var exchangeType = _option is RabbitMQPublisherOptions opts
                ? opts.ExchangeType
                : global::RabbitMQ.Client.ExchangeType.Direct;

            var factory = new ConnectionFactory { Uri = new Uri(_option.ConnectionString) };
            _connection = await factory.CreateConnectionAsync().ConfigureAwait(false);
            // Publisher confirms make a publish wait for the broker, so a rejected or returned message surfaces as an exception.
            _channel = await _connection.CreateChannelAsync(new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true)).ConfigureAwait(false);

            if (!string.IsNullOrEmpty(exchangeName))
                await _channel.ExchangeDeclareAsync(exchangeName, exchangeType, durable: true).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// Sends a message to the RabbitMQ queue.
    /// </summary>
    /// <param name="queueMessage">The queue message.</param>
    /// <param name="sessionId">Used as CorrelationId when not <see cref="Guid.Empty"/>.</param>
    /// <returns>Task.</returns>
    public virtual async Task SendMessageAsync(TQueueMessage queueMessage, Guid sessionId)
    {
        Argument.IsNotNull(queueMessage);

        await EnsureConnectionAsync().ConfigureAwait(false);

        var exchangeName = _option is RabbitMQPublisherOptions publisherOptions
            ? publisherOptions.ExchangeName
            : string.Empty;

        var body = _serialize(queueMessage);

        var props = new BasicProperties
        {
            ContentType = queueMessage.ContentType,
            Persistent = true
        };

        if (!string.IsNullOrEmpty(queueMessage.Tag))
            props.Type = queueMessage.Tag;

        if (sessionId != Guid.Empty)
            props.CorrelationId = sessionId.ToString();

        await PublishAsync(_channel!, exchangeName, _option.QueueName, props, body, _option.QueueName, _logger).ConfigureAwait(false);

        _logger.LogInformation("Published message to queue {QueueName}", _option.QueueName);
    }

    /// <summary>
    /// Publishes one message on <paramref name="channel"/>. Internal so the publish arguments can be tested without a broker.
    /// </summary>
    /// <remarks>
    /// The message is published mandatory: when no queue matches the routing key the broker returns it, and the publish
    /// fails with a <see cref="PublishException"/> whose <see cref="PublishException.IsReturn"/> is <see langword="true"/>.
    /// </remarks>
    /// <exception cref="PublishException">The broker returned the message as unroutable, or did not confirm it.</exception>
    internal static async Task PublishAsync(
        IChannel channel,
        string exchangeName,
        string routingKey,
        BasicProperties props,
        ReadOnlyMemory<byte> body,
        string queueName,
        ILogger logger)
    {
        try
        {
            await channel.BasicPublishAsync(
                exchange: exchangeName,
                routingKey: routingKey,
                mandatory: true,
                basicProperties: props,
                body: body).ConfigureAwait(false);
        }
        catch (PublishException ex) when (ex.IsReturn)
        {
            logger.LogError("Message to queue {QueueName} was returned by the broker as unroutable. The queue may not exist.", queueName);
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync().ConfigureAwait(false);

        if (_connection is not null)
            await _connection.DisposeAsync().ConfigureAwait(false);

        _semaphore.Dispose();
    }
}
