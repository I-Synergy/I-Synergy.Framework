using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Geography.Projection;
using ISynergy.Framework.Globalization.Services;

namespace ISynergy.Framework.Geography.Common;

/// <summary>
/// Shared base of the two-dimensional coordinate types. It holds the coordinates, the owning projection
/// and the distance and proximity logic. It deliberately does not define equality: each concrete type
/// (<see cref="EuclidianCoordinate"/>, <see cref="Utm.UtmCoordinate"/>) implements its own
/// <see cref="IEquatable{T}"/>.
/// </summary>
public abstract class EuclidianCoordinateBase
{
    /// <summary>
    /// The default precision
    /// </summary>
    private const double DefaultPrecision = 1e-12;

    /// <summary>
    /// Initializes the shared coordinate state.
    /// </summary>
    /// <param name="projection">The projection owning these coordinates</param>
    /// <param name="x">The X coordinate</param>
    /// <param name="y">The Y coordinate</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="projection"/> is null.</exception>
    protected EuclidianCoordinateBase(MercatorProjection projection, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(projection);

        Projection = projection;
        X = x;
        Y = y;
    }

    /// <summary>
    /// The X coordinate
    /// </summary>
    /// <value>The x.</value>
    public double X { get; set; }

    /// <summary>
    /// The Y coordinate
    /// </summary>
    /// <value>The y.</value>
    public double Y { get; set; }

    /// <summary>
    /// The Mercator projection that owns these coordinates
    /// </summary>
    /// <value>The projection.</value>
    public MercatorProjection Projection { get; protected set; }

    /// <summary>
    /// Check whether another euclidian point belongs to the same projection
    /// </summary>
    /// <param name="other">The other point</param>
    /// <returns>True if they belong to the same projection, false otherwise</returns>
    public virtual bool IsSameProjection(EuclidianCoordinateBase other)
    {
        return other is not null && other.Projection.ReferenceGlobe.Equals(Projection.ReferenceGlobe);
    }

    /// <summary>
    /// Compute the euclidian distance to another point
    /// </summary>
    /// <param name="other">The other point</param>
    /// <returns>The distance</returns>
    /// <exception cref="ArgumentException"></exception>
    public virtual double DistanceTo(EuclidianCoordinateBase other)
    {
        if (!IsSameProjection(other))
            throw new ArgumentException(LanguageService.Default.GetString("POINT_NOT_SAME_PROJECTION"), nameof(other));

        return Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
    }

    /// <summary>
    /// Check wether another coordinate is close to this one in a given precision
    /// </summary>
    /// <param name="other">The other coordinate</param>
    /// <param name="precision">The precision (defaults to some small value)</param>
    /// <returns>True if the coordinates are nearly the same.</returns>
    public virtual bool IsApproximatelyEqual(
        EuclidianCoordinateBase other,
        double precision = DefaultPrecision)
    {
        if (!IsSameProjection(other))
            return false;

        return other.Projection.ReferenceGlobe.Equals(Projection.ReferenceGlobe) &&
                other.X.IsApproximatelyEqual(X, precision) &&
                other.Y.IsApproximatelyEqual(Y, precision);
    }
}
