using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// A sent notification with its state.
/// </summary>
/// <param name="Message">The notification.</param>
/// <param name="Application">The code of the application, if it is meant for one.</param>
/// <param name="Status">The state at this moment.</param>
/// <param name="ConfirmedByName">How many signed-in users confirmed it.</param>
/// <param name="ConfirmedAnonymously">About how many others confirmed it.</param>
/// <param name="PushedDevices">To how many devices it was sent as a notification of the system.</param>
public sealed record NotificationOverview(
    NotificationMessage Message,
    string? Application,
    NotificationStatus Status,
    int ConfirmedByName,
    int ConfirmedAnonymously,
    int PushedDevices);
