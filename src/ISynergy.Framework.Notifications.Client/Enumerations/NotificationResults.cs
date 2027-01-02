namespace ISynergy.Framework.Notifications.Client.Enumerations;

/// <summary>
/// What the user did with a notification.
/// </summary>
public enum NotificationResults
{
    /// <summary>Nothing: the pop-up disappeared without an answer, for example because the page behind it changed. It is shown again.</summary>
    None,

    /// <summary>Pressed OK.</summary>
    Confirmed,

    /// <summary>Chose to be reminded in an hour.</summary>
    SnoozedForAnHour,

    /// <summary>Chose to be reminded in a day.</summary>
    SnoozedForADay,

    /// <summary>Pressed the extra button, and the page was opened.</summary>
    ActionOpened
}
