using ISynergy.Framework.IO.Analyzers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;

namespace ISynergy.Framework.IO.Tests;

[TestClass]
public class FileTypeAnalyzerTextFallbackTests
{
    private static readonly byte[] Ascii = "plain readable content"u8.ToArray();
    private static readonly byte[] Utf8 = Encoding.UTF8.GetBytes("caf\u00e9 content");

    [TestMethod]
    [DataRow("png")]
    [DataRow("pdf")]
    [DataRow("docx")]
    [DataRow("unknown")]
    [DataRow("")]
    public void DetectType_TextContentForNonTextExtension_ReturnsNull(string extension)
    {
        var analyzer = new FileTypeAnalyzer();

        Assert.IsNull(analyzer.DetectType(Ascii, extension));
        Assert.IsNull(analyzer.DetectType(Utf8, extension));
    }

    [TestMethod]
    [DataRow("txt")]
    [DataRow("CSV")]
    [DataRow("json")]
    [DataRow("md")]
    [DataRow("html")]
    [DataRow("vcf")]
    public void DetectType_TextContentForTextExtension_ReturnsPlainText(string extension)
    {
        var analyzer = new FileTypeAnalyzer();

        Assert.AreEqual("text/plain", analyzer.DetectType(Ascii, extension)?.MimeType);
        Assert.AreEqual("text/plain", analyzer.DetectType(Utf8, extension)?.MimeType);
    }

    [TestMethod]
    public void DetectType_FallbackAllowedForAnyExtension_ReturnsPlainText()
    {
        var analyzer = new FileTypeAnalyzer { AllowTextFallbackForAnyExtension = true };

        Assert.AreEqual("text/plain", analyzer.DetectType(Ascii, "png")?.MimeType);
    }
}
