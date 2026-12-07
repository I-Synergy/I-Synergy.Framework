using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Collections;

[TestClass]
public class RedBlackTreeDictionaryTests
{
    [TestMethod]
    public void ValuesContains_ExistingValue_ReturnsTrue()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.Contains(2, dictionary.Values);
    }

    [TestMethod]
    public void ValuesContains_MissingValue_ReturnsFalse()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1 };

        Assert.DoesNotContain(5, dictionary.Values);
    }

    [TestMethod]
    public void KeysContains_ExistingKey_ReturnsTrue()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.IsTrue(dictionary.ContainsKey("b"));
    }

    [TestMethod]
    public void KeysContains_MissingKey_ReturnsFalse()
    {
        var dictionary = new RedBlackTreeDictionary<string, int> { ["a"] = 1 };

        Assert.IsFalse(dictionary.ContainsKey("z"));
    }
}
