using DymoSDK.Interfaces;

namespace ISynergy.Framework.Printer.Label.Dymo.Services;

/// <summary>
/// Sends a loaded label to the Dymo printer. Separates the printer hardware call from the label service so that the
/// service can be tested without a printer.
/// </summary>
internal interface IDymoPrinterGateway
{
    /// <summary>
    /// Prints the label on the first installed Dymo printer.
    /// </summary>
    /// <param name="label">The label to print.</param>
    /// <param name="copies">The number of copies.</param>
    /// <returns>A task that completes when the label has been sent.</returns>
    /// <exception cref="NotSupportedException">Thrown when no Dymo label printer is installed.</exception>
    Task PrintAsync(IDymoLabel label, int copies);
}
