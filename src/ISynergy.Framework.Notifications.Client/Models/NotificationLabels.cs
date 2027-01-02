using ISynergy.Framework.Notifications.Enumerations;
using System.Globalization;

namespace ISynergy.Framework.Notifications.Client.Models;

/// <summary>
/// The texts of the buttons of a notification, in the language of the application.
/// </summary>
/// <param name="Confirm">The button that confirms the notification.</param>
/// <param name="Later">The button that offers the reminders.</param>
/// <param name="InAnHour">The reminder in an hour.</param>
/// <param name="InADay">The reminder in a day.</param>
/// <param name="Update">The button that opens the store.</param>
/// <param name="Open">The button that opens a web page.</param>
/// <remarks>
/// The texts are in code and not in satellite assemblies, because a Blazor WebAssembly application only downloads the
/// satellites of the language it starts with, and a trimmed application can lose them.
/// </remarks>
public sealed record NotificationLabels(string Confirm, string Later, string InAnHour, string InADay, string Update, string Open)
{
    private static readonly NotificationLabels English = new("OK", "Later", "Remind me in an hour", "Remind me in a day", "Update", "Open");

    private static readonly Dictionary<string, NotificationLabels> Translations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = English,
        ["nl"] = new("OK", "Later", "Over een uur herinneren", "Over een dag herinneren", "Bijwerken", "Openen"),
        ["de"] = new("OK", "Später", "In einer Stunde erinnern", "In einem Tag erinnern", "Aktualisieren", "Öffnen"),
        ["fr"] = new("OK", "Plus tard", "Me le rappeler dans une heure", "Me le rappeler dans un jour", "Mettre à jour", "Ouvrir"),
        ["es"] = new("Aceptar", "Más tarde", "Recordármelo en una hora", "Recordármelo en un día", "Actualizar", "Abrir"),
        ["ar"] = new("موافق", "لاحقًا", "ذكّرني بعد ساعة", "ذكّرني بعد يوم", "تحديث", "فتح")
    };

    /// <summary>
    /// Gets the texts in the language of a culture, or in English when that language is not available.
    /// </summary>
    /// <param name="culture">The culture.</param>
    /// <returns>The texts.</returns>
    public static NotificationLabels For(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return Translations.GetValueOrDefault(culture.TwoLetterISOLanguageName, English);
    }

    /// <summary>
    /// Gets the text of the extra button.
    /// </summary>
    /// <param name="action">The extra button.</param>
    /// <returns>The text; empty for <see cref="NotificationActions.None"/>.</returns>
    public string ForAction(NotificationActions action) => action switch
    {
        NotificationActions.Update => Update,
        NotificationActions.Link => Open,
        _ => string.Empty
    };
}
