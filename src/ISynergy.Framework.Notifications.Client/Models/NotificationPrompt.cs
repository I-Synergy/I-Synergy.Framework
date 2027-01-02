using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.Notifications.Client.Models;

/// <summary>
/// A notification ready to be shown: one language, with the buttons it gets.
/// </summary>
public sealed record NotificationPrompt
{
    /// <summary>Gets the identifier of the notification.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the title.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the message itself, as plain text.</summary>
    public required string Body { get; init; }

    /// <summary>Gets the language of the title and the message, which can differ from the language of the application.</summary>
    public required string Language { get; init; }

    /// <summary>Gets a value indicating whether the title and the message are read from right to left.</summary>
    public bool IsRightToLeft { get; init; }

    /// <summary>Gets the extra button; <see cref="NotificationActions.None"/> when it is left out.</summary>
    public NotificationActions Action { get; init; }

    /// <summary>Gets the page the extra button opens; <see langword="null"/> when the application loads its newest version.</summary>
    public Uri? ActionUrl { get; init; }

    /// <summary>Gets the texts of the buttons.</summary>
    public required NotificationLabels Labels { get; init; }
}
