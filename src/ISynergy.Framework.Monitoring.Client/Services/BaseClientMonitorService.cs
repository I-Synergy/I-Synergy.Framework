using ISynergy.Framework.Monitoring.Client.Abstractions.Services;
using ISynergy.Framework.Monitoring.Enumerations;
using ISynergy.Framework.Monitoring.Messages;
using ISynergy.Framework.Monitoring.Options;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Monitoring.Client.Services;

/// <summary>
/// Class ClientMonitorService.
/// </summary>
/// <remarks>
/// The service is usually registered as a singleton, so it implements both <see cref="IDisposable"/> and
/// <see cref="IAsyncDisposable"/>: the container disposes it synchronously when the container is disposed
/// synchronously, and asynchronously otherwise.
/// </remarks>
public abstract class BaseClientMonitorService : IClientMonitorService, IDisposable, IAsyncDisposable
{
    protected readonly ILogger _logger;
    protected readonly ClientMonitorOptions _clientMonitorOptions;
    protected HubConnection? _connection;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseClientMonitorService"/> class.
    /// </summary>
    /// <param name="clientMonitorOptions">The configuration options.</param>
    /// <param name="logger">The logger factory.</param>
    protected BaseClientMonitorService(
        IOptions<ClientMonitorOptions> clientMonitorOptions,
        ILogger<BaseClientMonitorService> logger)
    {
        _clientMonitorOptions = clientMonitorOptions.Value;
        _logger = logger;
    }

    /// <summary>
    /// Connects the asynchronous.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="connectionAction">An action to configure additional SignalR connection handlers.</param>
    /// <returns>Task.</returns>
    /// <remarks>
    /// The same token is sent on every (re)connection of this connection. Use
    /// <see cref="ConnectWithTokenProviderAsync"/> when the token expires during the lifetime of the connection.
    /// This method uses <see cref="HubConnectionBuilder"/> which may require unreferenced code
    /// for internal SignalR message deserialization. In AOT-published applications, configure
    /// the JSON protocol with a source-generated <c>JsonSerializerContext</c> that includes
    /// <see cref="HubMessage"/> via the <paramref name="connectionAction"/> callback.
    /// </remarks>
    public virtual Task ConnectAsync(string? token, Action<HubConnection> connectionAction) =>
        ConnectWithTokenProviderAsync(() => Task.FromResult(token), connectionAction);

    /// <summary>
    /// Connects the asynchronous with a token provider. SignalR calls the provider before every request of the
    /// connection, including the requests of automatic reconnects, so an expired token is replaced by the provider.
    /// </summary>
    /// <param name="tokenProvider">Returns the access token to send; <c>null</c> sends none.</param>
    /// <param name="connectionAction">An action to configure additional SignalR connection handlers.</param>
    /// <returns>Task.</returns>
    /// <remarks>
    /// A previous connection of this service is disposed when a new one is started, so calling this method again
    /// does not leak the earlier connection.
    /// </remarks>
    public virtual async Task ConnectWithTokenProviderAsync(Func<Task<string?>> tokenProvider, Action<HubConnection> connectionAction)
    {
        ArgumentNullException.ThrowIfNull(tokenProvider);
        ArgumentNullException.ThrowIfNull(connectionAction);

        _logger.LogInformation("Connecting to {EndpointUrl}", _clientMonitorOptions.EndpointUrl);

        var previous = _connection;

        var builder = new HubConnectionBuilder()
            .WithUrl(_clientMonitorOptions.EndpointUrl, options =>
            {
                options.AccessTokenProvider = tokenProvider;
                ConfigureHttpConnection(options);
            });

        if (_clientMonitorOptions.AutomaticReconnect)
            builder.WithAutomaticReconnect(new ContinuousRetryPolicy());

        ConfigureConnection(builder);

        _connection = builder.Build();

        if (previous is not null)
            await previous.DisposeAsync().ConfigureAwait(false);

        _connection.On<HubMessage>(nameof(MonitorEvents.Connected), OnConnected);

        _connection.On<HubMessage>(nameof(MonitorEvents.Disconnected), OnDisconnected);

        // Set up additional handlers
        connectionAction.Invoke(_connection);

        await _connection.StartAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Applies transport settings to the HTTP connection of a new hub connection, for example a custom message handler
    /// or a header. Called once per connection, before it starts. Does nothing by default.
    /// </summary>
    /// <param name="options">The HTTP connection options of the hub connection.</param>
    protected virtual void ConfigureHttpConnection(HttpConnectionOptions options)
    {
    }

    /// <summary>
    /// Applies settings to the builder of a new hub connection, for example the JSON metadata of the messages it
    /// receives. Called once per connection, before it is built. Does nothing by default.
    /// </summary>
    /// <param name="builder">The builder of the hub connection.</param>
    protected virtual void ConfigureConnection(IHubConnectionBuilder builder)
    {
    }

    public abstract void OnDisconnected(HubMessage message);

    public abstract void OnConnected(HubMessage message);

    /// <summary>
    /// disconnect as an asynchronous operation.
    /// </summary>
    public virtual Task DisconnectAsync() => DisposeConnectionAsync();

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases the hub connection. A synchronous dispose waits for the asynchronous disposal of the connection.
    /// </summary>
    /// <param name="disposing">True when called from <see cref="Dispose()"/>; nothing is released otherwise.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing || _disposed)
            return;

        _disposed = true;

        // HubConnection only disposes asynchronously. Run it on the thread pool so that a synchronization context
        // of the caller (for example a UI thread) cannot deadlock on it.
        Task.Run(DisposeConnectionAsync).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        await DisposeConnectionAsync().ConfigureAwait(false);
    }

    private async Task DisposeConnectionAsync()
    {
        var connection = _connection;
        _connection = null;

        if (connection is not null)
            await connection.DisposeAsync().ConfigureAwait(false);
    }
}
