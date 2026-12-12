using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class ArrayExtensionsTests.
/// </summary>
[TestClass]
public class ArrayExtensionsTests
{
    private static readonly int[] ExpectedMaximumLength = [3, 3];
    private static readonly int[] ExpectedFirstInnerLength = [3, 1];

    /// <summary>
    /// Defines the test method NullArrayNonFailableTest.
    /// </summary>
    [TestMethod]
    public void NullArrayNonFailableTest()
    {
        object[]? list = null;
        bool result = false;

        foreach (object item in list.EnsureNotNull())
        {
        }

        result = true;

        Assert.IsTrue(result);
    }

    /// <summary>
    /// Defines the test method NullArrayFailableTest.
    /// </summary>
    [TestMethod]
    public void NullArrayFailableTest()
    {
        Assert.ThrowsAsync<NullReferenceException>(() => Task.FromResult(((object[]?)null)!.Length));
    }

    [TestMethod]
    public void GetLength_JaggedArrayMaximum_ReturnsLargestInnerLengthPerDimension()
    {
        int[][] jagged = [[1], [1, 2, 3], [1, 2]];

        var length = ArrayExtensions.GetLength(jagged, true, true);

        Assert.AreSequenceEqual(ExpectedMaximumLength, length);
    }

    [TestMethod]
    public void GetLength_JaggedArrayWithoutMaximum_ReturnsFirstInnerLength()
    {
        int[][] jagged = [[1], [1, 2, 3], [1, 2]];

        var length = ArrayExtensions.GetLength(jagged, true, false);

        Assert.AreSequenceEqual(ExpectedFirstInnerLength, length);
    }

    [TestMethod]
    public void GetLength_EmptyJaggedArray_ReturnsEmptyLength()
    {
        int[][] empty = [];

        var length = ArrayExtensions.GetLength(empty, true, true);

        Assert.IsEmpty(length);
    }
}
