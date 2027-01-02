using ISynergy.Framework.AspNetCore.Monitoring.Abstractions;
using ISynergy.Framework.AspNetCore.Monitoring.Messages;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Monitoring.Enumerations;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace ISynergy.Framework.AspNetCore.Monitoring.Hubs;

/// <summary>
/// Monitor hub class.
/// </summary>
/// <remarks>
/// The hub does not declare an authentication scheme: <c>UseMonitorSignalR()</c> requires the scheme configured in
/// <see cref="MonitorSignalROptions.AuthenticationScheme"/> when the hub is mapped. A connection that is not
/// authenticated is aborted here as well, so a hub mapped without that requirement still refuses anonymous clients,
/// unless <see cref="MonitorSignalROptions.AllowAnonymous"/> is set.
/// </remarks>
public class MonitorHub : Hub
{
    private readonly ILogger _logger;
    private readonly MonitorSignalROptions _options;
    private readonly IMonitorGroupProvider[] _groupProviders;

    /// <summary>
    /// Constructor of MonitorHub.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="options">The monitor hub options.</param>
    public MonitorHub(ILogger<MonitorHub> logger, IOptions<MonitorSignalROptions> options)
        : this(logger, options, [])
    {
    }

    /// <summary>
    /// Constructor of MonitorHub.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="options">The monitor hub options.</param>
    /// <param name="groupProviders">The services that name additional groups for a connection.</param>
    public MonitorHub(ILogger<MonitorHub> logger, IOptions<MonitorSignalROptions> options, IEnumerable<IMonitorGroupProvider> groupProviders)
    {
        _logger = logger;
        _options = options.Value;
        _groupProviders = [.. groupProviders];
    }

    /// <summary>
    /// Adds the connection to the group of its user, the group of its tenant and the groups of the registered
    /// <see cref="IMonitorGroupProvider"/> services, and tells the other connections of the tenant.
    /// </summary>
    /// <returns>A <see cref="T:System.Threading.Tasks.Task" /> that represents the asynchronous connect.</returns>
    public override async Task OnConnectedAsync()
    {
        Argument.IsNotNull(Context);

        // Reject first: an unauthenticated caller is logged without its connection details.
        if (!IsAuthenticated() && !_options.AllowAnonymous)
        {
            _logger.LogWarning("Rejected unauthenticated monitor connection.");
            Context.Abort();
            return;
        }

        _logger.LogInformation("Client connected: {ConnectionId}", Context.ConnectionId);

        var member = GetMember();

        if (member.UserId is not null)
            await Groups.AddToGroupAsync(Context.ConnectionId, member.UserId);

        if (member.TenantId is not null)
            await Groups.AddToGroupAsync(Context.ConnectionId, member.TenantId);

        foreach (var provider in _groupProviders)
        {
            foreach (var group in await provider.GetGroupsAsync(Context, Context.ConnectionAborted))
                await Groups.AddToGroupAsync(Context.ConnectionId, group);
        }

        await AnnounceAsync(member, MonitorEvents.Connected);
    }

    /// <summary>
    /// Removes the connection from the groups of its user and tenant, and tells the other connections of the tenant.
    /// SignalR itself removes a closed connection from every other group.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>A Task representing the asynchronous operation.</returns>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        Argument.IsNotNull(Context);

        // A connection that was aborted before it was authenticated joined no group and is not logged with its details.
        if (!IsAuthenticated() && !_options.AllowAnonymous)
            return;

        _logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);

        var member = GetMember();

        if (member.UserId is not null)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, member.UserId);

        if (member.TenantId is not null)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, member.TenantId);

        await AnnounceAsync(member, MonitorEvents.Disconnected);
    }

    private bool IsAuthenticated() => Context.User?.Identity?.IsAuthenticated == true;

    /// <summary>Reads who is connected. Anonymous connections have no user and no tenant.</summary>
    private (string? UserId, string? TenantId, string? Username) GetMember()
    {
        if (!IsAuthenticated())
            return default;

        var user = Context.User!;

        if (_options.RequireTenant)
        {
            return (
                user.GetSingleClaim(_options.UserIdClaimType),
                user.GetSingleClaimAsGuid(_options.TenantIdClaimType).ToString(),
                user.GetSingleClaim(_options.UsernameClaimType));
        }

        return (
            user.FindFirstValue(_options.UserIdClaimType),
            Guid.TryParse(user.FindFirstValue(_options.TenantIdClaimType), out var tenantId) ? tenantId.ToString() : null,
            user.FindFirstValue(_options.UsernameClaimType));
    }

    private Task AnnounceAsync((string? UserId, string? TenantId, string? Username) member, MonitorEvents monitorEvent)
    {
        if (!_options.AnnouncePresence || member.TenantId is null || member.Username is null)
            return Task.CompletedTask;

        return Clients.OthersInGroup(member.TenantId).SendAsync(
            monitorEvent.ToString(),
            new PresenceMessage(member.TenantId, monitorEvent.ToString(), member.Username));
    }
}
