using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Messages;
using ISynergy.Framework.Globalization.Services;
using System.Globalization;

namespace ISynergy.Framework.Globalization.Extensions;

/// <summary>
/// Centralized culture management. Applies a <see cref="CultureInfo"/> as the
/// process-wide default so every new thread inherits the correct culture and
/// number/currency formatting.
/// </summary>
/// <remarks>
/// Platform UI projects must additionally set <see cref="CultureInfo.CurrentCulture"/>
/// and <see cref="CultureInfo.CurrentUICulture"/> on their dispatcher thread — those
/// are per-thread and must be applied on the already-running UI thread.
/// </remarks>
public static class CultureInfoExtensions
{
    /// <summary>
    /// Applies <paramref name="culture"/> as the process-wide default culture and refreshes
    /// localized strings so bound UI updates with the new language.
    /// </summary>
    /// <param name="culture">The culture to apply. Cloned internally so callers retain ownership.</param>
    /// <param name="configure">
    /// Optional callback to customize the cloned <see cref="CultureInfo"/> before it is applied
    /// (e.g. override <see cref="NumberFormatInfo.CurrencySymbol"/>).
    /// </param>
    public static CultureInfo ApplyCulture(this CultureInfo culture, Action<CultureInfo>? configure = null)
        => ApplyCulture(culture, null, configure);

    /// <summary>
    /// Applies <paramref name="culture"/> as the process-wide default culture and as the culture of the
    /// calling thread, refreshes localized strings, and then sends a <see cref="LanguageChangedMessage"/>.
    /// </summary>
    /// <param name="culture">The culture to apply. Cloned internally so callers retain ownership.</param>
    /// <param name="messenger">
    /// The messenger used to send <see cref="LanguageChangedMessage"/> once the new culture is effective.
    /// When <see langword="null"/> no message is sent.
    /// </param>
    /// <param name="configure">Optional callback to customize the cloned <see cref="CultureInfo"/>.</param>
    /// <remarks>
    /// Call this on the UI thread for a runtime language change: the per-thread cultures are set on the
    /// calling thread before the strings are refreshed, so bindings re-read the new language.
    /// </remarks>
    public static CultureInfo ApplyCulture(this CultureInfo culture, IMessengerService? messenger, Action<CultureInfo>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(culture);

        // Clone so the caller's instance is not mutated and we get a writable copy.
        culture = (CultureInfo)culture.Clone();

        configure?.Invoke(culture);

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        // The defaults above only reach threads created later; the running (UI) thread keeps its old
        // culture, and LanguageService reads CurrentUICulture. Set it before refreshing.
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        // Refresh localized strings so bound UI updates with new language
        LocalizedStrings.Default.Refresh();

        messenger?.Send(new LanguageChangedMessage(culture));

        return culture;
    }
}
