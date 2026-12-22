using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.RegularExpressions;

namespace ISynergy.Framework.UI.Blazor.Tests.Services;

[TestClass]
public class HighlightAssetIntegrityTests
{
    [TestMethod]
    public void ExternalAssets_AllCarryAnIntegrityValue()
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "highlight_extensions.js"));

        var urls = Regex.Matches(script, @"'https://[^']+'", RegexOptions.None, TimeSpan.FromSeconds(1)).Count;
        var guarded = Regex.Matches(script, @"'https://[^']+'(?:,\s*(?:'highlight-[a-z]+'|'disabled'|null))*,\s*'sha384-[A-Za-z0-9+/=]{64}'\)",
            RegexOptions.None, TimeSpan.FromSeconds(1)).Count;

        Assert.AreEqual(4, urls);
        Assert.AreEqual(urls, guarded);
        Assert.Contains("script.crossOrigin = 'anonymous';", script);
        Assert.Contains("stylesheet.crossOrigin = 'anonymous';", script);
    }
}
