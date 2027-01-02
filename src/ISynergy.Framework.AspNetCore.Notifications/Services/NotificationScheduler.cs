using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Tells the applications about a notification at the moment it starts, and removes notifications that ended long ago.
/// </summary>
/// <typeparam name="TContext">The database context that holds the tables.</typeparam>
internal sealed class NotificationScheduler<TContext>(
    IServiceScopeFactory scopes,
    NotificationBroadcaster broadcaster,
    INotificationPusher pusher,
    NotificationServerOptions options,
    TimeProvider clock,
    ILogger<NotificationScheduler<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    /// <summary>The longest time between two looks at the database, in hours.</summary>
    private const int LongestWaitHours = 1;

    private const int CleanupIntervalDays = 1;

    private readonly SemaphoreSlim _rescheduled = new(0);

    /// <summary>Looks again which notification starts next.</summary>
    public void Reschedule() => _rescheduled.Release();

    /// <inheritdoc />
    public override void Dispose()
    {
        _rescheduled.Dispose();
        base.Dispose();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Give the application its start first.
        await Task.Yield();

        var signalledUntil = clock.GetUtcNow();
        var nextCleanup = clock.GetUtcNow();

        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = TimeSpan.FromHours(LongestWaitHours);

            try
            {
                var now = clock.GetUtcNow();
                wait = await SignalStartedAsync(signalledUntil, now, stoppingToken).ConfigureAwait(false);
                signalledUntil = now;
                pusher.Wake();

                if (now >= nextCleanup)
                {
                    await CleanUpAsync(now, stoppingToken).ConfigureAwait(false);
                    nextCleanup = now.AddDays(CleanupIntervalDays);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // The database can be away for a while, for example during a release. Applications refresh by themselves.
                logger.LogWarning(exception, "The scheduled notifications could not be read; trying again in an hour or after the next change");
            }
            catch (OperationCanceledException)
            {
                // The application stops. An exception here would count as a failed stop of the host.
                return;
            }

            await WaitAsync(wait, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Signals what started since the last time, and gets how long to wait for the next one.</summary>
    private async Task<TimeSpan> SignalStartedAsync(DateTimeOffset since, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var scheduled = scope.ServiceProvider.GetRequiredService<TContext>().Set<Notification>().AsNoTracking()
            .Where(notification => notification.WithdrawnAt == null);

        var started = await scheduled
            .Include(notification => notification.Recipients.Where(recipient => recipient.Notification.Audience == NotificationAudiences.User))
            .Where(notification => notification.StartsAt > since && notification.StartsAt <= now && notification.CreatedAt < notification.StartsAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var notification in started)
            await broadcaster.SignalAsync(notification).ConfigureAwait(false);

        var next = await scheduled
            .Where(notification => notification.StartsAt > now)
            .OrderBy(notification => notification.StartsAt)
            .Select(notification => (DateTimeOffset?)notification.StartsAt)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return next is { } start && start - now < TimeSpan.FromHours(LongestWaitHours) ? start - now : TimeSpan.FromHours(LongestWaitHours);
    }

    /// <summary>
    /// Removes what ended or was withdrawn longer ago than the retention period, notifications for a user who no longer
    /// exists, and devices on which the application was not opened for that long.
    /// </summary>
    private async Task CleanUpAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var limit = now - options.RetentionPeriod;

        var context = scope.ServiceProvider.GetRequiredService<TContext>();

        await context.Set<NotificationDevice>()
            .Where(device => device.SeenAt < limit)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        var removed = await context.Set<Notification>()
            .Where(notification => notification.WithdrawnAt < limit
                || notification.EndsAt < limit
                || (notification.Audience == NotificationAudiences.User && !notification.Recipients.Any()))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        if (removed > 0)
            logger.LogInformation("Removed {Count} notifications that ended before {Limit}", removed, limit);
    }

    private async Task WaitAsync(TimeSpan wait, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(wait > TimeSpan.Zero ? wait : TimeSpan.FromMilliseconds(1), clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

        try
        {
            await _rescheduled.WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The next notification starts, or the application stops; the loop decides.
        }
    }
}
