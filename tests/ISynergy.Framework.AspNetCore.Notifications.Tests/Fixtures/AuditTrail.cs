using ISynergy.Framework.AspNetCore.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

public sealed class AuditTrail
{
    public List<NotificationChange> Changes { get; } = [];

    public bool Refuses { get; set; }
}
