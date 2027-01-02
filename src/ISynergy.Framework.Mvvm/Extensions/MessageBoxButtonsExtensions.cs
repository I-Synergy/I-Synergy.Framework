using ISynergy.Framework.Mvvm.Enumerations;

namespace ISynergy.Framework.Mvvm.Extensions;

/// <summary>
/// Extensions for the <see cref="MessageBoxButtons"/> type.
/// </summary>
public static class MessageBoxButtonsExtensions
{
    /// <summary>
    /// Checks that a default answer belongs to one of the buttons, so that a mistake does not silently leave another
    /// answer, such as "Yes" on a question about deleting, as the default.
    /// </summary>
    /// <param name="buttons">The buttons of the message box.</param>
    /// <param name="defaultResult">The default answer; <see cref="MessageBoxResults.None"/> is always allowed.</param>
    /// <exception cref="ArgumentException"><paramref name="buttons"/> has no button for <paramref name="defaultResult"/>.</exception>
    public static void EnsureOffers(this MessageBoxButtons buttons, MessageBoxResults defaultResult)
    {
        var offered = (buttons, defaultResult) switch
        {
            (_, MessageBoxResults.None) => true,
            (MessageBoxButtons.OK or MessageBoxButtons.OKCancel, MessageBoxResults.OK) => true,
            (MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel, MessageBoxResults.Yes or MessageBoxResults.No) => true,
            (MessageBoxButtons.OKCancel or MessageBoxButtons.YesNoCancel, MessageBoxResults.Cancel) => true,
            _ => false
        };

        if (!offered)
            throw new ArgumentException($"A message box with the buttons {buttons} has no button for the default answer {defaultResult}.", nameof(defaultResult));
    }
}
