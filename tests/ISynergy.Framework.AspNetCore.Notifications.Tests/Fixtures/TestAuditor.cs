using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

public sealed class TestAuditor(AuditTrail trail) : INotificationAuditor
{
    public Task RecordAsync(NotificationChange change, CancellationToken cancellationToken = default)
    {
        if (trail.Refuses)
            throw new InvalidOperationException("This administrator lost the rights.");

        trail.Changes.Add(change);
        return Task.CompletedTask;
    }
}
