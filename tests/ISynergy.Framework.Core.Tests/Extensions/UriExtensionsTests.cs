using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class UriExtensionsTests
{
    [TestMethod]
    public void AddQueryParameter_UriWithoutQuery_AppendsParameter()
    {
        var uri = new Uri("https://example.com/path");

        var result = uri.AddQueryParameter("page", "2");

        Assert.AreEqual("https://example.com/path?page=2", result.AbsoluteUri);
    }

    [TestMethod]
    public void AddQueryParameter_ExistingName_ReplacesValueAndKeepsOtherParameters()
    {
        var uri = new Uri("https://example.com/path?page=1&sort=asc");

        var result = uri.AddQueryParameter("page", "2");

        Assert.AreEqual("https://example.com/path?sort=asc&page=2", result.AbsoluteUri);
    }

    [TestMethod]
    public void AddQueryParameter_ValueWithReservedCharacters_UrlEncodesValue()
    {
        var uri = new Uri("https://example.com/search");

        var result = uri.AddQueryParameter("q", "a b&c");

        Assert.AreEqual("https://example.com/search?q=a+b%26c", result.AbsoluteUri);
    }

    [TestMethod]
    public void AddQueryParameter_NameWithSpace_UrlEncodesName()
    {
        var uri = new Uri("https://example.com/");

        var result = uri.AddQueryParameter("a b", "1");

        Assert.AreEqual("https://example.com/?a+b=1", result.AbsoluteUri);
    }
}
