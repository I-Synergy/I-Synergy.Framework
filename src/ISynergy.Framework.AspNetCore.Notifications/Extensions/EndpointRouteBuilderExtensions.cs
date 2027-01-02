using ISynergy.Framework.AspNetCore.Monitoring.Extensions;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Maps the addresses of the notification server.
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the lists, the confirmation and the live connection (see <see cref="NotificationRoutes"/>). The live connection
    /// is the monitor hub, so an application that uses this does not map that hub itself.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapNotifications(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var options = endpoints.ServiceProvider.GetRequiredService<NotificationServerOptions>();
        var scheme = endpoints.ServiceProvider.GetRequiredService<IOptions<MonitorSignalROptions>>().Value.AuthenticationScheme;

        var signedIn = CreatePolicy(scheme).RequireAuthenticatedUser().Build();
        var anyone = CreatePolicy(scheme).RequireAssertion(static _ => true).Build();

        var group = endpoints.MapGroup(string.Empty).WithTags("Notifications");
        ApplyDefaults(group, options);

        group.MapGet(NotificationRoutes.Public, GetPublicAsync)
            .AllowAnonymous()
            .WithName("GetPublicNotifications")
            .WithSummary("Gets the open notifications for everyone and for one application.")
            .Produces<NotificationList>();

        group.MapGet(NotificationRoutes.Personal, GetPersonalAsync)
            .RequireAuthorization(signedIn)
            .WithName("GetPersonalNotifications")
            .WithSummary("Gets the open notifications of the signed-in user, and which other ones the user confirmed.")
            .Produces<PersonalNotificationList>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost($"{NotificationRoutes.ConfirmPrefix}{{notificationId:guid}}{NotificationRoutes.ConfirmSuffix}", ConfirmAsync)
            .RequireAuthorization(anyone)
            .WithName("ConfirmNotification")
            .WithSummary("Confirms a notification: by name with an access token, and as a count without one.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        ApplyDefaults(endpoints.MapMonitorSignalR(), options);

        return endpoints;
    }

    private static AuthorizationPolicyBuilder CreatePolicy(string? scheme) =>
        string.IsNullOrEmpty(scheme) ? new AuthorizationPolicyBuilder() : new AuthorizationPolicyBuilder(scheme);

    private static void ApplyDefaults<TBuilder>(TBuilder builder, NotificationServerOptions options)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.RequireRateLimiting(HostApplicationBuilderExtensions.RateLimitPolicy);

        if (options.CorsPolicy is not null)
            builder.RequireCors(options.CorsPolicy);
    }

    private static async Task<IResult> GetPublicAsync(
        string? application,
        HttpContext context,
        INotificationReader reader,
        CancellationToken cancellationToken)
    {
        var list = await reader.GetPublicAsync(application, cancellationToken);

        // The same for every caller. After a signal the applications ask with another query, so a cache never delays news.
        context.Response.Headers.CacheControl = "public, max-age=60";

        return Results.Json(list, NotificationJsonContext.Default.NotificationList);
    }

    private static async Task<IResult> GetPersonalAsync(
        string? application,
        HttpContext context,
        ClaimsPrincipal user,
        NotificationServerOptions options,
        INotificationReader reader,
        CancellationToken cancellationToken)
    {
        if (user.GetNotificationUserId(options) is not { } userId)
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        context.Response.Headers.CacheControl = "no-store";

        return Results.Json(
            await reader.GetPersonalAsync(userId, application, cancellationToken),
            NotificationJsonContext.Default.PersonalNotificationList);
    }

    private static async Task<IResult> ConfirmAsync(
        Guid notificationId,
        HttpContext context,
        ClaimsPrincipal user,
        NotificationServerOptions options,
        INotificationReader reader,
        CancellationToken cancellationToken)
    {
        var userId = user.GetNotificationUserId(options);

        // A token that is not accepted must not turn the confirmation of a user into an anonymous one.
        if (userId is null && context.Request.Headers.ContainsKey("Authorization"))
            return Results.StatusCode(StatusCodes.Status401Unauthorized);

        return await reader.ConfirmAsync(notificationId, userId, cancellationToken)
            ? Results.NoContent()
            : Results.NotFound();
    }
}
