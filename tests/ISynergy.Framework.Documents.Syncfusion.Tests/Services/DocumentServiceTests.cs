using ISynergy.Framework.Documents.Models;
using ISynergy.Framework.Documents.Syncfusion.Options;
using ISynergy.Framework.Documents.Syncfusion.Services;
using OptionsX = Microsoft.Extensions.Options.Options;
using Syncfusion.DocIO.DLS;
using Syncfusion.XlsIO;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Documents.Syncfusion.Tests.Services;

/// <summary>
/// Tests <see cref="DocumentService"/> with small documents generated in the test. No license key is used.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests generate Excel sheets from row types, which reads their public properties through reflection.")]
public class DocumentServiceTests
{
    [TestMethod]
    public async Task GenerateDocumentAsync_EmptyTemplate_ThrowsArgumentException()
    {
        var service = CreateService();
        var request = new DocumentRequest<Row, Row> { Template = [] };

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.GenerateDocumentAsync(request, false, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task GenerateDocumentAsync_CancellationRequested_ThrowsOperationCanceledException()
    {
        var service = CreateService();
        var request = new DocumentRequest<Row, Row> { Template = CreateTemplate() };
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => service.GenerateDocumentAsync(request, false, cancellation.Token));
    }

    [TestMethod]
    public async Task GenerateDocumentAsync_ValidTemplate_ReturnsAWordDocumentAtPositionZero()
    {
        var service = CreateService();
        var request = new DocumentRequest<Row, Row>
        {
            Template = CreateTemplate(),
            Document = [new Row { Name = "Alice" }],
            DocumentDetails = [new Row { Name = "Detail" }],
            DocumentAlternatives = [new Row { Name = "Alternative" }]
        };

        using var result = await service.GenerateDocumentAsync(request, false, TestContext.CancellationToken);

        Assert.AreEqual(0, result.Position);
        Assert.IsGreaterThan(0, result.Length);
    }

    [TestMethod]
    public async Task GenerateExcelSheetAsync_CancellationRequested_ThrowsOperationCanceledException()
    {
        var service = CreateService();
        var request = new SpreadsheetRequest<Row> { FileName = "rows.xlsx", DataSet = [new Row { Name = "Alice" }] };
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => service.GenerateExcelSheetAsync(request, cancellation.Token));
    }

    [TestMethod]
    public async Task GenerateExcelSheetAsync_ValidRequest_ReturnsAWorkbookAtPositionZero()
    {
        var service = CreateService();
        var request = new SpreadsheetRequest<Row> { FileName = "rows.xlsx", DataSet = [new Row { Name = "Alice" }] };

        using var result = await service.GenerateExcelSheetAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(0, result.Position);
        Assert.IsGreaterThan(0, result.Length);
    }

    [TestMethod]
    [DataRow("=1+2")]
    [DataRow("=SUM(A1:A2)")]
    [DataRow("=(")]
    [DataRow("+1+2")]
    [DataRow("-1+2")]
    [DataRow("@SUM(A1:A2)")]
    public async Task GenerateExcelSheetAsync_ValueStartingWithEquals_IsWrittenAsText(string value)
    {
        var service = CreateService();
        var request = new SpreadsheetRequest<Row> { FileName = "rows", DataSet = [new Row { Name = "Alice" }, new Row { Name = value }] };

        using var result = await service.GenerateExcelSheetAsync(request, TestContext.CancellationToken);

        using var engine = new ExcelEngine();
        var sheet = engine.Excel.Workbooks.Open(result).Worksheets[0];
        Assert.IsFalse(sheet.Range["A3"].HasFormula);
        Assert.AreEqual(value, sheet.Range["A3"].Text);
        Assert.AreEqual("Alice", sheet.Range["A2"].Text);
    }

    [TestMethod]
    public async Task GenerateExcelSheetAsync_FormulasAllowed_WritesAFormula()
    {
        var service = CreateService();
        var request = new SpreadsheetRequest<Row> { FileName = "rows", AllowFormulas = true, DataSet = [new Row { Name = "=1+2" }] };

        using var result = await service.GenerateExcelSheetAsync(request, TestContext.CancellationToken);

        using var engine = new ExcelEngine();
        Assert.IsTrue(engine.Excel.Workbooks.Open(result).Worksheets[0].Range["A2"].HasFormula);
    }

    [TestMethod]
    public void Constructor_NullLicenseKey_DoesNotThrow()
    {
        var service = new DocumentService(OptionsX.Create(new SyncfusionLicenseOptions { LicenseKey = null! }));

        Assert.IsNotNull(service);
    }

    private static DocumentService CreateService() =>
        new(OptionsX.Create(new SyncfusionLicenseOptions { LicenseKey = string.Empty }));

    private static byte[] CreateTemplate()
    {
        using var document = new WordDocument();
        document.EnsureMinimal();
        using var stream = new MemoryStream();
        document.Save(stream, global::Syncfusion.DocIO.FormatType.Docx);
        return stream.ToArray();
    }

    public TestContext TestContext { get; set; }

    public sealed class Row
    {
        public string Name { get; set; } = string.Empty;
    }
}
