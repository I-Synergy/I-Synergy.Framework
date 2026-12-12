using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.Documents.Models;

namespace ISynergy.Framework.Documents.Abstractions.Services;

/// <summary>
/// Reporting service.
/// </summary>
public interface IDocumentService
{
    /// <summary>
    /// Generates a Microsoft Excel  stream.
    /// </summary>
    /// <param name="spreadsheetRequest"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <remarks>
    /// The sheet's columns come from the public properties of <typeparamref name="T"/>, and the column types are not
    /// annotated, so the implementation is not trim-compatible.
    /// </remarks>
    [RequiresUnreferencedCode("Column types come from the public properties of the item type; DataColumnCollection.Add requires their public members to be preserved. Not trim-compatible.")]
    Task<Stream> GenerateExcelSheetAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(SpreadsheetRequest<T> spreadsheetRequest, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates a Microsoft Word or Pdf document stream.
    /// </summary>
    /// <param name="documentRequest"></param>
    /// <param name="exportAsPdf"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<Stream> GenerateDocumentAsync<TDocument, TDetails>(DocumentRequest<TDocument, TDetails> documentRequest, bool exportAsPdf = false, CancellationToken cancellationToken = default);
}
