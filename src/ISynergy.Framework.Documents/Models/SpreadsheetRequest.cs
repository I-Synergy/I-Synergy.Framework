using ISynergy.Framework.Documents.Models.Base;

namespace ISynergy.Framework.Documents.Models;

/// <summary>
/// Class SpreadsheetRequest.
/// </summary>
public class SpreadsheetRequest<T> : BaseRequest
{
    /// <summary>
    /// Gets or sets the data set.
    /// </summary>
    /// <value>The data set.</value>
    public IEnumerable<T> DataSet { get; set; } = Enumerable.Empty<T>();

    /// <summary>
    /// Gets or sets a value indicating whether a value that starts with <c>=</c> is written as a formula.
    /// Defaults to <c>false</c>: every text value is written as text. Set this only when the whole data set is trusted.
    /// </summary>
    public bool AllowFormulas { get; set; }
}
