using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Globalization.Extensions;

[TestClass]
public class DateTimeKindPreservationTests
{
    private static readonly DateTime UtcInput = new(2026, 3, 15, 14, 30, 0, DateTimeKind.Utc);

    [TestMethod]
    public void ToStartOfDay_UtcInput_KeepsUtcKind()
    {
        Assert.AreEqual(DateTimeKind.Utc, UtcInput.ToStartOfDay().Kind);
    }

    [TestMethod]
    public void ToEndOfDay_UtcInput_KeepsUtcKind()
    {
        Assert.AreEqual(DateTimeKind.Utc, UtcInput.ToEndOfDay().Kind);
    }

    [TestMethod]
    public void ToStartOfMonth_UtcInput_KeepsUtcKind()
    {
        Assert.AreEqual(DateTimeKind.Utc, UtcInput.ToStartOfMonth().Kind);
    }

    [TestMethod]
    public void ToEndOfMonth_UtcInput_KeepsUtcKind()
    {
        Assert.AreEqual(DateTimeKind.Utc, UtcInput.ToEndOfMonth().Kind);
    }

    [TestMethod]
    public void ToStartOfQuarter_UtcInput_KeepsUtcKind()
    {
        Assert.AreEqual(DateTimeKind.Utc, UtcInput.ToStartOfQuarter().Kind);
    }

    [TestMethod]
    public void ToStartOfDay_UnspecifiedInput_StaysUnspecified()
    {
        var input = new DateTime(2026, 3, 15, 14, 30, 0, DateTimeKind.Unspecified);

        Assert.AreEqual(DateTimeKind.Unspecified, input.ToStartOfDay().Kind);
    }
}
