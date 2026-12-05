using DymoSDK.Implementations;
using DymoSDK.Interfaces;
using ISynergy.Framework.Printer.Label.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.Printer.Label.Dymo.Services;

/// <summary>
/// Label printer class.
/// </summary>
/// <remarks>
/// <para>
/// <strong>AOT/Trimming notice:</strong> The library does not claim Native AOT or trimming compatibility and has
/// not been run under either. The DYMO.Connect.SDK packages raise trim warnings (IL2026, IL2072, IL2075, IL2087,
/// IL2091, IL3000) for assembly loading (<c>Assembly.LoadFile</c>, <c>Assembly.LoadFrom</c>),
/// <c>Assembly.Location</c>, type scanning and reflection-based creation (<c>Activator.CreateInstance</c>).
/// Use this library in an application published without Native AOT.
/// </para>
/// </remarks>
internal class LabelPrinterService : ILabelPrinterService
{
    private readonly IDymoLabel _label;

    /// <summary>
    /// Default constructor.
    /// </summary>
    public LabelPrinterService()
    {
        DymoSDK.App.Init(); // NOSONAR

        _label = DymoLabel.LabelSharedInstance;
    }

    /// <summary>
    /// Prints the dymo label.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="copies"></param>
    /// <exception cref="NotImplementedException"></exception>
    public async Task PrintLabelAsync(string content, int copies = 1)
    {
        var printers = DymoPrinter.Instance.GetPrinters();
        if (printers.Any() && printers.First() is { } printer)
        {
            // Send to print.
            if (printer.Name.Contains("Twin Turbo"))
                await DymoPrinter.Instance.PrintLabel(_label, printer.Name, copies, rollSelected: 0);
            else
                await DymoPrinter.Instance.PrintLabel(_label, printer.Name, copies);
        }
        else
        {
            throw new NotSupportedException("There is no Dymo label printer installed.");
        }
    }
}
