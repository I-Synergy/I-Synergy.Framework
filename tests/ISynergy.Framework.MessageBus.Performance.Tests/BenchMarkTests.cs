using ISynergy.Framework.MessageBus.Performance.Benchmarks;

namespace ISynergy.Framework.MessageBus.Performance;

[TestClass]
public class BenchMarkTests
{
    [TestMethod]
    public void Json_SerializesAndDeserializesTheModel()
    {
        // Uses the source-generated metadata; throws if the model, including its object-typed exception, cannot be handled.
        var benchmark = new BenchMark();

        benchmark.Json();

        Assert.IsNotNull(benchmark);
    }

    [TestMethod]
    public void GetTestObject_CarriesTheGivenData()
    {
        var model = BenchMark.GetTestObject([1, 2, 3]);

        Assert.AreSequenceEqual(new byte[] { 1, 2, 3 }, model.Data);
        Assert.IsInstanceOfType<ArgumentException>(model.Exception);
    }
}
