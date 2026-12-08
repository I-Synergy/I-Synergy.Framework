using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class EnumerableExtensionsToPageOverflowTests
{
    [TestMethod]
    public void ToPage_PageIndexTimesDefaultPageSizeOverflows_ReturnsEmptyPage()
    {
        var items = new[] { 1, 2, 3 };

        var page = items.ToPage(2).ToList();

        Assert.IsEmpty(page);
    }

    [TestMethod]
    public void ToPage_OrderedOverload_PageIndexTimesDefaultPageSizeOverflows_ReturnsEmptyPage()
    {
        var items = new[] { 1, 2, 3 };

        var page = items.ToPage(item => item, 2).ToList();

        Assert.IsEmpty(page);
    }

    [TestMethod]
    public void ToPage_ValidPage_ReturnsItemsOfThatPage()
    {
        var items = new[] { 1, 2, 3 };

        var page = items.ToPage(1, 2).ToList();

        CollectionAssert.AreEqual(new[] { 3 }, page);
    }
}
