namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// The live connection to the notification server.
/// </summary>
internal interface INotificationConnection
{
    /// <summary>
    /// Connects and stays connected until the token is cancelled, whatever happens to the network or the server.
    /// </summary>
    /// <param name="accessToken">Supplies the access token of the signed-in user for each request.</param>
    /// <param name="changed">
    /// Called with the version of the signal when the notifications changed, and with <see langword="null"/> when the
    /// connection was restored and a signal may have been missed.
    /// </param>
    /// <param name="cancellationToken">Closes the connection.</param>
    Task RunAsync(Func<Task<string?>> accessToken, Action<string?> changed, CancellationToken cancellationToken);
}
