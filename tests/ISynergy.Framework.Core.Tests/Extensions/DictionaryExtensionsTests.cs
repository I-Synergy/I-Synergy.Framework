using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class DictionaryExtensionsTests
{
    [TestMethod]
    public void IsEqual_BothNull_ReturnsTrue()
    {
        Dictionary<string, int>? first = null;
        Dictionary<string, int>? second = null;

        Assert.IsTrue(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_OneNull_ReturnsFalse()
    {
        var first = new Dictionary<string, int> { ["a"] = 1 };

        Assert.IsFalse(first.IsEqual(null));
        Assert.IsFalse(((Dictionary<string, int>?)null).IsEqual(first));
    }

    [TestMethod]
    public void IsEqual_DifferentCount_ReturnsFalse()
    {
        var first = new Dictionary<string, int> { ["a"] = 1 };
        var second = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.IsFalse(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_DifferentKeys_ReturnsFalse()
    {
        var first = new Dictionary<string, int> { ["a"] = 1 };
        var second = new Dictionary<string, int> { ["b"] = 1 };

        Assert.IsFalse(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_SameKeysAndValues_ReturnsTrue()
    {
        var first = new Dictionary<string, string> { ["a"] = "x", ["b"] = "y" };
        var second = new Dictionary<string, string> { ["b"] = "y", ["a"] = "x" };

        Assert.IsTrue(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_DifferentValue_ReturnsFalse()
    {
        var first = new Dictionary<string, string> { ["a"] = "x" };
        var second = new Dictionary<string, string> { ["a"] = "z" };

        Assert.IsFalse(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_NullValuesInBoth_ReturnsTrue()
    {
        var first = new Dictionary<string, string?> { ["a"] = null };
        var second = new Dictionary<string, string?> { ["a"] = null };

        Assert.IsTrue(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_NullValueAgainstNonNullValue_ReturnsFalse()
    {
        var first = new Dictionary<string, string?> { ["a"] = null };
        var second = new Dictionary<string, string?> { ["a"] = "x" };

        Assert.IsFalse(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_SetValuesWithEqualSets_ReturnsTrue()
    {
        var first = new Dictionary<string, HashSet<int>> { ["a"] = [1, 2, 3] };
        var second = new Dictionary<string, HashSet<int>> { ["a"] = [3, 2, 1] };

        Assert.IsTrue(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_SetValuesWithDifferentSets_ReturnsFalse()
    {
        var first = new Dictionary<string, HashSet<int>> { ["a"] = [1, 2] };
        var second = new Dictionary<string, HashSet<int>> { ["a"] = [1, 3] };

        Assert.IsFalse(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_SetValuesNullInBoth_ReturnsTrue()
    {
        var first = new Dictionary<string, HashSet<int>?> { ["a"] = null };
        var second = new Dictionary<string, HashSet<int>?> { ["a"] = null };

        Assert.IsTrue(first.IsEqual(second));
    }

    [TestMethod]
    public void IsEqual_SetValuesNullAgainstSet_ReturnsFalse()
    {
        var first = new Dictionary<string, HashSet<int>?> { ["a"] = null };
        var second = new Dictionary<string, HashSet<int>?> { ["a"] = [1] };

        Assert.IsFalse(first.IsEqual(second));
    }
}
