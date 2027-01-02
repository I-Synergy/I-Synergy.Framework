using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// A notification while it is being written.
/// </summary>
public sealed class NotificationDraft
{
    /// <summary>Gets or sets who receives it.</summary>
    public NotificationAudiences Audience { get; set; } = NotificationAudiences.Application;

    /// <summary>Gets or sets the code of the application.</summary>
    public string? Application { get; set; }

    /// <summary>Gets or sets the user.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Gets the texts by two-letter language code. English is required.</summary>
    public Dictionary<string, NotificationDraftText> Texts { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets or sets the platforms.</summary>
    public NotificationPlatforms Platforms { get; set; } = NotificationPlatforms.All;

    /// <summary>Gets or sets the version from which it no longer applies.</summary>
    public string? OlderThanVersion { get; set; }

    /// <summary>Gets or sets the extra button.</summary>
    public NotificationActions Action { get; set; }

    /// <summary>Gets or sets the page the extra button opens.</summary>
    public string? ActionUrl { get; set; }

    /// <summary>Gets or sets from when it is shown; <see langword="null"/> for now.</summary>
    public DateTimeOffset? StartsAt { get; set; }

    /// <summary>Gets or sets until when it is shown; <see langword="null"/> for no end.</summary>
    public DateTimeOffset? EndsAt { get; set; }
}
