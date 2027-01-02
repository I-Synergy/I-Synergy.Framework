using ISynergy.Framework.Notifications;
using System.Text;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// What a device shows.
/// </summary>
/// <param name="NotificationId">The notification.</param>
/// <param name="Title">The title.</param>
/// <param name="Body">The text.</param>
/// <param name="Language">The language of the text.</param>
/// <param name="TimeToLive">How long a service keeps trying to reach a device that is off.</param>
internal sealed record PushContent(Guid NotificationId, string Title, string Body, string Language, TimeSpan TimeToLive)
{
    /// <summary>
    /// The longest text. Every service takes about 4 kB, and a device shows a few lines; the whole text is in the application.
    /// </summary>
    public const int LongestBody = 400;

    /// <summary>Gets the identifier without punctuation, for services that limit its length.</summary>
    public string Tag => NotificationTags.For(NotificationId);

    /// <summary>Shortens a text, without cutting a character in two.</summary>
    public static string Shorten(string text)
    {
        if (text.Length <= LongestBody)
            return text;

        var end = LongestBody - 1;
        if (char.IsHighSurrogate(text[end - 1]))
            end--;

        return new StringBuilder(text, 0, end, LongestBody).ToString().TrimEnd() + "\u2026";
    }
}
