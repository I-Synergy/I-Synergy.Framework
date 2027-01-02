using ISynergy.Framework.Notifications.Enumerations;
using System.Globalization;

namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// A notification as an application receives it. It holds the text in every language, so the same answer suits every
/// user and can be kept in memory.
/// </summary>
public sealed record NotificationMessage
{
    /// <summary>The language that is shown when a text is missing in the language of the user.</summary>
    public const string FallbackLanguage = "en";

    /// <summary>Gets the identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets who receives the notification.</summary>
    public NotificationAudiences Audience { get; init; }

    /// <summary>Gets the texts by two-letter language code.</summary>
    public required IReadOnlyDictionary<string, NotificationText> Texts { get; init; }

    /// <summary>Gets the platforms the notification is meant for.</summary>
    public NotificationPlatforms Platforms { get; init; } = NotificationPlatforms.All;

    /// <summary>Gets the version from which the notification no longer applies; <see langword="null"/> for every version.</summary>
    public string? OlderThanVersion { get; init; }

    /// <summary>Gets the extra button.</summary>
    public NotificationActions Action { get; init; }

    /// <summary>Gets the page that <see cref="NotificationActions.Link"/> opens.</summary>
    public string? ActionUrl { get; init; }

    /// <summary>Gets the moment from which the notification is shown.</summary>
    public DateTimeOffset StartsAt { get; init; }

    /// <summary>Gets the moment until which the notification is shown; <see langword="null"/> when it has no end.</summary>
    public DateTimeOffset? EndsAt { get; init; }

    /// <summary>
    /// Gets the text in the language of <paramref name="culture"/>, or in <see cref="FallbackLanguage"/> when that
    /// language has no text.
    /// </summary>
    /// <param name="culture">The culture of the user.</param>
    /// <param name="language">The language of the returned text.</param>
    /// <returns>The text, or <see langword="null"/> when the notification has no text at all.</returns>
    public NotificationText? GetText(CultureInfo culture, out string language)
    {
        ArgumentNullException.ThrowIfNull(culture);

        language = culture.TwoLetterISOLanguageName;
        if (Texts.TryGetValue(language, out var text))
            return text;

        language = FallbackLanguage;
        if (Texts.TryGetValue(language, out text))
            return text;

        foreach (var (key, value) in Texts)
        {
            language = key;
            return value;
        }

        return null;
    }

    /// <summary>
    /// Determines whether the notification applies to an application on a platform, at a moment.
    /// </summary>
    /// <param name="platform">The platform the application runs on.</param>
    /// <param name="version">The version of the application. An unknown version never counts as too old.</param>
    /// <param name="now">The moment.</param>
    /// <returns><see langword="true"/> when the notification is to be shown.</returns>
    public bool AppliesTo(NotificationPlatforms platform, string? version, DateTimeOffset now) =>
        (Platforms & platform) != 0
        && StartsAt <= now
        && (EndsAt is null || EndsAt > now)
        && (string.IsNullOrWhiteSpace(OlderThanVersion) || NotificationVersion.IsOlder(version, OlderThanVersion));
}
