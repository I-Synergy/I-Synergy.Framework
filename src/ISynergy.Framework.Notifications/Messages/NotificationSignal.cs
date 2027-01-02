namespace ISynergy.Framework.Notifications.Messages;

/// <summary>
/// Tells a connected application that its notifications changed. It holds no content: the application fetches the list,
/// so a signal that gets lost never loses a notification.
/// </summary>
/// <param name="Version">Changes with every signal. The client adds it to its request, so that no cache answers it with an older list.</param>
public sealed record NotificationSignal(string Version)
{
    /// <summary>The name of the event on the hub.</summary>
    public const string EventName = "NotificationsChanged";
}
