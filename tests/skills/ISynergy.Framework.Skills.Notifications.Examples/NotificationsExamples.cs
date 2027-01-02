#region notifications.usings
using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.Notifications.Blazor.Extensions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Extensions;
#endregion
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;

namespace ISynergy.Framework.Skills.Notifications.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-notifications/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class NotificationsExamples
{
    public static void RegisterServer(WebApplicationBuilder builder)
    {
#region notifications.server.register
        builder.AddNotificationServer<AppDbContext>(options =>
        {
            options.AdministratorPolicy = "Administrator";
            options.AllowedLinkHosts = ["example.com"];
            options.UseAudiences<AppAudiences>();
        });
#endregion
    }

    public static void RegisterPush(WebApplicationBuilder builder)
    {
#region notifications.server.push
        builder.AddNotificationServer<AppDbContext>(options =>
        {
            options.AdministratorPolicy = "Administrator";
            options.UseAudiences<AppAudiences>();
        }).AddPush(builder.Configuration.GetSection("Notifications:Push"));
#endregion
    }

    public static void MapServer(WebApplication app)
    {
#region notifications.server.pipeline
        app.UseRouting();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapNotifications();
#endregion
    }

    public static async Task SendAsync(INotificationManager notifications, NotificationAdministrator administrator, CancellationToken cancellationToken)
    {
#region notifications.server.send
        var draft = new NotificationDraft
        {
            Audience = NotificationAudiences.Application,
            Application = "my-app",
            OlderThanVersion = "3.2.0",
            Action = NotificationActions.Update,
            EndsAt = DateTimeOffset.UtcNow.AddDays(30)
        };
        draft.Texts["en"] = new NotificationDraftText { Title = "Please update", Body = "This version stops working tonight." };

        var result = await notifications.SendAsync(draft, administrator, cancellationToken);
#endregion

        _ = result;
    }

    public static void RegisterMaui(MauiAppBuilder builder)
    {
#region notifications.maui
        builder.UseNotifications(options =>
        {
            options.Server = "https://identity.example.com";
            options.Application = "my-app";
            options.StoreUrl = "https://play.google.com/store/apps/details?id=com.example.app";
            options.UseAccessToken((services, cancellationToken) =>
                services.GetRequiredService<IAccount>().GetAccessTokenAsync(cancellationToken));
        });
#endregion
    }

    public static void RegisterBlazor(IServiceCollection services)
    {
#region notifications.blazor
        services.AddWebNotifications(options =>
        {
            options.Server = "https://identity.example.com";
            options.Application = "my-app";
            options.Version = "3.2.0";
        });
#endregion
    }
}
