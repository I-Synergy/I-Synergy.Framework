using System.Diagnostics.CodeAnalysis;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.MessageBus.Abstractions;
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
/// <typeparam name="TEntity">The type of the t entity.</typeparam>
/// <typeparam name="TOption">The type of the t option.</typeparam>
/// <remarks>
/// Derive from this class, implement <see cref="ProcessDataAsync(TEntity)"/> and <see cref="ValidateMessage(TEntity)"/>,
/// and register the derived type with <c>AddAzureMessageBusSubscribeIntegration</c>. The constructors only validate
/// the options; the connection to Azure Service Bus is opened by <see cref="SubscribeToMessageBusAsync(CancellationToken)"/>.
/// </remarks>
public abstract class SubscriberServiceBus<TEntity, TOption> : ISubscriberServiceBus<TEntity>
    where TOption : class, IAzureQueueOption, new()
{
    /// <summary>
    /// The option
    /// </summary>
    protected readonly TOption _option;
    /// <summary>
    /// The logger
    /// </summary>
    protected readonly ILogger _logger;
    /// <summary>
    /// The JSON type info used for AOT-safe deserialization.
    /// </summary>
    protected readonly JsonTypeInfo<TEntity>? _jsonTypeInfo;

    private readonly Func<string, TEntity?> _deserialize;

    private readonly TokenCredential? _credential;

    private static readonly JsonSerializerOptions CachedJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// ServiceBus client.
    /// </summary>
    private ServiceBusClient? _serviceBusClient;

    /// <summary>
    /// ServiceBus processor.
    /// </summary>
    private ServiceBusProcessor? _serviceBusProcessor;

    /// <summary>
    /// Constructor of service bus. Uses AOT-safe source-generated JSON deserialization.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TEntity"/>, obtained from a
    /// <c>[JsonSerializable]</c>-attributed <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>. Required for Native AOT publishing.
    /// </param>
    /// <param name="credential">
    /// Optional credential for identity-based authentication. When omitted, a credential is created
    /// from <see cref="IAzureQueueOption.ManagedIdentityClientId"/>.
    /// </param>
    protected SubscriberServiceBus(
        IOptions<TOption> options,
        ILogger<SubscriberServiceBus<TEntity, TOption>> logger,
        JsonTypeInfo<TEntity> jsonTypeInfo,
        TokenCredential? credential = null)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.QueueName);
        ValidateAuthenticationConfiguration();

        _logger = logger;
        _jsonTypeInfo = jsonTypeInfo;
        _deserialize = body => JsonSerializer.Deserialize(body, jsonTypeInfo);
        _credential = credential;
    }

    /// <summary>
    /// Constructor of service bus. Uses reflection-based JSON deserialization.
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
    protected SubscriberServiceBus(
        IOptions<TOption> options,
        ILogger<SubscriberServiceBus<TEntity, TOption>> logger,
        TokenCredential? credential = null)
    {
        _option = options.Value;

        Argument.IsNotNullOrEmpty(_option.QueueName);
        ValidateAuthenticationConfiguration();

        _logger = logger;
        _deserialize = static body => JsonSerializer.Deserialize<TEntity>(body, CachedJsonOptions);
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
    /// Processes the data asynchronous.
    /// </summary>
    /// <param name="queueMessage">The queue message.</param>
    /// <returns>Task&lt;System.Boolean&gt;.</returns>
    public abstract Task<bool> ProcessDataAsync(TEntity queueMessage);

    /// <summary>
    /// Validates the message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns><c>true</c> if the message is valid and should be processed, <c>false</c> otherwise.</returns>
    public abstract bool ValidateMessage(TEntity message);

    /// <summary>
    /// Subscriber to message queue.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>Task.</returns>
    public virtual Task SubscribeToMessageBusAsync(CancellationToken cancellationToken = default)
    {
        _serviceBusClient = AzureServiceBusClientFactory.Create(_option, _credential);

        // create the options to use for configuring the processor
        var options = new ServiceBusProcessorOptions
        {
            // By default or when AutoCompleteMessages is set to true, the processor will complete the message after executing the message handler
            // Set AutoCompleteMessages to false to [settle messages](https://docs.microsoft.com/en-us/azure/service-bus-messaging/message-transfers-locks-settlement#peeklock) on your own.
            // In both cases, if the message handler throws an exception without settling the message, the processor will abandon the message.
            AutoCompleteMessages = false,
            // I can also allow for multi-threading
            MaxConcurrentCalls = 2,
            ReceiveMode = ServiceBusReceiveMode.PeekLock
        };

        // create a processor that we can use to process the messages
        _serviceBusProcessor = _serviceBusClient.CreateProcessor(_option.QueueName, options);

        // configure the message and error handler to use
        _serviceBusProcessor.ProcessMessageAsync += MessageHandlerAsync;
        _serviceBusProcessor.ProcessErrorAsync += ErrorHandlerAsync;

        // start processing
        return _serviceBusProcessor.StartProcessingAsync(cancellationToken);
    }

    /// <summary>
    /// Unsubscribe from messagebus and closes connection.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public virtual async Task UnSubscribeFromMessageBusAsync(CancellationToken cancellationToken = default)
    {
        if (_serviceBusProcessor is not null)
            await _serviceBusProcessor.DisposeAsync();

        if (_serviceBusClient is not null)
            await _serviceBusClient.DisposeAsync();
    }

    private async Task ErrorHandlerAsync(ProcessErrorEventArgs arg)
    {
        _logger.LogError(arg.Exception, "Message handler encountered an exception");
        // Log structured fields individually to avoid embedding connection strings in the output.
        _logger.LogDebug("- Error Source: {ErrorSource}", arg.ErrorSource);
        _logger.LogDebug("- Entity Path: {EntityPath}", arg.EntityPath);
        // FullyQualifiedNamespace may contain the SAS connection endpoint; log only the exception type and message.
        _logger.LogDebug("- Exception: {ExceptionType}: {ExceptionMessage}", arg.Exception.GetType().Name, arg.Exception.Message);

        if (_serviceBusProcessor is not null)
            await _serviceBusProcessor.CloseAsync(arg.CancellationToken);
    }

    private async Task MessageHandlerAsync(ProcessMessageEventArgs arg)
    {
        var message = arg.Message;
        var body = Encoding.UTF8.GetString(message.Body.ToArray());

        var data = _deserialize(body);

        if (data is not null && ValidateMessage(data))
        {
            if (await ProcessDataAsync(data).ConfigureAwait(false))
            {
                // Now that we're done with "processing" the message, we tell the broker about that being the
                // case. The MessageReceiver.CompleteAsync operation will settle the message transfer with
                // the broker and remove it from the broker.
                await arg.CompleteMessageAsync(message, arg.CancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                // If the message does not meet our processing criteria, we will dead letter it, meaning
                // it is put into a special queue for handling defective messages. The broker will automatically
                // dead letter the message, if delivery has been attempted too many times.
                await arg.DeadLetterMessageAsync(message, cancellationToken: arg.CancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }
}
