namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// Keeps a few small texts on the device: which notifications were confirmed or snoozed, and how this installation is
/// registered. They hold nothing personal.
/// </summary>
public interface INotificationStore
{
    /// <summary>Reads a text.</summary>
    /// <param name="key">The name of the text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The text, or <see langword="null"/> when nothing was stored.</returns>
    ValueTask<string?> ReadAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Replaces a text.</summary>
    /// <param name="key">The name of the text.</param>
    /// <param name="value">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the text is stored.</returns>
    ValueTask WriteAsync(string key, string value, CancellationToken cancellationToken = default);
}
