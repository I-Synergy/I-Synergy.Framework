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

The license is registered with Syncfusion when `IDocumentService` is first resolved. The registration is process-wide, so resolve the service before other Syncfusion controls or libraries run, or register the license yourself at startup.

DYMO needs no configuration:

<!-- example: documents.label.registration -->
```csharp
services.AddDymoPrinterLabelIntegration();
```

## Operations

- `GenerateExcelSheetAsync<T>(SpreadsheetRequest<T>, cancellationToken)` returns an `.xlsx` stream. The columns are the public properties of `T`. The rows start at row 2 under a header row; the sheet is auto-fitted and text is wrapped.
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

- An empty `Template` produces no error: `GenerateDocumentAsync` returns an empty stream. Check the length before you store or send the result.
- `CancellationToken` is accepted but never observed. The work is synchronous and finishes before the returned task completes.
- On failure the exception propagates, and no stream is returned.
- The service is a singleton. Image fields in a template are tracked in a list that is never cleared (see the defects). Serialize document generation, and do not use the `Image` field, until it is fixed.
- The Excel path builds the table from `T`'s public properties. Types without public properties produce an empty sheet.
- `DYMO`: `PrintLabelAsync(content, copies)` ignores `content` in the current build (see the defects). It prints whatever the shared label instance holds. Do not rely on it for content.
- `DYMO` prints to the first printer that DYMO Connect lists. There is no printer selection. With no printer it throws `NotSupportedException`. `copies` is not validated.
- `DYMO` concurrent calls share one label instance.

## Known defects (current build, found by reading the source)

Do not rely on these paths until the installed version's CHANGELOG says they are fixed.

- High, Syncfusion: `DocumentService` keeps `mailMergeImageParagraph`, a list of paragraphs from every merge that has an `Image` field, in a singleton and never clears it. The list grows with each such merge. `ScaleMailMergeImages` then rescales paragraphs from earlier documents, which may be disposed. Concurrent merges share the list, so they race.
- High, DYMO: `LabelPrinterService.PrintLabelAsync` does not use its `content` argument. The printed label is the shared instance's current content.
- Medium, Syncfusion: an empty `Template` returns an empty stream without an error (see above).
- Medium, DYMO: all calls share `DymoLabel.LabelSharedInstance`, so concurrent calls race on the same label.
- Low, Syncfusion: `ScaleMailMergeImages` computes `Math.Max(height, 1) - 10`. For a very short image the height becomes negative (-9 or -10).
- Low, Syncfusion: on an exception the `MemoryStream` the method created is neither returned nor disposed.
- Low, DYMO: the XML documentation names `NotImplementedException`, but the code throws `NotSupportedException`.

## Provider differences

| Topic | Syncfusion | DYMO |
|---|---|---|
| Interface | `IDocumentService` | `ILabelPrinterService` |
| Output | `.xlsx`, `.docx` or PDF stream | Prints to the first installed DYMO printer |
| Configuration | `SyncfusionLicenseOptions:LicenseKey` | None |
| Cancellation | Accepted, not observed | Used by no operation |
| Native AOT | Not compatible | No claim |
| Known defects | Image-field state, empty template | Content ignored, shared label |
