namespace ISynergy.Framework.Notifications.Enumerations;

/// <summary>
/// The extra button of a notification.
/// </summary>
/// <remarks>Values are explicit because they are stored and sent; never renumber them.</remarks>
public enum NotificationActions
{
    /// <summary>No extra button.</summary>
    None = 0,

    /// <summary>Opens the page of the application in its store. A web application loads its newest version instead.</summary>
    Update = 1,

    /// <summary>Opens a web page.</summary>
    Link = 2
}
