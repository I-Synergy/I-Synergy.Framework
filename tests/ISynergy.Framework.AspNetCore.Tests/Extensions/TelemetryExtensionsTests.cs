using ISynergy.Framework.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Trace;

namespace ISynergy.Framework.AspNetCore.Extensions.Tests;

[TestClass]
public class TelemetryExtensionsTests
{
    [TestMethod]
    [DataRow("/health", false)]
    [DataRow("/health/ready", false)]
    [DataRow("/alive", false)]
    [DataRow("/healthy-recipes", true)]
    [DataRow("/", true)]
    public void AddTelemetry_DoesNotTraceHealthRequests(string path, bool expected)
    {
        var builder = WebApplication.CreateBuilder();
        var infoService = new InfoService();
        infoService.LoadAssembly(typeof(TelemetryExtensionsTests).Assembly);

        // The application adds its own options, as every service does. That must not undo the filter.
        builder.Logging.AddTelemetry(builder, infoService, tracing => tracing
            .AddAspNetCoreInstrumentation(options => options.RecordException = true));

        using var app = builder.Build();
        app.Services.GetRequiredService<TracerProvider>();
        var options = app.Services.GetRequiredService<IOptionsMonitor<AspNetCoreTraceInstrumentationOptions>>().CurrentValue;
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        Assert.IsNotNull(options.Filter);
        Assert.AreEqual(expected, options.Filter(context));
        Assert.IsTrue(options.RecordException);
    }
}
