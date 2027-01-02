using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.AspNetCore.Notifications.Entities;

/// <summary>
/// An installation of an application that receives notifications while it is closed.
/// </summary>
public class NotificationDevice
{
    /// <summary>Gets or sets the identifier, made by the application.</summary>
    public Guid DeviceId { get; set; }

    /// <summary>Gets or sets the code of the application.</summary>
    public string Application { get; set; } = string.Empty;

    /// <summary>Gets or sets the signed-in user; <see langword="null"/> when nobody is signed in.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Gets or sets the push service.</summary>
    public NotificationPushServices Service { get; set; }

    /// <summary>Gets or sets the token or address that the push service gave out.</summary>
    public string Address { get; set; } = string.Empty;

    /// <summary>Gets or sets the SHA-256 of the address, because the address itself is too long for an index.</summary>
    public string AddressHash { get; set; } = string.Empty;

    /// <summary>Gets or sets the public key of a browser.</summary>
    public string? PublicKey { get; set; }

    /// <summary>Gets or sets the secret of a browser.</summary>
    public string? Secret { get; set; }

    /// <summary>Gets or sets the platform.</summary>
    public NotificationPlatforms Platform { get; set; }

    /// <summary>Gets or sets the version of the application.</summary>
    public string? Version { get; set; }

    /// <summary>Gets or sets the two-letter language of the application.</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Gets or sets when the application registered last. It does so regularly while it is in use.</summary>
    public DateTimeOffset SeenAt { get; set; }
}
