using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Collections;

[TestClass]
public class RedBlackTreeDictionaryTests
{
    [TestMethod]
    public void ValuesContains_ExistingValue_ReturnsTrue()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.IsTrue(dictionary.Values.Contains(2));
    }

    [TestMethod]
    public void ValuesContains_MissingValue_ReturnsFalse()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1 };

        Assert.IsFalse(dictionary.Values.Contains(5));
    }

    [TestMethod]
    public void KeysContains_ExistingKey_ReturnsTrue()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.IsTrue(dictionary.Keys.Contains("b"));
    }

    [TestMethod]
    public void KeysContains_MissingKey_ReturnsFalse()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1 };

        Assert.IsFalse(dictionary.Keys.Contains("z"));
    }
}
