using ISynergy.Framework.AspNetCore.Monitoring.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Configurations;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Lets a connection hear about the notifications it can fetch. The code of the application is not verified: a signal
/// holds no content, and the list for an application is public.
/// </summary>
internal sealed class NotificationGroupProvider(NotificationServerOptions options) : IMonitorGroupProvider
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<string>> GetGroupsAsync(HubCallerContext context, CancellationToken cancellationToken = default)
    {
        List<string> groups = [NotificationChannels.Everyone];

        string? application = context.GetHttpContext()?.Request.Query[NotificationRoutes.ApplicationParameter];

        if (application is { Length: > 0 and <= NotificationConfiguration.ApplicationLength })
            groups.Add(NotificationChannels.ForApplication(application));

        if (context.User?.GetNotificationUserId(options) is { } userId)
            groups.Add(NotificationChannels.ForUser(userId));

        return ValueTask.FromResult<IReadOnlyCollection<string>>(groups);
    }
}
