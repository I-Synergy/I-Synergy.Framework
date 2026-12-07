#region calculations.usings
using ISynergy.Framework.Financial;
using ISynergy.Framework.Geography.Common;
using ISynergy.Framework.Geography.Geodetic;
using ISynergy.Framework.Geography.Global;
using ISynergy.Framework.Mathematics.Distances;
using ISynergy.Framework.Mathematics.Statistics;
using ISynergy.Framework.Physics.Services;
#endregion

namespace ISynergy.Framework.Skills.Calculations.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-calculations/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class CalculationsExamples
{
    public static decimal NetAmount(decimal gross)
    {
#region calculations.vat
        return Vat.CalculateAmountFromAmountIncludingVAT(21m, gross);
#endregion
    }

    public static decimal Change(decimal previous, decimal actual)
    {
#region calculations.percentage
        return Percentage.CalculatePercentageAmountOfAmount(previous, actual);
#endregion
    }

    public static bool IsValidAccount(string account)
    {
#region calculations.eleven-test
        return Banking.ElevenTest(account);
#endregion
    }

    public static double DistanceInMeters()
    {
#region calculations.geodesic
        var amsterdam = new GlobalCoordinates(new Angle(52.3676), new Angle(4.9041));
        var paris = new GlobalCoordinates(new Angle(48.8566), new Angle(2.3522));

        var calculator = new GeodeticCalculator(Ellipsoid.WGS84);
        GeodeticCurve curve = calculator.CalculateGeodeticCurve(amsterdam, paris);
        return curve.EllipsoidalDistance;
#endregion
    }

    public static double Convert(double feet)
    {
#region calculations.units
        var service = new UnitConversionService();
        return service.Convert("ft", feet, "m");
#endregion
    }

    public static (double Mean, double StandardDeviation) Describe(double[] samples)
    {
#region calculations.statistics
        double mean = samples.Mean();
        double standardDeviation = samples.StandardDeviation(unbiased: false);
        return (mean, standardDeviation);
#endregion
    }

    public static double Distance(double[] first, double[] second)
    {
#region calculations.distance
        var euclidean = new Euclidean();
        return euclidean.Distance(first, second);
#endregion
    }
}
