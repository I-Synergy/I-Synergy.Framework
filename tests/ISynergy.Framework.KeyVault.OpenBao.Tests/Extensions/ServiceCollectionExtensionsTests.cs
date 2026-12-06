using ISynergy.Framework.KeyVault.Abstractions.Services;
using ISynergy.Framework.KeyVault.OpenBao.Extensions;
using ISynergy.Framework.KeyVault.OpenBao.Services;
using ISynergy.Framework.KeyVault.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.KeyVault.OpenBao.Tests.Extensions;

/// <summary>
/// Tests the registration of the OpenBao integration. Only the container is built; the vault client that is created
/// for <see cref="IKeyVaultService"/> never sends a request.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    private sealed class FixedTokenProvider(string token) : IVaultTokenProvider
    {
        public string GetToken() => token;
    }

    private static IConfigurationRoot CreateConfiguration(IDictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static IConfigurationRoot CreateFullConfiguration() =>
        CreateConfiguration(new Dictionary<string, string?>
        {
            ["KeyVaultOptions:Uri"] = "http://openbao.local:8200",
            ["KeyVaultOptions:Token"] = "configured-token",
            ["VaultStateOptions:StateDirectory"] = "custom/state"
        });

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_Always_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_ConfigurationPresent_BindsKeyVaultOptions()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<KeyVaultOptions>>().Value;

        Assert.AreEqual("http://openbao.local:8200", options.Uri);
#pragma warning disable CS0618 // The obsolete Token is still bound for backward compatibility.
        Assert.AreEqual("configured-token", options.Token);
#pragma warning restore CS0618
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_ConfigurationPresent_BindsVaultStateOptions()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<VaultStateOptions>>().Value;

        Assert.AreEqual("custom/state", options.StateDirectory);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_ConfigurationMissing_KeepsOptionDefaults()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateConfiguration(new Dictionary<string, string?>()));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var keyVaultOptions = provider.GetRequiredService<IOptions<KeyVaultOptions>>().Value;
        var stateOptions = provider.GetRequiredService<IOptions<VaultStateOptions>>().Value;

        Assert.AreEqual(string.Empty, keyVaultOptions.Uri);
        Assert.AreEqual(".secrets/vault-state", stateOptions.StateDirectory);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_ConfigurationReloaded_MonitorsSeeTheNewValues()
    {
        var configuration = CreateFullConfiguration();
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(configuration);
        using var provider = services.BuildServiceProvider(validateScopes: true);
        var monitor = provider.GetRequiredService<IOptionsMonitor<KeyVaultOptions>>();
        var stateMonitor = provider.GetRequiredService<IOptionsMonitor<VaultStateOptions>>();

        configuration["KeyVaultOptions:Uri"] = "http://moved.local:8200";
        configuration["VaultStateOptions:StateDirectory"] = "moved/state";

        Assert.AreEqual("http://moved.local:8200", monitor.CurrentValue.Uri);
        Assert.AreEqual("moved/state", stateMonitor.CurrentValue.StateDirectory);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_Always_ResolvesTheOpenBaoTokenProviderAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var first = provider.GetRequiredService<IVaultTokenProvider>();
        var second = provider.GetRequiredService<IVaultTokenProvider>();

        Assert.IsInstanceOfType<OpenBaoVaultTokenProvider>(first);
        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_ConfiguredToken_IsUsedByTheResolvedTokenProvider()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var token = provider.GetRequiredService<IVaultTokenProvider>().GetToken();

        Assert.AreEqual("configured-token", token);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_TokenProviderAlreadyRegistered_KeepsTheExistingProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IVaultTokenProvider>(new FixedTokenProvider("custom"));
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var resolved = provider.GetRequiredService<IVaultTokenProvider>();

        Assert.IsInstanceOfType<FixedTokenProvider>(resolved);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_Resolved_ReturnsOneSingletonOpenBaoKeyVaultService()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var first = provider.GetRequiredService<IKeyVaultService>();
        var second = provider.GetRequiredService<IKeyVaultService>();

        Assert.IsInstanceOfType<OpenBaoKeyVaultService>(first);
        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_UriNotConfigured_ThrowsWhenTheKeyVaultServiceIsResolved()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateConfiguration(new Dictionary<string, string?>
        {
            ["KeyVaultOptions:Token"] = "configured-token"
        }));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var exception = Assert.ThrowsExactly<InvalidOperationException>(
            () => provider.GetRequiredService<IKeyVaultService>());

        StringAssert.Contains(exception.Message, "KeyVaultOptions:Uri");
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_KeyVaultServiceAlreadyRegistered_KeepsTheExistingService()
    {
        var existing = new OpenBaoKeyVaultService(new VaultSharp.VaultClient(
            new VaultSharp.VaultClientSettings("http://existing.local:8200", new VaultSharp.V1.AuthMethods.Token.TokenAuthMethodInfo("t"))));
        var services = new ServiceCollection();
        services.AddSingleton<IKeyVaultService>(existing);
        services.AddOpenBaoKeyVaultIntegration(CreateFullConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        Assert.AreSame(existing, provider.GetRequiredService<IKeyVaultService>());
    }
}
