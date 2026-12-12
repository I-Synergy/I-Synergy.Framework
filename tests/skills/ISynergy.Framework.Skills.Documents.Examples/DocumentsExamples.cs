using System.Diagnostics.CodeAnalysis;
#region documents.usings
using ISynergy.Framework.Documents.Abstractions.Services;
using ISynergy.Framework.Documents.Models;
using ISynergy.Framework.Documents.Syncfusion.Extensions;
using ISynergy.Framework.Printer.Label.Dymo.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.Documents.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-documents/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class DocumentsExamples
{
    public sealed record InvoiceHeader(string Number, string Customer, decimal Total);

    public sealed record InvoiceLine(string Description, int Quantity, decimal Price);

    public static void RegisterSyncfusion(IServiceCollection services, IConfiguration configuration)
    {
#region documents.syncfusion.registration
        services.AddDocumentsIntegration(configuration);
#endregion
    }

    [RequiresUnreferencedCode("GenerateExcelSheetAsync<T> maps the record type by reflection.")]
    public static async Task ExcelAsync(IDocumentService documents, IReadOnlyList<InvoiceLine> lines, CancellationToken cancellationToken)
    {
#region documents.excel
        using Stream xlsx = await documents.GenerateExcelSheetAsync(
            new SpreadsheetRequest<InvoiceLine> { FileName = "invoice-lines", DataSet = lines },
            cancellationToken);
#endregion
    }

    public static async Task WordAsync(IDocumentService documents, byte[] templateBytes, byte[] stationeryBytes, InvoiceHeader header, IReadOnlyList<InvoiceLine> lines, CancellationToken cancellationToken)
    {
#region documents.word
        var request = new DocumentRequest<InvoiceHeader, InvoiceLine>
        {
            FileName = "invoice-1001",
            Template = templateBytes,
            Stationery = stationeryBytes,
            Document = [header],
            DocumentDetails = lines,
        };

        using Stream pdf = await documents.GenerateDocumentAsync(request, exportAsPdf: true, cancellationToken: cancellationToken);
#endregion
    }

    public static void RegisterDymo(IServiceCollection services)
    {
#region documents.label.registration
        services.AddDymoPrinterLabelIntegration();
#endregion
    }
}
