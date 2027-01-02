using Microsoft.AspNetCore.SignalR;

namespace ISynergy.Framework.AspNetCore.Monitoring.Abstractions;

/// <summary>
/// Names additional groups that a connection of the monitor hub joins. Register an implementation as
/// <see cref="IMonitorGroupProvider"/>; every registered provider is asked once per connection.
/// </summary>
/// <remarks>
/// With <c>MonitorSignalROptions.AllowAnonymous</c> the connection can be anonymous, and values that the client sends,
/// such as the query string, are not verified. Return only groups that the connection may listen to.
/// </remarks>
public interface IMonitorGroupProvider
{
    /// <summary>
    /// Gets the groups that the connection joins.
    /// </summary>
    /// <param name="context">The connection, with its user and its HTTP request.</param>
    /// <param name="cancellationToken">Cancelled when the connection closes.</param>
    /// <returns>The group names; empty when the connection joins none.</returns>
    ValueTask<IReadOnlyCollection<string>> GetGroupsAsync(HubCallerContext context, CancellationToken cancellationToken = default);
}
