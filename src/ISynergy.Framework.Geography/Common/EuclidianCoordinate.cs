using ISynergy.Framework.Geography.Projection;
using ISynergy.Framework.Globalization.Services;

namespace ISynergy.Framework.Geography.Common;

/// <summary>
/// This class specifically models two-dimensional points in a flat plane
/// </summary>
public sealed class EuclidianCoordinate : EuclidianCoordinateBase, IEquatable<EuclidianCoordinate>
{
    /// <summary>
    /// Instantiate a new point
    /// </summary>
    /// <param name="projection">The projection owning these coordinates</param>
    /// <param name="x">The X coordinate</param>
    /// <param name="y">The Y coordinate</param>
    public EuclidianCoordinate(MercatorProjection projection, double x, double y)
        : base(projection, x, y)
    {
    }

    /// <summary>
    /// The default coordinates (X and Y are zero)
    /// </summary>
    /// <param name="projection">The projection owning these coordinates</param>
    public EuclidianCoordinate(MercatorProjection projection) : this(projection, 0.0, 0.0)
    {
    }

    /// <summary>
    /// Instantiate a new point from a coordinate array
    /// </summary>
    /// <param name="projection">The projection owning these coordinates</param>
    /// <param name="xy">List of xy coordinates</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="xy"/> does not contain exactly 2 elements.</exception>
    public EuclidianCoordinate(MercatorProjection projection, IReadOnlyList<double> xy)
        : base(projection, RequireTwoDimensions(xy)[0], xy[1])
    {
    }

    /// <summary>
    /// Test another coordinate to be the same coordinates.
    /// </summary>
    /// <param name="other">The coordinates to test</param>
    /// <returns>True if this is the same coordinate</returns>
    public bool Equals(EuclidianCoordinate? other)
    {
        return other is not null && IsApproximatelyEqual(other);
    }

    /// <summary>
    /// Test another object to be the same coordinates.
    /// </summary>
    /// <param name="obj">The object to test</param>
    /// <returns>True if the object is the same coordinate</returns>
    public override bool Equals(object? obj)
    {
        return obj is EuclidianCoordinate coordinate && Equals(coordinate);
    }

    /// <summary>
    /// The hash code is based on the reference globe only. Equal coordinates always share a projection,
    /// and therefore a globe, so equal instances produce equal hash codes even though the coordinate
    /// comparison is approximate.
    /// </summary>
    /// <returns>A hash code for this instance, suitable for use in hashing algorithms and data structures like a hash table.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(Projection.ReferenceGlobe.SemiMajorAxis, Projection.ReferenceGlobe.Flattening);
    }

    private static IReadOnlyList<double> RequireTwoDimensions(IReadOnlyList<double> xy)
    {
        if (xy.Count != 2)
            throw new ArgumentException(LanguageService.Default.GetString("COORD_ARRAY_MUST_BE_2DIM"), nameof(xy));

        return xy;
    }
}
