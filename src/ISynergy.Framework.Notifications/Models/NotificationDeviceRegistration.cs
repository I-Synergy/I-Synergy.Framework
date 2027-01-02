using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// What an application tells the server to receive notifications while it is closed.
/// </summary>
public sealed record NotificationDeviceRegistration
{
    /// <summary>Gets the identifier that the application made for this installation. It says nothing about the device.</summary>
    public required Guid DeviceId { get; init; }

    /// <summary>Gets where the device is reached.</summary>
    public required NotificationAddress Address { get; init; }

    /// <summary>Gets the platform the application runs on.</summary>
    public NotificationPlatforms Platform { get; init; }

    /// <summary>Gets the version of the application.</summary>
    public string? Version { get; init; }

    /// <summary>Gets the two-letter language of the application, in which the notification is written.</summary>
    public string Language { get; init; } = NotificationMessage.FallbackLanguage;
}
