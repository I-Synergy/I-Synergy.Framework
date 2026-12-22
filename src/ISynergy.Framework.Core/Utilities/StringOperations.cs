using ISynergy.Framework.Core.Extensions;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ISynergy.Framework.Core.Utilities;

/// <summary>
/// Class StringOperations.
/// </summary>
public static class StringOperations
{
    /// <summary>
    /// Truncates at.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="maxWidth">The maximum width.</param>
    /// <returns>System.String.</returns>
    public static string TruncateAt(string text, int maxWidth)
    {
        var result = text;

        if (text.Length > maxWidth)
        {
            result = text.Substring(0, maxWidth);
        }

        return result;
    }

    /// <summary>
    /// Converts the items to one line of comma separated, quoted values.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The CSV line.</returns>
    /// <remarks>
    /// Embedded quotes are doubled. An item that a spreadsheet would evaluate as a formula (it starts with
    /// <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, a tab or a carriage return, and is not a number) is prefixed with
    /// an apostrophe. Use <see cref="ToCsv(bool, string[])"/> to keep such items unchanged.
    /// </remarks>
    public static string ToCsv(params string[] items) => ToCsv(true, items);

    /// <summary>
    /// Converts the items to one line of comma separated, quoted values.
    /// </summary>
    /// <param name="neutralizeFormulas">
    /// <c>true</c> to prefix items that a spreadsheet would evaluate as a formula with an apostrophe; pass
    /// <c>false</c> only when the output is not opened in a spreadsheet or every item is trusted.
    /// </param>
    /// <param name="items">The items.</param>
    /// <returns>The CSV line.</returns>
    public static string ToCsv(bool neutralizeFormulas, params string[] items)
    {
        var sb = new StringBuilder(255);

        foreach (var i in items.EnsureNotNull())
        {
            sb.Append('"');
            var item = i ?? string.Empty;
            if (neutralizeFormulas && IsFormula(item))
                sb.Append('\'');
            sb.Append(item.Replace("\"", "\"\""));
            sb.Append('"');
            sb.Append(',');
        }

        return sb.ToString().Chop();
    }

    private static bool IsFormula(string item)
    {
        if (item.Length == 0 || item[0] is not ('=' or '+' or '-' or '@' or '\t' or '\r'))
            return false;

        // Signed numbers such as "-12.5" or "+3" are data, not formulas.
        const NumberStyles styles = NumberStyles.Float | NumberStyles.AllowThousands;
        return item[0] is not ('+' or '-')
            || !(double.TryParse(item, styles, CultureInfo.InvariantCulture, out _)
                || double.TryParse(item, styles, CultureInfo.CurrentCulture, out _));
    }

    /// <summary>
    /// xes the element to string.
    /// </summary>
    /// <param name="xml">The XML.</param>
    /// <returns>System.String.</returns>
    public static string XElementToString(XElement xml)
    {
        var sw = new StringWriterUtf8(CultureInfo.CurrentCulture);
        var writer = XmlWriter.Create(sw, new XmlWriterSettings() { Indent = true, IndentChars = "\t", Encoding = Encoding.UTF8 });
        xml.WriteTo(writer);
        writer.Flush();
        writer.Dispose();
        return sw.ToString();
    }
}
