namespace ISynergy.Framework.Notifications.Enumerations;

/// <summary>
/// Who receives a notification.
/// </summary>
/// <remarks>Values are explicit because they are stored and sent; never renumber them.</remarks>
public enum NotificationAudiences
{
    /// <summary>Every user of every application, with or without an account.</summary>
    Everyone = 0,

    /// <summary>Every user of one application, with or without an account.</summary>
    Application = 1,

    /// <summary>One signed-in user.</summary>
    User = 2
}
