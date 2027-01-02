using ISynergy.Framework.AspNetCore.Monitoring.Extensions;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.Notifications;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Json;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Maps the addresses of the notification server.
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    /// <summary>The largest registration of a device, in bytes. Anyone can send one.</summary>
    private const int LargestRegistration = 16 * 1024;

    /// <summary>
    /// Maps the lists, the confirmation, the devices and the live connection (see <see cref="NotificationRoutes"/>). The live connection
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

        group.MapGet(NotificationRoutes.Push, GetPushSettingsAsync)
            .AllowAnonymous()
            .WithName("GetNotificationPushSettings")
            .WithSummary("Tells which push services reach an application while it is closed.")
            .Produces<NotificationPushSettings>();

        group.MapPost(NotificationRoutes.Devices, RegisterDeviceAsync)
            .RequireAuthorization(anyone)
            .WithName("RegisterNotificationDevice")
            .WithSummary("Registers an installation of an application, for its user with an access token, to reach it while it is closed.")
            .Accepts<NotificationDeviceRegistration>("application/json")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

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

        // An older list from a cache on the way would hide news until the next refresh. The server answers from memory.
        context.Response.Headers.CacheControl = "no-store";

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
        if (IsRefused(context, userId))
            return Results.StatusCode(StatusCodes.Status401Unauthorized);

        return await reader.ConfirmAsync(notificationId, userId, cancellationToken)
            ? Results.NoContent()
            : Results.NotFound();
    }

    private static async Task<IResult> GetPushSettingsAsync(
        string? application,
        HttpContext context,
        INotificationDevices devices,
        CancellationToken cancellationToken)
    {
        var settings = await devices.GetSettingsAsync(application, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";

        return Results.Json(settings, NotificationJsonContext.Default.NotificationPushSettings);
    }

    private static async Task<IResult> RegisterDeviceAsync(
        string? application,
        HttpContext context,
        ClaimsPrincipal user,
        NotificationServerOptions options,
        INotificationDevices devices,
        CancellationToken cancellationToken)
    {
        var userId = user.GetNotificationUserId(options);

        if (IsRefused(context, userId))
            return Results.StatusCode(StatusCodes.Status401Unauthorized);

        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = LargestRegistration;

        NotificationDeviceRegistration? registration;

        try
        {
            registration = await JsonSerializer.DeserializeAsync(context.Request.Body, NotificationJsonContext.Default.NotificationDeviceRegistration, cancellationToken);
        }
        catch (Exception exception) when (exception is JsonException or BadHttpRequestException)
        {
            return Results.BadRequest();
        }

        return registration is not null && await devices.RegisterAsync(application, registration, userId, cancellationToken)
            ? Results.NoContent()
            : Results.BadRequest();
    }

    /// <summary>Determines whether the request carries an access token that was not accepted.</summary>
    private static bool IsRefused(HttpContext context, Guid? userId) =>
        userId is null && context.Request.Headers.ContainsKey("Authorization");
}
