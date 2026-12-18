using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// Opens an explicit, logged scope in which event store and archive reader calls may use any tenant identifier.
/// Use it for trusted background work such as projections and administrative tools that run without a tenant context.
/// </summary>
/// <remarks>
/// <para>
/// The scope is held in an <see cref="AsyncLocal{T}"/>, so it flows into awaited calls and is not visible to other
/// concurrent requests. Dispose the returned value to end the scope; the previous scope, if any, is restored.
/// </para>
/// <example>
/// <code>
/// using (EventSourcingSystemScope.Begin("nightly projection rebuild", logger))
/// {
///     await reader.GetFullHistoryAsync(tenantId, streamType, id, ct);
/// }
/// </code>
/// </example>
/// </remarks>
public static class EventSourcingSystemScope
{
    private static readonly AsyncLocal<Frame?> Current = new();

    /// <summary>
    /// Gets a value indicating whether a system scope is open on the current asynchronous flow.
    /// </summary>
    public static bool IsActive => Current.Value is not null;

    /// <summary>
    /// Opens a system scope.
    /// </summary>
    /// <param name="reason">A short, fixed description of the trusted work. Do not include personal data or tenant identifiers.</param>
    /// <param name="logger">When given, the opening of the scope is logged at information level with <paramref name="reason"/>.</param>
    /// <returns>An <see cref="IDisposable"/> that closes the scope when disposed.</returns>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is null, empty or white space.</exception>
    public static IDisposable Begin(string reason, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to open a system scope.", nameof(reason));

        var parent = Current.Value;
        Current.Value = new Frame(reason, parent);
        logger?.LogInformation("Event sourcing system scope opened: {Reason}", reason);

        return new Handle(parent);
    }

    private sealed record Frame(string Reason, Frame? Parent);

    private sealed class Handle(Frame? parent) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Current.Value = parent;
        }
    }
}
