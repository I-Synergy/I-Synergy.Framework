using DymoSDK.Implementations;
using DymoSDK.Interfaces;
using ISynergy.Framework.Printer.Label.Abstractions.Services;
using Microsoft.Extensions.DependencyInjection;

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
/// <para>
/// Calls are serialized: the DYMO SDK keeps one shared label, so a second call must not load its label while the
/// first is still printing.
/// </para>
/// </remarks>
internal class LabelPrinterService : ILabelPrinterService, IDisposable
{
    private readonly IDymoLabel _label;
    private readonly IDymoPrinterGateway _printer;
    private readonly SemaphoreSlim _printLock = new(1, 1);

    /// <summary>
    /// Default constructor. Initializes the DYMO SDK and uses the shared label.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public LabelPrinterService()
        : this(CreateSharedLabel(), new DymoPrinterGateway())
    {
    }

    /// <summary>
    /// Constructor that accepts the label and printer, so that tests can run without a printer.
    /// </summary>
    /// <param name="label">The label that receives the content and is printed.</param>
    /// <param name="printer">The printer gateway.</param>
    internal LabelPrinterService(IDymoLabel label, IDymoPrinterGateway printer)
    {
        _label = label;
        _printer = printer;
    }

    /// <summary>
    /// Prints the dymo label.
    /// </summary>
    /// <param name="content">The label content, as DYMO label XML (the contents of a .label file).</param>
    /// <param name="copies">The number of copies. Must be at least 1.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="content"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="copies"/> is less than 1.</exception>
    /// <exception cref="NotSupportedException">Thrown when no Dymo label printer is installed.</exception>
    public async Task PrintLabelAsync(string content, int copies = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);

        await _printLock.WaitAsync();
        try
        {
            _label.LoadLabelFromXML(content);
            await _printer.PrintAsync(_label, copies);
        }
        finally
        {
            _printLock.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases the print lock.
    /// </summary>
    /// <param name="disposing">True when called from <see cref="Dispose()"/>; nothing is released otherwise.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
            _printLock.Dispose();
    }

    private static IDymoLabel CreateSharedLabel()
    {
        DymoSDK.App.Init();
        return DymoLabel.LabelSharedInstance;
    }
}
