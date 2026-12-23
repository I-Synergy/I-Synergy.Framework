using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Core.Serializers;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Abstractions.Options;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;

/// <summary>
/// Message bus subscriber implementation on RabbitMQ.
/// </summary>
/// <typeparam name="TEntity">The type of the entity.</typeparam>
/// <typeparam name="TOption">The type of the option.</typeparam>
/// <remarks>
/// Derive from this class, implement <see cref="ProcessDataAsync(TEntity)"/> and <see cref="ValidateMessage(TEntity)"/>,
/// and register the derived type with <c>AddRabbitMQMessageBusSubscribeIntegration</c>. The constructors only validate
/// the options; the connection to RabbitMQ is opened by <see cref="SubscribeToMessageBusAsync(CancellationToken)"/>.
/// </remarks>
public abstract class SubscriberServiceBus<TEntity, TOption> : ISubscriberServiceBus<TEntity>, IAsyncDisposable
    where TOption : class, IQueueOption, new()
{
    /// <summary>
    /// The queue option.
    /// </summary>
    protected readonly TOption _option;

    /// <summary>
    /// The logger.
    /// </summary>
    protected readonly ILogger _logger;

    /// <summary>
    /// The JSON type info used for AOT-safe deserialization.
    /// </summary>
    protected readonly JsonTypeInfo<TEntity>? _jsonTypeInfo;

    private readonly Func<byte[], TEntity?> _deserialize;

    private IConnection? _connection;
    private IChannel? _channel;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of <see cref="SubscriberServiceBus{TEntity, TOption}"/> using
    /// AOT-safe source-generated JSON deserialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TEntity"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>. Required for Native AOT publishing.
    /// </param>
    protected SubscriberServiceBus(
        IOptions<TOption> options,
        ILogger<SubscriberServiceBus<TEntity, TOption>> logger,
        JsonTypeInfo<TEntity> jsonTypeInfo)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.ConnectionString);
        Argument.IsNotNullOrEmpty(_option.QueueName);
        EnsureSecureTransport(_option);

        _logger = logger;
        _jsonTypeInfo = jsonTypeInfo;
        _deserialize = body => JsonSerializer.Deserialize(body, jsonTypeInfo);
    }

    /// <summary>
    /// Initializes a new instance of <see cref="SubscriberServiceBus{TEntity, TOption}"/> using
    /// reflection-based JSON deserialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <remarks>
    /// This overload uses the reflection-based <see cref="JsonSerializer"/> path and is not compatible with
    /// Native AOT publishing. Use the overload that accepts a <see cref="JsonTypeInfo{T}"/> for AOT scenarios.
    /// </remarks>
    [RequiresUnreferencedCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when trimming.")]
    [RequiresDynamicCode("Uses reflection-based System.Text.Json serialization; use the overload that accepts a JsonTypeInfo<T> when publishing with Native AOT.")]
    protected SubscriberServiceBus(
        IOptions<TOption> options,
        ILogger<SubscriberServiceBus<TEntity, TOption>> logger)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.ConnectionString);
        Argument.IsNotNullOrEmpty(_option.QueueName);
        EnsureSecureTransport(_option);

        _logger = logger;

        var jsonOptions = DefaultJsonSerializers.CreateWeb();
        _deserialize = body => JsonSerializer.Deserialize<TEntity>(body, jsonOptions);
    }

    private static void EnsureSecureTransport(TOption option) =>
        RabbitMQTransportSecurity.EnsureSecureTransport(
            option.ConnectionString,
            option is RabbitMQSubscriberOptions subscriberOptions && subscriberOptions.AllowInsecureTransport,
            nameof(RabbitMQSubscriberOptions),
            nameof(option));

    /// <inheritdoc />
    public abstract Task<bool> ProcessDataAsync(TEntity queueMessage);

    /// <inheritdoc />
    public abstract bool ValidateMessage(TEntity message);

    /// <inheritdoc />
    public virtual async Task SubscribeToMessageBusAsync(CancellationToken cancellationToken = default)
    {
        var exchangeName = _option is RabbitMQSubscriberOptions subscriberOptions
            ? subscriberOptions.ExchangeName
            : string.Empty;

        var exchangeType = _option is RabbitMQSubscriberOptions subscriberOpts
            ? subscriberOpts.ExchangeType
            : global::RabbitMQ.Client.ExchangeType.Direct;

        var factory = new ConnectionFactory { Uri = new Uri(_option.ConnectionString) };

        _connection = await factory.CreateConnectionAsync(cancellationToken).ConfigureAwait(false);
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrEmpty(exchangeName))
            await _channel.ExchangeDeclareAsync(exchangeName, exchangeType, durable: true, cancellationToken: cancellationToken).ConfigureAwait(false);

        await _channel.QueueDeclareAsync(
            queue: _option.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrEmpty(exchangeName))
            await _channel.QueueBindAsync(_option.QueueName, exchangeName, _option.QueueName, cancellationToken: cancellationToken).ConfigureAwait(false);

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: cancellationToken).ConfigureAwait(false);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;

        await _channel.BasicConsumeAsync(
            queue: _option.QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Subscribed to RabbitMQ queue {QueueName}", _option.QueueName);
    }

    /// <inheritdoc />
    public virtual async Task UnSubscribeFromMessageBusAsync(CancellationToken cancellationToken = default)
    {
        await DisposeAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            if (_channel is not null)
                await _channel.CloseAsync().ConfigureAwait(false);

            if (_connection is not null)
                await _connection.CloseAsync().ConfigureAwait(false);
        }
        finally
        {
            if (_channel is not null)
                await _channel.DisposeAsync().ConfigureAwait(false);

            if (_connection is not null)
                await _connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    private Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs args) =>
        HandleDeliveryAsync(_channel!, args);

    /// <summary>
    /// Settles one delivery on <paramref name="channel"/>. Internal so the settlement rules can be tested without a broker.
    /// </summary>
    /// <remarks>
    /// A message that cannot be read or fails validation is rejected at once, because it can never succeed.
    /// A message whose processing fails is requeued once; if it fails again after the redelivery it is rejected.
    /// The queue is declared without a dead-letter argument, so rejected messages are dropped unless the broker
    /// applies a dead-letter policy to the queue.
    /// </remarks>
    internal async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs args)
    {
        TEntity? data;
        bool isValid;
        try
        {
            data = _deserialize(args.Body.ToArray());
            isValid = data is not null && ValidateMessage(data);
        }
        // Message constructors and validators can throw any exception type; an unsettled delivery would block the consumer.
        catch (Exception ex)
        {
            _logger.LogError(ex, "Message from queue {QueueName} could not be read or validated; rejecting it.", _option.QueueName);
            await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false).ConfigureAwait(false);
            return;
        }

        if (!isValid)
        {
            _logger.LogWarning("Message validation failed for queue {QueueName}; rejecting it.", _option.QueueName);
            await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false).ConfigureAwait(false);
            return;
        }

        try
        {
            if (await ProcessDataAsync(data!).ConfigureAwait(false))
            {
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false).ConfigureAwait(false);
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing RabbitMQ message from queue {QueueName}", _option.QueueName);
        }

        await RequeueOnceOrRejectAsync(channel, args).ConfigureAwait(false);
    }

    private async Task RequeueOnceOrRejectAsync(IChannel channel, BasicDeliverEventArgs args)
    {
        // The Redelivered flag marks a message that has already failed once, so a poison message cannot loop.
        if (!args.Redelivered)
        {
            _logger.LogWarning("Message from queue {QueueName} was not processed; requeuing it once.", _option.QueueName);
            await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: true).ConfigureAwait(false);
            return;
        }

        _logger.LogError(
            "Message from queue {QueueName} failed again after a redelivery; rejecting it. It is discarded unless the queue has a dead-letter policy.",
            _option.QueueName);
        await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false).ConfigureAwait(false);
    }
}
