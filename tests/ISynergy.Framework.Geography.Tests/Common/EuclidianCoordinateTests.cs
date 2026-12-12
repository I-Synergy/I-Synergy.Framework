using ISynergy.Framework.Geography.Global;
using ISynergy.Framework.Geography.Projection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Geography.Common;

/// <summary>
/// Class EuclidianCoordinateTests.
/// </summary>
[TestClass]
public class EuclidianCoordinateTests
{
    /// <summary>
    /// The projection
    /// </summary>
    private readonly GlobalMercatorProjection projection = new SphericalMercatorProjection();

    /// <summary>
    /// Defines the test method TestConstructor1.
    /// </summary>
    [TestMethod]
    public void TestConstructor1()
    {
        EuclidianCoordinate e = new(projection, -1, -2);
        Assert.AreEqual(-1, e.X);
        Assert.AreEqual(-2, e.Y);
    }

    /// <summary>
    /// Defines the test method TestConstructor2.
    /// </summary>
    [TestMethod]
    public void TestConstructor2()
    {
        EuclidianCoordinate e = new(projection, new double[] { -3, -4 });
        Assert.AreEqual(-3, e.X);
        Assert.AreEqual(-4, e.Y);
    }

    /// <summary>
    /// Defines the test method TestConstructor3.
    /// </summary>
    [TestMethod]
    public void TestConstructor3()
    {
        Assert.Throws<ArgumentException>(() => new EuclidianCoordinate(projection, new double[] { -3, -4, -5 }));
    }

    /// <summary>
    /// Defines the test method TestEquals1.
    /// </summary>
    [TestMethod]
    public void TestEquals1()
    {
        EuclidianCoordinate e1 = new(projection, -3, -4);
        EuclidianCoordinate e2 = new(projection, -3, -4);
        Assert.AreEqual(e1, e2);
    }

    ///// <summary>
    ///// Defines the test method TestEquals2.
    ///// </summary>
    ///// [TestMethod]
    //public void TestEquals2()
    //{
    //    var e1 = new EuclidianCoordinate(projection, -3, -4);
    //    var e2 = "123";
    //    Assert.AreNotSame(e1, e2);
    //}

    /// <summary>
    /// Defines the test method TestEquals3.
    /// </summary>
    [TestMethod]
    public void TestEquals3()
    {
        EuclidianCoordinate e1 = new(projection, -3, -4);
        EuclidianCoordinate e2 = new(new EllipticalMercatorProjection(), -3, -4);
        Assert.AreNotEqual(e1, e2);
    }

    /// <summary>
    /// Defines the test method TestEquals4.
    /// </summary>
    [TestMethod]
    public void TestEquals4()
    {
        EuclidianCoordinate e1 = new(projection, -3, -4);
        EuclidianCoordinate e2 = new(projection, -3 + 1e-13, -4);
        Assert.AreEqual(e1, e2);
    }

    /// <summary>
    /// Defines the test method TestEquals5.
    /// </summary>
    [TestMethod]
    public void TestEquals5()
    {
        EuclidianCoordinate e1 = new(projection, -3, -4);
        EuclidianCoordinate e2 = new(projection, -3, -4 + 1e-13);
        Assert.AreEqual(e1, e2);
    }

    /// <summary>
    /// Approximately equal coordinates are equal, so they must share a hash code (IEquatable contract).
    /// </summary>
    [TestMethod]
    public void GetHashCode_ApproximatelyEqualCoordinates_ReturnsSameHashCode()
    {
        EuclidianCoordinate e1 = new(projection, -3, -4);
        EuclidianCoordinate e2 = new(projection, -3, -4 + 1e-13);
        Assert.AreEqual(e1, e2);
        Assert.AreEqual(e1.GetHashCode(), e2.GetHashCode());
    }

    /// <summary>
    /// Defines the test method TestNotSameProjection.
    /// </summary>
    [TestMethod]
    public void TestNotSameProjection()
    {
        EuclidianCoordinate e1 = new(projection, -3, -4);
        EuclidianCoordinate e2 = new(new EllipticalMercatorProjection(), -3, -4);
        Assert.Throws<ArgumentException>(() => e1.DistanceTo(e2));
    }

    [TestMethod]
    public void GetHashCode_EqualCoordinates_ReturnsSameHashCode()
    {
        var projection = new EllipticalMercatorProjection();
        EuclidianCoordinate first = new(projection, -3, -4);
        EuclidianCoordinate second = new(projection, -3, -4);

        Assert.IsTrue(first.Equals(second));
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
    }

    [TestMethod]
    public void Equals_OtherObjectType_ReturnsFalse()
    {
        EuclidianCoordinate coordinate = new(new EllipticalMercatorProjection(), -3, -4);

        Assert.IsFalse(coordinate.Equals((object)"-3;-4"));
    }

    /// <summary>
    /// A coordinate without a projection is rejected at construction.
    /// </summary>
    [TestMethod]
    public void Constructor_NullProjection_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new EuclidianCoordinate(null!, -1, -2));
    }

    /// <summary>
    /// The array constructor also rejects a missing projection instead of failing later in distance or equality checks.
    /// </summary>
    [TestMethod]
    public void Constructor_NullProjectionFromArray_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new EuclidianCoordinate(null!, new double[] { -3, -4 }));
    }
}
