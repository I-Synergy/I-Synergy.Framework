using ISynergy.Framework.Monitoring.Client.Services;
using ISynergy.Framework.Monitoring.Messages;
using ISynergy.Framework.Monitoring.Options;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Messages;
using ISynergy.Framework.Notifications.Serialization;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// The live connection, on the monitor hub of the framework.
/// </summary>
internal sealed class NotificationConnection(NotificationClientOptions options, ILogger<BaseClientMonitorService> logger)
    : BaseClientMonitorService(CreateMonitorOptions(options), logger), INotificationConnection
{
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongestRetryDelay = TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    public async Task RunAsync(Func<Task<string?>> accessToken, Action<string?> changed, CancellationToken cancellationToken)
    {
        var delay = FirstRetryDelay;
        var connectedBefore = false;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                try
                {
                    await ConnectWithTokenProviderAsync(accessToken, connection =>
                    {
                        connection.On<NotificationSignal>(NotificationSignal.EventName, signal => changed(signal.Version));
                        connection.Reconnected += _ =>
                        {
                            changed(null);
                            return Task.CompletedTask;
                        };
                        connection.Closed += _ =>
                        {
                            closed.TrySetResult();
                            return Task.CompletedTask;
                        };
                    }).WaitAsync(cancellationToken).ConfigureAwait(false);

                    delay = FirstRetryDelay;

                    if (connectedBefore)
                        changed(null);

                    connectedBefore = true;

                    await closed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    // Without a live connection the notifications still arrive, at the next refresh.
                    _logger.LogDebug(exception, "The live connection for notifications is not available; trying again in {Delay}", delay);
                }

                await Task.Delay(delay * (0.5 + Random.Shared.NextDouble() / 2), cancellationToken).ConfigureAwait(false);
                delay = delay * 2 < LongestRetryDelay ? delay * 2 : LongestRetryDelay;
            }
        }
        finally
        {
            await DisconnectAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public override void OnConnected(HubMessage message)
    {
        // Who else is connected does not matter here.
    }

    /// <inheritdoc />
    public override void OnDisconnected(HubMessage message)
    {
        // Who else is connected does not matter here.
    }

    /// <inheritdoc />
    protected override void ConfigureConnection(IHubConnectionBuilder builder) =>
        builder.AddJsonProtocol(protocol =>
            protocol.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, NotificationJsonContext.Default));

    private static Microsoft.Extensions.Options.IOptions<ClientMonitorOptions> CreateMonitorOptions(NotificationClientOptions options) =>
        Microsoft.Extensions.Options.Options.Create(new ClientMonitorOptions
        {
            EndpointUrl = $"{options.Server.TrimEnd('/')}{NotificationRoutes.Hub}?{NotificationRoutes.ApplicationParameter}={Uri.EscapeDataString(options.Application)}",
            AutomaticReconnect = true
        });
}
