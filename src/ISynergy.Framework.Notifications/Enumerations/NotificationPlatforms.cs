namespace ISynergy.Framework.Notifications.Enumerations;

/// <summary>
/// The platforms a notification is meant for.
/// </summary>
/// <remarks>Values are explicit because they are stored and sent; never renumber them.</remarks>
[Flags]
public enum NotificationPlatforms
{
    /// <summary>No platform.</summary>
    None = 0,

    /// <summary>Android phones and tablets.</summary>
    Android = 1,

    /// <summary>iPhone and iPad.</summary>
    iOS = 2,

    /// <summary>Mac.</summary>
    MacCatalyst = 4,

    /// <summary>Windows.</summary>
    Windows = 8,

    /// <summary>The web application in a browser.</summary>
    Web = 16,

    /// <summary>Every platform.</summary>
    All = Android | iOS | MacCatalyst | Windows | Web
}
