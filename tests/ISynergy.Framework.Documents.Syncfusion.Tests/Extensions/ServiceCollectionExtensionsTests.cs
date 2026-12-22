using ISynergy.Framework.Documents.Abstractions.Services;
using ISynergy.Framework.Documents.Syncfusion.Extensions;
using ISynergy.Framework.Documents.Syncfusion.Options;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Globalization.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Documents.Syncfusion.Tests.Extensions;

/// <summary>
/// Tests the registration of the Syncfusion document integration. No document is generated.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    private static IConfiguration CreateConfiguration(string key, string value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })
            .Build();

    [TestMethod]
    public void AddDocumentsIntegration_Always_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddDocumentsIntegration(CreateConfiguration("SyncfusionLicenseOptions:LicenseKey", "key"));

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddDocumentsIntegration_LicenseKeyConfigured_BindsTheLicenseKey()
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(CreateConfiguration("SyncfusionLicenseOptions:LicenseKey", "license-123"));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SyncfusionLicenseOptions>>().Value;

        Assert.AreEqual("license-123", options.LicenseKey);
    }

    [TestMethod]
    public void AddDocumentsIntegration_LicenseKeyMissing_KeepsTheEmptyDefault()
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(CreateConfiguration("Other:Key", "value"));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SyncfusionLicenseOptions>>().Value;

        Assert.AreEqual(string.Empty, options.LicenseKey);
    }

    [TestMethod]
    public void AddDocumentsIntegration_WithPrefix_BindsFromThePrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(
            CreateConfiguration("Documents:SyncfusionLicenseOptions:LicenseKey", "prefixed-key"), "Documents:");
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SyncfusionLicenseOptions>>().Value;

        Assert.AreEqual("prefixed-key", options.LicenseKey);
    }

    [TestMethod]
    public void AddDocumentsIntegration_WithPrefix_IgnoresTheUnprefixedSection()
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(
            CreateConfiguration("SyncfusionLicenseOptions:LicenseKey", "license-123"), "Documents:");
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SyncfusionLicenseOptions>>().Value;

        Assert.AreEqual(string.Empty, options.LicenseKey);
    }

    [TestMethod]
    public void AddDocumentsIntegration_Always_RegistersTheDocumentAndLanguageServicesAsSingletons()
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(CreateConfiguration("SyncfusionLicenseOptions:LicenseKey", "key"));

        var document = services.Single(d => d.ServiceType == typeof(IDocumentService));
        var language = services.Single(d => d.ServiceType == typeof(ILanguageService));

        Assert.AreEqual(ServiceLifetime.Singleton, document.Lifetime);
        Assert.AreEqual("DocumentService", document.ImplementationType?.Name);
        Assert.AreEqual(ServiceLifetime.Singleton, language.Lifetime);
        Assert.AreEqual(typeof(LanguageService), language.ImplementationType);
    }

    [TestMethod]
    public void AddDocumentsIntegration_Resolved_ReturnsOneDocumentService()
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(CreateConfiguration("SyncfusionLicenseOptions:LicenseKey", "key"));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var first = provider.GetRequiredService<IDocumentService>();
        var second = provider.GetRequiredService<IDocumentService>();

        Assert.AreEqual("DocumentService", first.GetType().Name);
        Assert.AreSame(first, second);
    }

    [TestMethod]
    [DataRow("false", false)]
    [DataRow("true", true)]
    public void AddDocumentsIntegration_EnableTelemetrySetting_IsBound(string configured, bool expected)
    {
        var services = new ServiceCollection();
        services.AddDocumentsIntegration(CreateConfiguration("SyncfusionLicenseOptions:EnableTelemetry", configured));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SyncfusionLicenseOptions>>().Value;

        Assert.AreEqual(expected, options.EnableTelemetry);
    }
}
