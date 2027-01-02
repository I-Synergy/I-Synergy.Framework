namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// Receives the notifications of the application and shows them. The registration for MAUI and for Blazor starts it, so
/// an application normally does not call it.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Starts receiving and returns at once. Every notification that was snoozed shows again, because the application was
    /// just opened. Starting twice has no effect.
    /// </summary>
    void Start();

    /// <summary>
    /// Tells that the user returned to the application after a while: snoozed notifications show again.
    /// </summary>
    void Reopened();

    /// <summary>
    /// Fetches the lists now, for example directly after signing in.
    /// </summary>
    void Refresh();
}
