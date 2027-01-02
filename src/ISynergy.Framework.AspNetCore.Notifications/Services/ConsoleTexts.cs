using System.Globalization;
using System.Resources;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// The texts of the console, in the language of the administrator.
/// </summary>
internal static class ConsoleTexts
{
    private static readonly ResourceManager Resources = new("ISynergy.Framework.AspNetCore.Notifications.Properties.ConsoleTexts", typeof(ConsoleTexts).Assembly);

    /// <summary>Gets a text.</summary>
    /// <param name="key">The name of the text.</param>
    /// <returns>The text, or the name when it does not exist.</returns>
    public static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    /// <summary>Gets a text with values in it.</summary>
    /// <param name="key">The name of the text.</param>
    /// <param name="values">The values.</param>
    /// <returns>The text.</returns>
    public static string Format(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, Get(key), values);
}
