using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Documents.Abstractions.Services;
using ISynergy.Framework.Documents.Models;
using ISynergy.Framework.Documents.Syncfusion.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Syncfusion.DocIO.DLS;
using Syncfusion.DocIORenderer;
using Syncfusion.XlsIO;
using System.Collections;
using System.Data;

namespace ISynergy.Framework.Documents.Syncfusion.Services;

/// <summary>
/// Reporting service.
/// </summary>
/// <remarks>
/// <para>
/// <strong>AOT/Trimming notice:</strong> Syncfusion DocIO, DocIORenderer, and XlsIO libraries use reflection
/// internally for MailMerge, document templating, and Excel I/O. This service is not compatible with
/// Native AOT publishing. Applications targeting <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> cannot use
/// this library and should implement a native document generation alternative.
/// </para>
/// </remarks>
internal class DocumentService : IDocumentService
{

    /// <summary>
    /// Default constructor.
    /// </summary>
    /// <param name="options"></param>
    public DocumentService(
        IOptions<SyncfusionLicenseOptions> options)
    {
        global::Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(options.Value?.LicenseKey);
    }

    /// <summary>
    /// Generates the excel sheet asynchronous.
    /// </summary>
    /// <param name="spreadsheetRequest">The spreadsheet request.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>Task.</returns>
    /// <exception cref="Exception"></exception>
    [RequiresUnreferencedCode("Column types come from the public properties of the item type; DataColumnCollection.Add requires their public members to be preserved. Not trim-compatible.")]
    public Task<Stream> GenerateExcelSheetAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(SpreadsheetRequest<T> spreadsheetRequest, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNull(spreadsheetRequest);
        cancellationToken.ThrowIfCancellationRequested();

        Stream result = new MemoryStream();
        IWorkbook? workbook = null;

        try
        {
            var table = spreadsheetRequest.DataSet.ToDataTable(spreadsheetRequest.FileName);

            using var engine = new ExcelEngine();
            workbook = engine.Excel.Workbooks.Create(1);

            // Values that would be read as a formula are kept out of the import and written as text afterwards.
            var textCells = spreadsheetRequest.AllowFormulas ? [] : ExtractTextCells(table);

            workbook.Worksheets[0].ImportDataTable(table, true, 1, 1);

            // Row 1 holds the column headers, so data row 0 is sheet row 2.
            foreach (var (row, column, text) in textCells)
                workbook.Worksheets[0].Range[row + 2, column + 1].Text = text;

            workbook.Worksheets[0].UsedRange.AutofitColumns();
            workbook.Worksheets[0].UsedRange.WrapText = true;

            workbook.Version = ExcelVersion.Xlsx;
            workbook.SaveAs(result);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        finally
        {
            if (workbook is not null)
                workbook.Close();
        }

        result.Position = 0;
        return Task.FromResult(result);
    }

    /// <summary>
    /// Removes every value whose text starts with <c>=</c> from the table and returns it with its position,
    /// so that it can be written to the sheet as text.
    /// </summary>
    /// <param name="table">The table to remove the values from.</param>
    /// <returns>The zero-based row and column of each removed value, with its text.</returns>
    private static List<(int Row, int Column, string Text)> ExtractTextCells(DataTable table)
    {
        var cells = new List<(int Row, int Column, string Text)>();

        // ToDataTable may mark columns as required or read-only; both would block clearing a value.
        foreach (DataColumn column in table.Columns)
        {
            column.ReadOnly = false;
            column.AllowDBNull = true;
        }

        for (var row = 0; row < table.Rows.Count; row++)
        {
            for (var column = 0; column < table.Columns.Count; column++)
            {
                var value = table.Rows[row][column];
                if (value is DBNull)
                    continue;

                var text = value.ToString();
                if (text is null || !text.StartsWith('='))
                    continue;

                cells.Add((row, column, text));
                table.Rows[row][column] = DBNull.Value;
            }
        }

        return cells;
    }

    /// <summary>
    /// generate word document as an asynchronous operation.
    /// </summary>
    /// <param name="documentRequest">The document request.</param>
    /// <param name="exportAsPdf">if set to <c>true</c> [export as PDF].</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>Task.</returns>
    public Task<Stream> GenerateDocumentAsync<TDocument, TDetails>(DocumentRequest<TDocument, TDetails> documentRequest, bool exportAsPdf = false, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNull(documentRequest);

        // A template is required: an empty template used to return an empty stream without an error.
        if (documentRequest.Template is not { Length: > 0 } templateBytes)
            throw new ArgumentException("A template is required to generate a document.", nameof(documentRequest));

        cancellationToken.ThrowIfCancellationRequested();

        using var templateStream = templateBytes.ToMemoryStream()
            ?? throw new ArgumentException("The template could not be read.", nameof(documentRequest));

        Stream result = new MemoryStream();
        WordDocument? document = null;

        try
        {
            // The image paragraphs belong to this merge only, so a later merge never rescales them again.
            var mailMergeImageParagraphs = new List<WParagraph>();

            document = new WordDocument(templateStream, global::Syncfusion.DocIO.FormatType.Docx);

            AddStationeryWatermark(document, documentRequest.Stationery);
            MergeDocument(document, documentRequest, mailMergeImageParagraphs);
            ScaleMailMergeImages(mailMergeImageParagraphs);

            cancellationToken.ThrowIfCancellationRequested();
            ExportDocument(document, result, exportAsPdf);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        finally
        {
            document?.Dispose();
        }

        result.Position = 0;
        return Task.FromResult(result);
    }

    /// <summary>
    /// Adds the stationery image as a page watermark, if a stationery image was supplied.
    /// </summary>
    /// <param name="document">The document to add the watermark to.</param>
    /// <param name="imageArray">The stationery image.</param>
    private static void AddStationeryWatermark(WordDocument document, byte[]? imageArray)
    {
        if (imageArray is null || imageArray.Length == 0)
            return;

        //Adds picture watermark to the document.
        var section = document.Sections[0];
        var paragraph = section.HeadersFooters.Header.AddParagraph();
        var picture = paragraph.AppendPicture(imageArray);
        picture.TextWrappingStyle = TextWrappingStyle.Behind;
        picture.Width = section.PageSetup.PageSize.Width;
        picture.Height = section.PageSetup.PageSize.Height;
        picture.HorizontalOrigin = HorizontalOrigin.Page;
        picture.VerticalOrigin = VerticalOrigin.Page;
    }

    /// <summary>
    /// Executes the nested mail merge of the document, document details and alternatives.
    /// </summary>
    /// <typeparam name="TDocument">The type of the document.</typeparam>
    /// <typeparam name="TDetails">The type of the document details.</typeparam>
    /// <param name="document">The document to merge into.</param>
    /// <param name="documentRequest">The document request containing the merge data.</param>
    /// <param name="mailMergeImageParagraphs">Receives the paragraphs of the image fields, for scaling after the merge.</param>
    private static void MergeDocument<TDocument, TDetails>(WordDocument document, DocumentRequest<TDocument, TDetails> documentRequest, List<WParagraph> mailMergeImageParagraphs)
    {
        var dataSet = new MailMergeDataSet();
        var commands = new List<DictionaryEntry>();

        var documentDataTable = new MailMergeDataTable(nameof(documentRequest.Document), documentRequest.Document);
        dataSet.Add(documentDataTable);
        commands.Add(new DictionaryEntry(documentDataTable.GroupName, string.Empty));

        var detailsDataTable = new MailMergeDataTable(nameof(documentRequest.DocumentDetails), documentRequest.DocumentDetails);
        dataSet.Add(detailsDataTable);
        commands.Add(new DictionaryEntry(detailsDataTable.GroupName, string.Empty));

        var alternativesDataTable = new MailMergeDataTable(nameof(documentRequest.DocumentAlternatives), documentRequest.DocumentAlternatives);
        dataSet.Add(alternativesDataTable);
        commands.Add(new DictionaryEntry(alternativesDataTable.GroupName, string.Empty));

        document.MailMerge.MergeImageField += (sender, args) =>
        {
            // Get the image from disk during Merge.
            if (args.FieldName == "Image")
                mailMergeImageParagraphs.Add(args.CurrentMergeField.OwnerParagraph);
        };

        document.MailMerge.RemoveEmptyParagraphs = true;
        document.MailMerge.ExecuteNestedGroup(dataSet, commands);
    }

    /// <summary>
    /// Scales the merged images down to the width of the table cell that contains them.
    /// </summary>
    private static void ScaleMailMergeImages(IEnumerable<WParagraph> mailMergeImageParagraphs)
    {
        foreach (var paragraph in mailMergeImageParagraphs)
        {
            if (paragraph.OwnerTextBody is not WTableCell cell)
                continue;

            var picture = paragraph.ChildEntities.EnsureNotNull().OfType<WPicture>().FirstOrDefault();
            if (picture is null)
                continue;

            //Get the cell width and reduce the 5 points from total width
            //to avoid the image overlapping on the cell borders.
            var newWidth = cell.Width - 10;

            //Check whether the image width exceeds the cell width.
            if (picture.Width > newWidth)
            {
                var originalWidth = picture.Width;
                var originalHeight = picture.Height;

                var nPercentH = newWidth / originalWidth;

                //Scaling the image to the cell width.
                picture.Height = Math.Max((int)Math.Round(originalHeight * nPercentH) - 10, 1);
                picture.Width = newWidth;
            }
        }
    }

    /// <summary>
    /// Writes the merged document to the result stream, either as PDF or as Docx.
    /// </summary>
    /// <param name="document">The merged document.</param>
    /// <param name="result">The stream to write to.</param>
    /// <param name="exportAsPdf">if set to <c>true</c> the document is exported as PDF.</param>
    private static void ExportDocument(WordDocument document, Stream result, bool exportAsPdf)
    {
        if (exportAsPdf)
        {
            using (var iORenderer = new DocIORenderer())
            {
                iORenderer.Settings.ChartRenderingOptions.ImageFormat = global::Syncfusion.OfficeChart.ExportImageFormat.Jpeg;
                iORenderer.Settings.EmbedFonts = true;

                var pdfDocument = iORenderer.ConvertToPDF(document);
                pdfDocument.Save(result);
                pdfDocument.Close();
            }
        }
        else
        {
            document.Save(result, global::Syncfusion.DocIO.FormatType.Docx);
        }
    }

}
