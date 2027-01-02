using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using Microsoft.EntityFrameworkCore;

namespace ISynergy.Framework.Skills.Notifications.Examples;

#region notifications.server.audiences
public sealed class AppAudiences(AppDbContext context) : INotificationAudienceProvider
{
    public Task<IReadOnlyList<NotificationApplication>> GetApplicationsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NotificationApplication>>([new("my-app", "My App")]);

    public Task<NotificationUser?> FindUserAsync(string search, CancellationToken cancellationToken = default) =>
        context.Users
            .Where(user => user.Email == search)
            .Select(user => new NotificationUser(user.Id, user.Email))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationUser>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        await context.Users
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new NotificationUser(user.Id, user.Email))
            .ToListAsync(cancellationToken);
}
#endregion
