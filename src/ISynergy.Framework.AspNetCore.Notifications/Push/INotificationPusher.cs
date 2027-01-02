namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Sends to closed applications, in the background.
/// </summary>
internal interface INotificationPusher
{
    /// <summary>Looks whether a notification is to be sent.</summary>
    void Wake();
}
