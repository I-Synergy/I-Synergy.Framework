using DymoSDK.Interfaces;
using ISynergy.Framework.Printer.Label.Dymo.Services;
using Moq;

namespace ISynergy.Framework.Printer.Label.Dymo.Tests.Services;

/// <summary>
/// Tests <see cref="LabelPrinterService"/> with a mocked label and printer. No DYMO hardware or driver is used, so
/// no label is printed.
/// </summary>
[TestClass]
public class LabelPrinterServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string LabelXml = "<DieCutLabel Version=\"8.0\"></DieCutLabel>";

    private Mock<IDymoLabel> _label = null!;
    private Mock<IDymoPrinterGateway> _printer = null!;
    private LabelPrinterService _service = null!;

    [TestInitialize]
    public void Initialize()
    {
        _label = new Mock<IDymoLabel>();
        _printer = new Mock<IDymoPrinterGateway>();
        _printer.Setup(p => p.PrintAsync(It.IsAny<IDymoLabel>(), It.IsAny<int>())).Returns(Task.CompletedTask);
        _service = new LabelPrinterService(_label.Object, _printer.Object);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _service.Dispose();
    }

    [TestMethod]
    public async Task PrintLabelAsync_Content_IsLoadedIntoTheLabelBeforePrinting()
    {
        await _service.PrintLabelAsync(LabelXml, 2);

        _label.Verify(l => l.LoadLabelFromXML(LabelXml), Times.Once);
        _printer.Verify(p => p.PrintAsync(_label.Object, 2), Times.Once);
    }

    [TestMethod]
    public async Task PrintLabelAsync_DefaultCopies_PrintsOneCopy()
    {
        await _service.PrintLabelAsync(LabelXml);

        _printer.Verify(p => p.PrintAsync(_label.Object, 1), Times.Once);
    }

    [TestMethod]
    public async Task PrintLabelAsync_CopiesBelowOne_ThrowsAndPrintsNothing()
    {
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => _service.PrintLabelAsync(LabelXml, 0));

        _printer.Verify(p => p.PrintAsync(It.IsAny<IDymoLabel>(), It.IsAny<int>()), Times.Never);
    }

    [TestMethod]
    public async Task PrintLabelAsync_EmptyContent_ThrowsAndPrintsNothing()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.PrintLabelAsync(" "));

        _label.Verify(l => l.LoadLabelFromXML(It.IsAny<string>()), Times.Never);
        _printer.Verify(p => p.PrintAsync(It.IsAny<IDymoLabel>(), It.IsAny<int>()), Times.Never);
    }

    [TestMethod]
    public async Task PrintLabelAsync_NoPrinter_PropagatesNotSupported()
    {
        _printer.Setup(p => p.PrintAsync(It.IsAny<IDymoLabel>(), It.IsAny<int>()))
            .ThrowsAsync(new NotSupportedException("There is no Dymo label printer installed."));

        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => _service.PrintLabelAsync(LabelXml));
    }

    [TestMethod]
    public async Task PrintLabelAsync_CalledConcurrently_LoadsAndPrintsOneAtATime()
    {
        var active = 0;
        var maxActive = 0;
        _label.Setup(l => l.LoadLabelFromXML(It.IsAny<string>()))
            .Callback(() => maxActive = Math.Max(maxActive, Interlocked.Increment(ref active)));
        _printer.Setup(p => p.PrintAsync(It.IsAny<IDymoLabel>(), It.IsAny<int>()))
            .Returns(async () =>
            {
                await Task.Delay(20, TestContext.CancellationToken);
                Interlocked.Decrement(ref active);
            });

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _service.PrintLabelAsync(LabelXml)));

        Assert.AreEqual(1, maxActive);
        _printer.Verify(p => p.PrintAsync(_label.Object, 1), Times.Exactly(5));
    }
}
