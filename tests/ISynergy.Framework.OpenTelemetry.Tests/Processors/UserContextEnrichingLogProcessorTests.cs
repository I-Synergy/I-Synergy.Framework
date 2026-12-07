using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;
using Moq;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace ISynergy.Framework.OpenTelemetry.Processors.Tests;

[TestClass]
public class UserContextEnrichingLogProcessorTests
{
    [TestMethod]
    public void OnEnd_RecordWithTemplateValues_KeepsTheValuesAndAddsTheApplicationContext()
    {
        var info = new Mock<IInfoService>();
        info.Setup(x => x.ProductName).Returns("Test product");
        info.Setup(x => x.ProductVersion).Returns(new Version(1, 2, 3));

        var captured = new CapturingLogProcessor();

        using var factory = LoggerFactory.Create(builder => builder.AddOpenTelemetry(options =>
        {
            options.ParseStateValues = true;
            options.AddProcessor(new UserContextEnrichingLogProcessor(new Mock<IContext>().Object, info.Object));
            options.AddProcessor(captured);
        }));

        factory.CreateLogger("Test").LogInformation("Order {OrderId} placed", 42);

        Assert.IsTrue(captured.Attributes.Any(a => a.Key == "OrderId" && Equals(a.Value, 42)),
            "The template value of the record must survive the enrichment.");
        Assert.IsTrue(captured.Attributes.Any(a => a.Key == "ProductName" && Equals(a.Value, "Test product")));
        Assert.IsTrue(captured.Attributes.Any(a => a.Key == "ProductVersion" && Equals(a.Value, new Version(1, 2, 3))));
    }

    private sealed class CapturingLogProcessor : BaseProcessor<LogRecord>
    {
        public IReadOnlyList<KeyValuePair<string, object?>> Attributes { get; private set; } = [];

        public override void OnEnd(LogRecord data)
        {
            // Copy the values: the record can be reused after the processors return.
            Attributes = (data.Attributes ?? []).ToList();
        }
    }
}
