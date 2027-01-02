using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Sends and follows notifications. Every call has a scope of its own, because a Blazor Server page lives much longer
/// than a database context should.
/// </summary>
/// <typeparam name="TContext">The database context that holds the tables.</typeparam>
internal sealed class NotificationManager<TContext>(
    IServiceScopeFactory scopes,
    PublicNotificationCache cache,
    NotificationBroadcaster broadcaster,
    NotificationScheduler<TContext> scheduler,
    INotificationPusher pusher,
    TimeProvider clock) : INotificationManager
    where TContext : DbContext
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationOverview>> GetNotificationsAsync(int count = 100, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var now = clock.GetUtcNow();

        var rows = await context.Set<Notification>().AsNoTracking()
            .OrderByDescending(notification => notification.CreatedAt)
            .Take(count)
            .Include(notification => notification.Translations)
            .Select(notification => new
            {
                Notification = notification,
                Confirmed = notification.Recipients.Count(recipient => recipient.ConfirmedAt != null)
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return
        [
            .. rows.Select(row => new NotificationOverview(
                row.Notification.ToMessage(),
                row.Notification.Application,
                row.Notification.GetStatus(now),
                row.Confirmed,
                row.Notification.AnonymousConfirmations,
                row.Notification.PushedDevices))
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationConfirmation>> GetConfirmationsAsync(Guid notificationId, int count = 200, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();

        var recipients = await context.Set<NotificationRecipient>().AsNoTracking()
            .Where(recipient => recipient.NotificationId == notificationId)
            .OrderByDescending(recipient => recipient.ConfirmedAt)
            .Take(count)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (recipients.Count == 0)
            return [];

        var users = await scope.ServiceProvider.GetRequiredService<INotificationAudienceProvider>()
            .GetUsersAsync([.. recipients.Select(recipient => recipient.UserId)], cancellationToken).ConfigureAwait(false);
        var names = users.ToDictionary(user => user.UserId, user => user.Name);

        return
        [
            .. recipients.Select(recipient => new NotificationConfirmation(
                recipient.UserId,
                names.GetValueOrDefault(recipient.UserId),
                recipient.ConfirmedAt))
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationApplication>> GetApplicationsAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INotificationAudienceProvider>().GetApplicationsAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<NotificationUser?> FindUserAsync(string search, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(search))
            return null;

        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INotificationAudienceProvider>().FindUserAsync(search.Trim(), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationErrors>> ValidateAsync(NotificationDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationDraftValidator>().ValidateAsync(draft, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<NotificationSendResult> SendAsync(NotificationDraft draft, NotificationAdministrator administrator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(administrator);

        await using var scope = scopes.CreateAsyncScope();
        var errors = await scope.ServiceProvider.GetRequiredService<NotificationDraftValidator>().ValidateAsync(draft, cancellationToken).ConfigureAwait(false);

        if (errors.Count > 0)
            return new NotificationSendResult(null, errors);

        var notification = CreateNotification(draft);
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        context.Set<Notification>().Add(notification);

        await RecordAsync(scope.ServiceProvider, notification, isWithdrawal: false, administrator, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        cache.Invalidate();

        // The scheduler tells the applications about a notification that starts later.
        if (notification.StartsAt > clock.GetUtcNow())
        {
            scheduler.Reschedule();
        }
        else
        {
            await broadcaster.SignalAsync(notification).ConfigureAwait(false);
            pusher.Wake();
        }

        return new NotificationSendResult(notification.NotificationId, []);
    }

    /// <inheritdoc />
    public async Task<bool> WithdrawAsync(Guid notificationId, NotificationAdministrator administrator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(administrator);

        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var notification = await context.Set<Notification>()
            .Include(row => row.Recipients.Where(recipient => recipient.Notification.Audience == NotificationAudiences.User))
            .FirstOrDefaultAsync(row => row.NotificationId == notificationId && row.WithdrawnAt == null, cancellationToken).ConfigureAwait(false);

        if (notification is null)
            return false;

        notification.WithdrawnAt = clock.GetUtcNow();

        await RecordAsync(scope.ServiceProvider, notification, isWithdrawal: true, administrator, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        cache.Invalidate();
        await broadcaster.SignalAsync(notification).ConfigureAwait(false);

        return true;
    }

    private Notification CreateNotification(NotificationDraft draft)
    {
        var now = clock.GetUtcNow();
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(),
            Audience = draft.Audience,
            Application = draft.Audience == NotificationAudiences.Everyone || string.IsNullOrWhiteSpace(draft.Application) ? null : draft.Application,
            Platforms = draft.Platforms & NotificationPlatforms.All,
            OlderThanVersion = string.IsNullOrWhiteSpace(draft.OlderThanVersion) ? null : draft.OlderThanVersion.Trim(),
            Action = draft.Action,
            ActionUrl = draft.Action == NotificationActions.Link ? draft.ActionUrl : null,
            CreatedAt = now,
            StartsAt = draft.StartsAt > now ? draft.StartsAt.Value : now,
            EndsAt = draft.EndsAt
        };

        foreach (var (language, text) in draft.Texts.Where(text => !text.Value.IsEmpty))
        {
            notification.Translations.Add(new NotificationTranslation
            {
                NotificationId = notification.NotificationId,
                Language = language.ToLowerInvariant(),
                Title = text.Title.Trim(),
                Body = text.Body.Trim()
            });
        }

        if (draft is { Audience: NotificationAudiences.User, UserId: { } userId })
            notification.Recipients.Add(new NotificationRecipient { NotificationId = notification.NotificationId, UserId = userId });

        return notification;
    }

    private static async Task RecordAsync(
        IServiceProvider services,
        Notification notification,
        bool isWithdrawal,
        NotificationAdministrator administrator,
        CancellationToken cancellationToken)
    {
        if (services.GetService<INotificationAuditor>() is not { } auditor)
            return;

        var change = new NotificationChange(
            notification.NotificationId,
            isWithdrawal,
            notification.Audience,
            notification.Application,
            notification.Audience == NotificationAudiences.User ? notification.Recipients.FirstOrDefault()?.UserId : null,
            administrator);

        await auditor.RecordAsync(change, cancellationToken).ConfigureAwait(false);
    }
}
