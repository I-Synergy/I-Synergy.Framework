using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Mathematics.Distances;

[TestClass]
public class DistanceLengthMismatchTests
{
    [TestMethod]
    public void Euclidean_ShorterSecondVector_ThrowsArgumentException()
    {
        var distance = new Euclidean();

        Assert.ThrowsExactly<ArgumentException>(() => distance.Distance(new double[] { 1, 2, 3 }, new double[] { 1, 2 }));
    }

    [TestMethod]
    public void Euclidean_LongerSecondVector_ThrowsArgumentException()
    {
        var distance = new Euclidean();

        Assert.ThrowsExactly<ArgumentException>(() => distance.Distance(new double[] { 1, 2 }, new double[] { 1, 2, 3 }));
    }

    [TestMethod]
    public void Manhattan_ShorterSecondVector_ThrowsArgumentException()
    {
        var distance = new Manhattan();

        Assert.ThrowsExactly<ArgumentException>(() => distance.Distance(new double[] { 1, 2, 3 }, new double[] { 1, 2 }));
    }

    [TestMethod]
    public void SquareEuclidean_LongerSecondVector_ThrowsArgumentException()
    {
        var distance = new SquareEuclidean();

        Assert.ThrowsExactly<ArgumentException>(() => distance.Distance(new double[] { 1, 2 }, new double[] { 1, 2, 3 }));
    }

    [TestMethod]
    public void WeightedEuclidean_ShorterSecondVector_ThrowsArgumentException()
    {
        var distance = new WeightedEuclidean(new double[] { 1, 1, 1 });

        Assert.ThrowsExactly<ArgumentException>(() => distance.Distance(new double[] { 1, 2, 3 }, new double[] { 1, 2 }));
    }

    [TestMethod]
    public void WeightedSquareEuclidean_LongerSecondVector_ThrowsArgumentException()
    {
        var distance = new WeightedSquareEuclidean(new double[] { 1, 1 });

        Assert.ThrowsExactly<ArgumentException>(() => distance.Distance(new double[] { 1, 2 }, new double[] { 1, 2, 3 }));
    }

    [TestMethod]
    public void Euclidean_EqualLengths_ReturnsDistance()
    {
        var distance = new Euclidean();

        Assert.AreEqual(5.0, distance.Distance(new double[] { 0, 0 }, new double[] { 3, 4 }), 1e-12);
    }
}
