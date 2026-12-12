using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class HtmlHelperExtensionsTests
{
    private static readonly byte[] image = [1, 2, 3];

    [TestMethod]
    public void InlineImageAsync_ExtensionWithoutDot_ResolvesTheContentType()
    {
        IDictionary<string, object?>? attributes = null;

        var html = HtmlHelperExtensions.InlineImageAsync(null!, "logo.png", image, "png", attributes);

        Assert.Contains("data:image/png;base64,", html.ToString());
    }

    [TestMethod]
    public void InlineImageAsync_ExtensionWithDot_ResolvesTheContentType()
    {
        IDictionary<string, object?>? attributes = null;

        var html = HtmlHelperExtensions.InlineImageAsync(null!, "logo.jpg", image, ".JPG", attributes);

        Assert.Contains("data:image/jpeg;base64,", html.ToString());
    }

    [TestMethod]
    public void InlineImageAsync_AttributeNameWithMarkup_Throws()
    {
        var attributes = new Dictionary<string, object?> { ["alt\" onerror=\"alert(1)"] = "x" };

        Assert.ThrowsExactly<ArgumentException>(() =>
            HtmlHelperExtensions.InlineImageAsync(null!, "logo.png", image, ".png", attributes));
    }

    [TestMethod]
    public void InlineImageAsync_ValidAttributeNames_AreRendered()
    {
        var attributes = new Dictionary<string, object?> { ["data-id"] = "42", ["class"] = "logo" };

        var html = HtmlHelperExtensions.InlineImageAsync(null!, "logo.png", image, ".png", attributes);

        Assert.Contains("data-id=\"42\"", html.ToString());
        Assert.Contains("class=\"logo\"", html.ToString());
    }
}
