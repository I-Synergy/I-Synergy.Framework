using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class EnumerableExtensionsToPageOverflowTests
{
    private static readonly int[] ExpectedPage = [3];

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

        Assert.AreSequenceEqual(ExpectedPage, page);
    }
}
