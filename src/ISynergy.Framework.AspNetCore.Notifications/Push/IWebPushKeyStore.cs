namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Keeps the key with which this server identifies itself to browsers.
/// </summary>
internal interface IWebPushKeyStore
{
    /// <summary>Gets the key, and makes it the first time.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<WebPushKey> GetAsync(CancellationToken cancellationToken);
}
