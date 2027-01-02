namespace ISynergy.Framework.Notifications.Messages;

/// <summary>
/// Tells a connected application that its notifications changed. It holds no content: the application fetches the list,
/// so a signal that gets lost never loses a notification.
/// </summary>
public sealed record NotificationSignal
{
    /// <summary>The name of the event on the hub.</summary>
    public const string EventName = "NotificationsChanged";
}
