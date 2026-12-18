using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.MessageBus.Models;
using ISynergy.Framework.Monitoring.Enumerations;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.Monitoring.Hubs;

/// <summary>
/// Monitor hub class.
/// </summary>
/// <remarks>
/// The hub does not declare an authentication scheme: <c>UseMonitorSignalR()</c> requires the scheme configured in
/// <see cref="MonitorSignalROptions.AuthenticationScheme"/> when the hub is mapped. A connection that is not
/// authenticated is aborted here as well, so a hub mapped without that requirement still refuses anonymous clients.
/// </remarks>
public class MonitorHub : Hub
{
    private readonly ILogger _logger;
    private readonly MonitorSignalROptions _options;

    /// <summary>
    /// Constructor of MonitorHub.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="options">The monitor hub options.</param>
    public MonitorHub(ILogger<MonitorHub> logger, IOptions<MonitorSignalROptions> options)
    {
        _logger = logger;
        _options = options.Value;
    }

    /// <summary>
    /// For example: in a chat application, record the association between
    /// the current connection ID and user name, and mark the user as online.
    /// After the code in this method completes, the client is informed that
    /// the connection is established; for example, in a JavaScript client,
    /// the start().done callback is executed.
    /// </summary>
    /// <returns>A <see cref="T:System.Threading.Tasks.Task" /> that represents the asynchronous connect.</returns>
    public override async Task OnConnectedAsync()
    {
        Argument.IsNotNull(Context);
        Argument.IsNotNull(Context.User);

        // Reject first: an unauthenticated caller is logged without its connection details.
        if (!IsAuthenticated())
        {
            _logger.LogWarning("Rejected unauthenticated monitor connection.");
            Context.Abort();
            return;
        }

        _logger.LogInformation("Client connected: {ConnectionId}", Context.ConnectionId);

        var accountId = Context.User.GetSingleClaimAsGuid(_options.TenantIdClaimType);
        var userId = Context.User.GetUserId();
        var userName = Context.User.GetUsername();

        // add user to own Group
        await Groups.AddToGroupAsync(Context.ConnectionId, userId);
        // add user to Account Group
        await Groups.AddToGroupAsync(Context.ConnectionId, accountId.ToString());

        await Clients.OthersInGroup(accountId.ToString()).SendAsync(nameof(MonitorEvents.Connected),
            new HubMessage<string>(accountId.ToString(), MonitorEvents.Connected.ToString(), userName));
    }

    /// <summary>
    /// For example: in a chat application, mark the user as off line,
    /// delete the association between the current connection id and user name.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>A Task representing the asynchronous operation.</returns>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        Argument.IsNotNull(Context);
        Argument.IsNotNull(Context.User);

        // A connection that was aborted before it was authenticated joined no group and is not logged with its details.
        if (!IsAuthenticated())
            return;

        _logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);

        var accountId = Context.User.GetSingleClaimAsGuid(_options.TenantIdClaimType);
        var userId = Context.User.GetUserId();
        var userName = Context.User.GetUsername();

        // remove user own Group
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, userId);
        // remove user from Account Group
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, accountId.ToString());

        await Clients.OthersInGroup(accountId.ToString()).SendAsync(nameof(MonitorEvents.Disconnected),
            new HubMessage<string>(accountId.ToString(), MonitorEvents.Disconnected.ToString(), userName));
    }

    private bool IsAuthenticated() => Context.User?.Identity?.IsAuthenticated == true;
}
