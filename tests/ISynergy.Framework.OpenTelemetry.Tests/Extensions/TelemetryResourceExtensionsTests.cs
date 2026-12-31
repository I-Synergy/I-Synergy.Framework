using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OpenTelemetry.Resources;

namespace ISynergy.Framework.OpenTelemetry.Extensions.Tests;

[TestClass]
public class TelemetryResourceExtensionsTests
{
    private static string? Attribute(ResourceBuilder builder, string key) =>
        builder.Build().Attributes.Single(attribute => attribute.Key == key).Value as string;

    [TestMethod]
    public void AddApplication_ReportsTheAssemblyNameAndVersion()
    {
        var infoService = new InfoService();
        infoService.LoadAssembly(typeof(TelemetryResourceExtensionsTests).Assembly);

        var builder = ResourceBuilder.CreateEmpty().AddApplication(infoService);

        Assert.AreEqual("ISynergy.Framework.OpenTelemetry.Tests", Attribute(builder, "service.name"));
        Assert.AreEqual(infoService.ProductVersion.ToString(), Attribute(builder, "service.version"));
    }

    [TestMethod]
    [DataRow("MyProduct.App", "Android", "MyProduct.App (Android)")]
    [DataRow("MyProduct.Service.Api", null, "MyProduct.Service.Api")]
    [DataRow("", null, "My product")]
    [DataRow("", "iOS", "My product (iOS)")]
    public void AddApplication_AddsThePlatformAndFallsBackToTheProduct(string applicationName, string? platform, string expected)
    {
        var infoService = new Mock<IInfoService>();
        infoService.SetupGet(info => info.ApplicationName).Returns(applicationName);
        infoService.SetupGet(info => info.ProductName).Returns("My product");
        infoService.SetupGet(info => info.ProductVersion).Returns(new Version(1, 2, 3));

        var builder = ResourceBuilder.CreateEmpty().AddApplication(infoService.Object, platform);

        Assert.AreEqual(expected, Attribute(builder, "service.name"));
    }

    [TestMethod]
    public void AddClientApplication_NamesThePlatformItRunsOn()
    {
        var infoService = new InfoService();
        infoService.LoadAssembly(typeof(TelemetryResourceExtensionsTests).Assembly);

        var name = Attribute(ResourceBuilder.CreateEmpty().AddClientApplication(infoService), "service.name");

        var expected = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "macOS" : "Linux";
        Assert.AreEqual($"ISynergy.Framework.OpenTelemetry.Tests ({expected})", name);
    }
}
