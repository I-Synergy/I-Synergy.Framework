using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class UriExtensionsMultiValueTests
{
    [TestMethod]
    public void AddQueryParameter_RepeatedKey_KeepsEveryValueAsSeparateParameter()
    {
        var uri = new Uri("https://example.com/path?tag=a&tag=b");

        var result = uri.AddQueryParameter("page", "2");

        Assert.AreEqual("https://example.com/path?tag=a&tag=b&page=2", result.AbsoluteUri);
    }
}
