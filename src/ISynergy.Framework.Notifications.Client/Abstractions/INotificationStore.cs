namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// Keeps one text on the device: which notifications were confirmed or snoozed. It holds nothing personal.
/// </summary>
public interface INotificationStore
{
    /// <summary>Reads the text.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The text, or <see langword="null"/> when nothing was stored.</returns>
    ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the text.</summary>
    /// <param name="value">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the text is stored.</returns>
    ValueTask WriteAsync(string value, CancellationToken cancellationToken = default);
}
