namespace ISynergy.Framework.AspNetCore.Notifications.Enumerations;

/// <summary>
/// Why a notification cannot be sent.
/// </summary>
public enum NotificationErrors
{
    /// <summary>The text in English is missing.</summary>
    EnglishRequired,

    /// <summary>A language has a title without a message, or a message without a title.</summary>
    TextIncomplete,

    /// <summary>A title or message is too long.</summary>
    TextTooLong,

    /// <summary>A language is not one of the configured languages.</summary>
    LanguageUnknown,

    /// <summary>No application was chosen, or it does not exist.</summary>
    ApplicationUnknown,

    /// <summary>No user was chosen, or the user does not exist.</summary>
    UserUnknown,

    /// <summary>No platform was chosen.</summary>
    PlatformRequired,

    /// <summary>The version is not a version.</summary>
    VersionInvalid,

    /// <summary>A version only means something for one application.</summary>
    VersionNeedsApplication,

    /// <summary>The end lies before the start or in the past.</summary>
    PeriodInvalid,

    /// <summary>The page of the extra button is not an https address on one of the allowed websites.</summary>
    LinkNotAllowed
}
