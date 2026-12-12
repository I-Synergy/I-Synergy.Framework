using ISynergy.Framework.Core.Messages.Base;
using System.Globalization;

namespace ISynergy.Framework.Core.Messages;

/// <summary>
/// Sent through the messenger after a runtime language change is complete: the new culture is effective
/// on the calling (UI) thread and the localized strings have been refreshed.
/// The <see cref="BaseMessage{T}.Content"/> carries the new <see cref="CultureInfo"/>.
/// </summary>
/// <remarks>
/// View models that hold data loaded in the current language (text fetched from an API, cached lists,
/// formatted counts) should subscribe to this message and reload that data.
/// </remarks>
public sealed class LanguageChangedMessage : BaseMessage<CultureInfo>
{
    public LanguageChangedMessage(CultureInfo culture)
        : base(culture)
    {
    }
}
