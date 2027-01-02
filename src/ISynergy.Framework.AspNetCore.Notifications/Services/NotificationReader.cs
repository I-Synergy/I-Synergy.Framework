using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.EntityFrameworkCore;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Reads and confirms notifications in the database of the application.
/// </summary>
/// <typeparam name="TContext">The database context that holds the tables.</typeparam>
internal sealed class NotificationReader<TContext>(TContext context, PublicNotificationCache cache, TimeProvider clock) : INotificationReader
    where TContext : DbContext
{
    /// <inheritdoc />
    public async Task<NotificationList> GetPublicAsync(string? application, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var notifications = await cache.GetAsync(LoadPublicAsync, cancellationToken).ConfigureAwait(false);

        return new NotificationList(
        [
            .. notifications
                .Where(notification => notification.StartsAt <= now && (notification.EndsAt is null || notification.EndsAt > now))
                .Where(notification => notification.Audience == NotificationAudiences.Everyone
                    || string.Equals(notification.Application, application, StringComparison.OrdinalIgnoreCase))
                .Select(notification => notification.ToMessage())
        ]);
    }

    /// <inheritdoc />
    public async Task<PersonalNotificationList> GetPersonalAsync(Guid userId, string? application, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var open = context.Set<Notification>().AsNoTracking()
            .Where(NotificationExtensions.IsNotOver(now))
            .Where(notification => notification.StartsAt <= now);

        var messages = await open
            .Include(notification => notification.Translations)
            .Where(notification => notification.Audience == NotificationAudiences.User)
            .Where(notification => notification.Application == null || notification.Application == application)
            .Where(notification => notification.Recipients.Any(recipient => recipient.UserId == userId && recipient.ConfirmedAt == null))
            .OrderBy(notification => notification.StartsAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var confirmed = await open
            .Where(notification => notification.Audience != NotificationAudiences.User)
            .Where(notification => notification.Recipients.Any(recipient => recipient.UserId == userId && recipient.ConfirmedAt != null))
            .Select(notification => notification.NotificationId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new PersonalNotificationList([.. messages.Select(notification => notification.ToMessage())], confirmed);
    }

    /// <inheritdoc />
    public async Task<bool> ConfirmAsync(Guid notificationId, Guid? userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var audience = await context.Set<Notification>().AsNoTracking()
            .Where(notification => notification.NotificationId == notificationId && notification.WithdrawnAt == null && notification.StartsAt <= now)
            .Select(notification => (NotificationAudiences?)notification.Audience)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return (audience, userId) switch
        {
            (null, _) or (NotificationAudiences.User, null) => false,
            (_, null) => await CountAsync(notificationId, cancellationToken).ConfigureAwait(false),
            (_, { } id) => await ConfirmByNameAsync(notificationId, id, audience != NotificationAudiences.User, now, cancellationToken).ConfigureAwait(false)
        };
    }

    private async Task<bool> CountAsync(Guid notificationId, CancellationToken cancellationToken) =>
        await context.Set<Notification>()
            .Where(notification => notification.NotificationId == notificationId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(notification => notification.AnonymousConfirmations, notification => notification.AnonymousConfirmations + 1),
                cancellationToken).ConfigureAwait(false) > 0;

    /// <summary>Confirms for a user. The first confirmation counts; repeating it changes nothing.</summary>
    private async Task<bool> ConfirmByNameAsync(Guid notificationId, Guid userId, bool isPublic, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var recipients = context.Set<NotificationRecipient>();
        var recipient = await recipients
            .FirstOrDefaultAsync(row => row.NotificationId == notificationId && row.UserId == userId, cancellationToken).ConfigureAwait(false);

        if (recipient is null)
        {
            if (!isPublic)
                return false;

            recipient = new NotificationRecipient { NotificationId = notificationId, UserId = userId };
            recipients.Add(recipient);
        }

        if (recipient.ConfirmedAt is not null)
            return true;

        recipient.ConfirmedAt = now;

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException)
        {
            // Either another device of the user was first, or the account or the notification was just deleted.
            context.Entry(recipient).State = EntityState.Detached;

            return await recipients.AsNoTracking()
                .AnyAsync(row => row.NotificationId == notificationId && row.UserId == userId && row.ConfirmedAt != null, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<IReadOnlyList<Notification>> LoadPublicAsync(CancellationToken cancellationToken) =>
        await context.Set<Notification>().AsNoTracking()
            .Include(notification => notification.Translations)
            .Where(NotificationExtensions.IsNotOver(clock.GetUtcNow()))
            .Where(notification => notification.Audience != NotificationAudiences.User)
            .OrderBy(notification => notification.StartsAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
}
