---
name: isynergy-framework-documents
description: "I-Synergy Framework: Use when a project generates Excel sheets, Word or PDF documents by mail merge, or prints DYMO labels through ISynergy.Framework.Documents (IDocumentService, DocumentRequest, SpreadsheetRequest) with Syncfusion (ISynergy.Framework.Documents.Syncfusion), or prints through ILabelPrinterService (ISynergy.Framework.Printer.Label, ISynergy.Framework.Printer.Label.Dymo). Typical requests - register document generation, Syncfusion license key, mail-merge template, stationery image, GenerateExcelSheetAsync, GenerateDocumentAsync, export to PDF, AddDocumentsIntegration, AddDymoPrinterLabelIntegration, PrintLabelAsync, or document generation errors."
---

# Documents

## Packages

- `ISynergy.Framework.Documents`: abstractions and request models (`IDocumentService`, `DocumentRequest<TDocument, TDetails>`, `SpreadsheetRequest<T>`, `DocumentTypes`). It registers nothing. `DocumentTypes` is not read by any service.
- `ISynergy.Framework.Documents.Syncfusion`: `IDocumentService` on Syncfusion DocIO (Word mail merge), DocIORenderer (PDF) and XlsIO (Excel). Registers `IDocumentService` and `ILanguageService`.
- `ISynergy.Framework.Printer.Label`: `ILabelPrinterService` abstraction only.
- `ISynergy.Framework.Printer.Label.Dymo`: `ILabelPrinterService` on the DYMO Connect SDK. Registers `ILabelPrinterService`. It needs DYMO Connect and a DYMO printer on the machine.

Targets net10.0 and net11.0. The Syncfusion and DYMO libraries make no Native AOT claim. Syncfusion needs a Syncfusion license key.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below.

Unreleased breaking change: `IDocumentService.GenerateExcelSheetAsync<T>` (and the Syncfusion implementation) carries `RequiresUnreferencedCode`. Trimmed or Native AOT applications that call it get a trim warning at the call site. Its behavior is unchanged.

Unreleased breaking changes: `GenerateExcelSheetAsync` writes a value that starts with `=` as text unless `SpreadsheetRequest<T>.AllowFormulas` is `true`, and `AddDocumentsIntegration` disables Syncfusion telemetry unless `SyncfusionLicenseOptions:EnableTelemetry` is `true`.

## Register

Usings for the snippets below:

<!-- example: documents.usings -->
```csharp
using ISynergy.Framework.Documents.Abstractions.Services;
using ISynergy.Framework.Documents.Models;
using ISynergy.Framework.Documents.Syncfusion.Extensions;
using ISynergy.Framework.Printer.Label.Dymo.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
```

Syncfusion reads the `SyncfusionLicenseOptions` section (`{prefix}SyncfusionLicenseOptions` when a prefix is given):

```json
{
  "SyncfusionLicenseOptions": {
    "LicenseKey": "<syncfusion license key>"
  }
}
```

<!-- example: documents.syncfusion.registration -->
```csharp
services.AddDocumentsIntegration(configuration);
```

`AddDocumentsIntegration` calls `Syncfusion.Telemetry.Telemetry.Disable()`, which applies to the whole process. Set `SyncfusionLicenseOptions:EnableTelemetry` to `true` to leave telemetry as Syncfusion configures it. An application that uses other Syncfusion packages without this registration must disable telemetry itself.

The license is registered with Syncfusion when `IDocumentService` is first resolved. The registration is process-wide, so resolve the service before other Syncfusion controls or libraries run, or register the license yourself at startup.

DYMO needs no configuration:

<!-- example: documents.label.registration -->
```csharp
services.AddDymoPrinterLabelIntegration();
```

## Operations

- `GenerateExcelSheetAsync<T>(SpreadsheetRequest<T>, cancellationToken)` returns an `.xlsx` stream. The columns are the public properties of `T`. The rows start at row 2 under a header row; the sheet is auto-fitted and text is wrapped. A value that starts with `=` is written as text; set `AllowFormulas` on the request to write formulas, only when the whole data set is trusted.
- `GenerateDocumentAsync<TDocument, TDetails>(DocumentRequest<TDocument, TDetails>, exportAsPdf, cancellationToken)` returns a `.docx` stream, or a PDF when `exportAsPdf` is `true`.

<!-- example: documents.excel -->
```csharp
using Stream xlsx = await documents.GenerateExcelSheetAsync(
    new SpreadsheetRequest<InvoiceLine> { FileName = "invoice-lines", DataSet = lines },
    cancellationToken);
```

<!-- example: documents.word -->
```csharp
var request = new DocumentRequest<InvoiceHeader, InvoiceLine>
{
    FileName = "invoice-1001",
    Template = templateBytes,
    Stationery = stationeryBytes,
    Document = [header],
    DocumentDetails = lines,
};

using Stream pdf = await documents.GenerateDocumentAsync(request, exportAsPdf: true, cancellationToken: cancellationToken);
```

Mail merge rules:

- The template is `.docx` bytes. Its nested merge groups are named `Document`, `DocumentDetails` and `DocumentAlternatives`, the request property names. Merge fields are the public property names of the item types.
- `Stationery` is an image. It is placed behind the text, in the header of the first section, sized to the page. It is optional.
- A merge field named `Image` in a table cell is scaled down to fit the cell width.
- The returned stream is positioned at 0. Dispose it.

## Behavior that surprises

- An empty or missing `Template` throws `ArgumentException`. Check the template before you call the method.
- `CancellationToken` is checked before the merge and again before the export. The merge and export are synchronous and cannot be stopped part way.
- On failure the exception propagates, and no stream is returned.
- The service is a singleton, but each generation keeps its image-field paragraphs in its own list, so generations do not share state.
- The Excel path builds the table from `T`'s public properties. Types without public properties produce an empty sheet.
- `DYMO`: `content` is DYMO label XML (the contents of a `.label` file). It is loaded into the shared label before each print. An empty `content` throws `ArgumentException`.
- `DYMO`: calls are serialized within one service instance, so two prints do not interleave.
- `DYMO` prints to the first printer that DYMO Connect lists. There is no printer selection. With no printer it throws `NotSupportedException`. `copies` below 1 throws `ArgumentOutOfRangeException`.
- `DYMO` concurrent calls share one label instance.

## Known defects

None are open in this build.

## Provider differences

| Topic | Syncfusion | DYMO |
|---|---|---|
| Interface | `IDocumentService` | `ILabelPrinterService` |
| Output | `.xlsx`, `.docx` or PDF stream | Prints to the first installed DYMO printer |
| Configuration | `SyncfusionLicenseOptions:LicenseKey` | None |
| Cancellation | Checked before merge and export | Used by no operation |
| Native AOT | Not compatible | No claim |
| Known defects | None open | None open |
