using ISynergy.Framework.Geography.Common;
using ISynergy.Framework.Geography.Global;

namespace ISynergy.Framework.Geography.Projection;

/// <summary>
/// This is the Mercator projection assuming the earth is a perfect sphere.
/// It's less exact, but the math is slightly easier and thus faster.
/// </summary>
public sealed class SphericalMercatorProjection : GlobalMercatorProjection, IEquatable<SphericalMercatorProjection>
{
    /// <summary>
    /// Instantiate a spherical Mercator projection
    /// </summary>
    public SphericalMercatorProjection() : base(Ellipsoid.Sphere)
    {
    }

    /// <summary>
    /// Two projections are considered equal if they are based on the same reference globe.
    /// </summary>
    /// <param name="other">The projection to compare against</param>
    /// <returns>True if they are equal</returns>
    public bool Equals(SphericalMercatorProjection? other)
    {
        return IsSameReferenceGlobe(other);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is MercatorProjection other && IsSameReferenceGlobe(other);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return ReferenceGlobe.GetHashCode();
    }

    /// <summary>
    /// Convert the Y coordinate (in meters) on a Mercator map back into the longitude
    /// </summary>
    /// <param name="y">The Y coordinate (in meters) on a Mercator map</param>
    /// <returns>The longitude (in degrees)</returns>
    public override double YToLatitude(double y)
    {
        var latitude = Angle.RadToDeg(2.0 * Math.Atan(Math.Exp(y / ReferenceGlobe.SemiMajorAxis)) - 0.5 * Math.PI);
        return NormalizeLatitude(latitude).Degrees;
    }

    /// <summary>
    /// Convert the longitude (n degrees) to an Y-coordinate (in meters) on a Mercator map
    /// </summary>
    /// <param name="latitude">The longitude in degrees</param>
    /// <returns>The Y coordinate in meters</returns>
    public override double LatitudeToY(Angle latitude)
    {
        return ReferenceGlobe.SemiMajorAxis * Math.Log(Math.Tan(Math.PI / 4.0 + latitude.Radians / 2.0));
    }
}
