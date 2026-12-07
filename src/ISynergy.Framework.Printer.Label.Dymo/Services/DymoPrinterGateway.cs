using DymoSDK.Implementations;
using DymoSDK.Interfaces;

namespace ISynergy.Framework.Printer.Label.Dymo.Services;

/// <summary>
/// Prints through the DYMO SDK on the first installed Dymo printer.
/// </summary>
internal sealed class DymoPrinterGateway : IDymoPrinterGateway
{
    /// <inheritdoc />
    public async Task PrintAsync(IDymoLabel label, int copies)
    {
        var printers = DymoPrinter.Instance.GetPrinters();

        if (!printers.Any() || printers.First() is not { } printer)
            throw new NotSupportedException("There is no Dymo label printer installed.");

        if (printer.Name.Contains("Twin Turbo"))
            await DymoPrinter.Instance.PrintLabel(label, printer.Name, copies, rollSelected: 0);
        else
            await DymoPrinter.Instance.PrintLabel(label, printer.Name, copies);
    }
}
