namespace ISynergy.Framework.AspNetCore.Notifications.Enumerations;

/// <summary>
/// The state of a notification.
/// </summary>
public enum NotificationStatus
{
    /// <summary>It is shown from a later moment.</summary>
    Scheduled,

    /// <summary>It is shown now.</summary>
    Active,

    /// <summary>Its period is over.</summary>
    Ended,

    /// <summary>An administrator withdrew it.</summary>
    Withdrawn
}
