using Microsoft.AspNetCore.SignalR.Client;

namespace ISynergy.Framework.Monitoring.Client.Services;

/// <summary>
/// Keeps trying to restore a lost connection. SignalR's own policy gives up after four attempts.
/// </summary>
/// <remarks>
/// Each delay has a random part, so that the clients of a server that restarted do not all return at the same moment.
/// </remarks>
internal sealed class ContinuousRetryPolicy : IRetryPolicy
{
    private static readonly int[] DelaysInSeconds = [1, 2, 5, 10, 30, 60];

    /// <inheritdoc />
    public TimeSpan? NextRetryDelay(RetryContext retryContext)
    {
        ArgumentNullException.ThrowIfNull(retryContext);

        var index = (int)Math.Min(retryContext.PreviousRetryCount, DelaysInSeconds.Length - 1);

        return TimeSpan.FromSeconds(DelaysInSeconds[index] * (0.5 + Random.Shared.NextDouble() / 2));
    }
}
