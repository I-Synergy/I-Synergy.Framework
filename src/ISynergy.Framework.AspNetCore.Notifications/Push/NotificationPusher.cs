using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.Channels;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Sends every notification once to the devices it is meant for. A server claims a notification before it sends, so several
/// servers never send the same one. When the server stops halfway, the rest of the devices show it when the application
/// opens.
/// </summary>
/// <typeparam name="TContext">The database context that holds the tables.</typeparam>
internal sealed class NotificationPusher<TContext>(
    IServiceScopeFactory scopes,
    IEnumerable<INotificationPushChannel> channels,
    TimeProvider clock,
    ILogger<NotificationPusher<TContext>> logger) : BackgroundService, INotificationPusher
    where TContext : DbContext
{
    /// <summary>How many devices are read from the database at once.</summary>
    private const int PageSize = 200;

    /// <summary>How many requests to push services are open at the same time.</summary>
    private const int Parallelism = 20;

    /// <summary>A notification that started longer ago is not sent any more, for example after push was just set up, in hours.</summary>
    private const int LatestHours = 24;

    /// <summary>How long a service tries to reach a device that is off, in days.</summary>
    private const int LongestDays = 7;

    private readonly Dictionary<NotificationPushServices, INotificationPushChannel> _channels = channels.ToDictionary(channel => channel.Service);
    private readonly Channel<bool> _wakes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <inheritdoc />
    public void Wake() => _wakes.Writer.TryWrite(true);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_channels.Count == 0)
            return;

        try
        {
            await foreach (var _ in _wakes.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
                await TrySendDueAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The application stops. An exception here would count as a failed stop of the host.
        }
    }

    private async Task TrySendDueAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SendDueAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Sending notifications to closed applications failed");
        }
    }

    private async Task SendDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var notifications = scope.ServiceProvider.GetRequiredService<TContext>().Set<Notification>();
        var now = clock.GetUtcNow();
        var oldest = now.AddHours(-LatestHours);

        var due = await notifications.AsNoTracking()
            .Include(notification => notification.Translations)
            .Include(notification => notification.Recipients.Where(recipient => recipient.Notification.Audience == NotificationAudiences.User))
            .AsSplitQuery()
            .Where(NotificationExtensions.IsNotOver(now))
            .Where(notification => notification.PushedAt == null && notification.StartsAt <= now && notification.StartsAt > oldest)
            .OrderBy(notification => notification.StartsAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var notification in due)
        {
            var claimed = await notifications
                .Where(row => row.NotificationId == notification.NotificationId && row.PushedAt == null && row.WithdrawnAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PushedAt, now), cancellationToken).ConfigureAwait(false);

            if (claimed == 1)
                await SendToDevicesAsync(notification, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SendToDevicesAsync(Notification notification, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var message = notification.ToMessage();

        var deviceIds = await SelectDevices(context.Set<NotificationDevice>().AsNoTracking(), notification)
            .Select(device => device.DeviceId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var page in deviceIds.Chunk(PageSize))
        {
            // Sending to many devices takes a while; a mistake can be withdrawn in the meantime.
            if (await context.Set<Notification>().AnyAsync(row => row.NotificationId == notification.NotificationId && row.WithdrawnAt != null, cancellationToken).ConfigureAwait(false))
                return;

            await SendPageAsync(context, notification.NotificationId, message, page, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SendPageAsync(TContext context, Guid notificationId, NotificationMessage message, Guid[] page, CancellationToken cancellationToken)
    {
        var devices = await context.Set<NotificationDevice>().AsNoTracking()
            .Where(device => page.Contains(device.DeviceId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var gone = new ConcurrentBag<Guid>();
        var accepted = 0;
        var now = clock.GetUtcNow();

        await Parallel.ForEachAsync(
            devices.Where(device => message.AppliesTo(device.Platform, device.Version, now)),
            new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellationToken },
            async (device, stopping) =>
            {
                switch (await SendAsync(device, message, now, stopping).ConfigureAwait(false))
                {
                    case PushResults.Accepted:
                        Interlocked.Increment(ref accepted);
                        break;

                    case PushResults.Gone:
                        gone.Add(device.DeviceId);
                        break;
                }
            }).ConfigureAwait(false);

        if (!gone.IsEmpty)
        {
            var goneIds = gone.ToArray();
            await context.Set<NotificationDevice>().Where(device => goneIds.Contains(device.DeviceId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }

        if (accepted > 0)
        {
            await context.Set<Notification>()
                .Where(row => row.NotificationId == notificationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PushedDevices, row => row.PushedDevices + accepted), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Sends to one device. A failure never stops the others.</summary>
    private async Task<PushResults> SendAsync(NotificationDevice device, NotificationMessage message, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!_channels.TryGetValue(device.Service, out var channel) || !channel.CanReach(device.Application) || CreateContent(message, device, now) is not { } content)
            return PushResults.Failed;

        try
        {
            return await channel.SendAsync(device, content, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "A notification could not be sent through {Service}", device.Service);
            return PushResults.Failed;
        }
    }

    private static IQueryable<NotificationDevice> SelectDevices(IQueryable<NotificationDevice> devices, Notification notification)
    {
        if (notification.Application is { } application)
            devices = devices.Where(device => device.Application == application);

        if (notification.Audience != NotificationAudiences.User)
            return devices;

        var userIds = notification.Recipients.Select(recipient => recipient.UserId).ToArray();
        return devices.Where(device => device.UserId != null && userIds.Contains(device.UserId.Value));
    }

    private static PushContent? CreateContent(NotificationMessage message, NotificationDevice device, DateTimeOffset now)
    {
        if (message.GetText(GetCulture(device.Language), out var language) is not { } text)
            return null;

        var timeToLive = TimeSpan.FromDays(LongestDays);
        if (message.EndsAt - now is { } left && left < timeToLive)
            timeToLive = left;

        return new PushContent(message.Id, text.Title, PushContent.Shorten(text.Body), language, timeToLive);
    }

    private static CultureInfo GetCulture(string language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
