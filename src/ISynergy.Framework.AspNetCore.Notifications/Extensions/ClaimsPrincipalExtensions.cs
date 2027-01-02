using ISynergy.Framework.AspNetCore.Notifications.Options;
using System.Security.Claims;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Reads the user of a request.
/// </summary>
internal static class ClaimsPrincipalExtensions
{
    /// <summary>Gets the identifier of a signed-in user, or <see langword="null"/> for anyone else.</summary>
    public static Guid? GetNotificationUserId(this ClaimsPrincipal principal, NotificationServerOptions options) =>
        principal.Identity?.IsAuthenticated == true && Guid.TryParse(principal.FindFirstValue(options.UserIdClaimType), out var userId)
            ? userId
            : null;
}
