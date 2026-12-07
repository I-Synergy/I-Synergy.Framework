using ISynergy.Framework.Mathematics.Environments;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Mathematics.Environment;

[TestClass]
public class REnvironmentTest : REnvironment
{
    [TestMethod]
    public void eyeTest()
    {
        Vec x = CreateVector(1, 2, 3, 4);

        Mat m = CreateMatrix(x, 2, 2);

        double[,] actual = m;
        Assert.AreEqual(1, actual[0, 0]);
        Assert.AreEqual(3, actual[0, 1]);
        Assert.AreEqual(2, actual[1, 0]);
        Assert.AreEqual(4, actual[1, 1]);
    }
}