using ISynergy.Framework.Notifications.Client.Options;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// Asks the application for the access token of the signed-in user.
/// </summary>
internal sealed class NotificationAccess(NotificationClientOptions options, IServiceProvider services, ILogger<NotificationAccess> logger)
{
    /// <summary>Gets the token, or <see langword="null"/> when nobody is signed in or the application could not give one.</summary>
    public async Task<string?> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (options.AccessTokenProvider is null)
            return null;

        try
        {
            var accessToken = await options.AccessTokenProvider(services, cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(accessToken) ? null : accessToken;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The code of the application failed. Notifications that need no sign-in still arrive.
            logger.LogWarning(exception, "The access token for the notifications could not be obtained");
            return null;
        }
    }
}
