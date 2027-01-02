using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.Monitoring.Abstractions.Services;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Messages;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Tells the connected applications that their notifications changed.
/// </summary>
internal sealed class NotificationBroadcaster(IMonitorService<NotificationSignal> monitor, ILogger<NotificationBroadcaster> logger)
{
    /// <summary>
    /// Sends the signal to everyone a notification is meant for. It never fails the caller: an application that misses the
    /// signal finds the notification at its next refresh.
    /// </summary>
    /// <param name="notification">The notification, with its receiver when it is for one user.</param>
    public async Task SignalAsync(Notification notification)
    {
        foreach (var channel in GetChannels(notification))
        {
            try
            {
                await monitor.PublishAsync(channel, NotificationSignal.EventName, new NotificationSignal(Guid.NewGuid().ToString("N"))).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The live signal of notification {NotificationId} could not be sent", notification.NotificationId);
            }
        }
    }

    private static IEnumerable<string> GetChannels(Notification notification) => notification.Audience switch
    {
        NotificationAudiences.Everyone => [NotificationChannels.Everyone],
        NotificationAudiences.Application when notification.Application is not null => [NotificationChannels.ForApplication(notification.Application)],
        NotificationAudiences.User => notification.Recipients.Select(recipient => NotificationChannels.ForUser(recipient.UserId)),
        _ => []
    };
}
