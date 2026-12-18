using ISynergy.Framework.KeyVault.Abstractions.Services;
using ISynergy.Framework.KeyVault.OpenBao.Extensions;
using ISynergy.Framework.KeyVault.OpenBao.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.KeyVault.OpenBao.Tests.Extensions;

/// <summary>
/// Tests that AppRole configuration takes precedence over the token provider. The token provider throws if it is
/// called, so a resolved client proves that the AppRole path did not read a token.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsAppRoleTests
{
    private sealed class ThrowingTokenProvider : IVaultTokenProvider
    {
        public string GetToken() => throw new InvalidOperationException("The token provider must not be used when AppRole is configured.");
    }

    private static IConfigurationRoot CreateConfiguration(IDictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [TestMethod]
    public void Resolve_AppRoleConfigured_DoesNotCallTheTokenProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IVaultTokenProvider>(new ThrowingTokenProvider());
        services.AddOpenBaoKeyVaultIntegration(CreateConfiguration(new Dictionary<string, string?>
        {
            ["KeyVaultOptions:Uri"] = "http://openbao.local:8200",
            ["KeyVaultOptions:AppRoleRoleId"] = "role-id",
            ["KeyVaultOptions:AppRoleSecretId"] = "secret-id"
        }));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var service = provider.GetRequiredService<IKeyVaultService>();

        Assert.IsInstanceOfType<OpenBaoKeyVaultService>(service);
    }

    [TestMethod]
    public void Resolve_AppRoleRoleIdWithoutSecretId_ThrowsWithClearMessage()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateConfiguration(new Dictionary<string, string?>
        {
            ["KeyVaultOptions:Uri"] = "http://openbao.local:8200",
            ["KeyVaultOptions:AppRoleRoleId"] = "role-id"
        }));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetRequiredService<IKeyVaultService>());

        StringAssert.Contains(ex.Message, "AppRoleSecretId");
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_AppRoleSettings_AreBound()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateConfiguration(new Dictionary<string, string?>
        {
            ["KeyVaultOptions:AppRoleRoleId"] = "role-id",
            ["KeyVaultOptions:AppRoleSecretId"] = "secret-id",
            ["KeyVaultOptions:AppRoleMountPath"] = "custom-approle"
        }));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ISynergy.Framework.KeyVault.Options.KeyVaultOptions>>().Value;

        Assert.AreEqual("role-id", options.AppRoleRoleId);
        Assert.AreEqual("secret-id", options.AppRoleSecretId);
        Assert.AreEqual("custom-approle", options.AppRoleMountPath);
    }

    [TestMethod]
    public void AddOpenBaoKeyVaultIntegration_AllowRootTokenFallback_IsBoundFromConfiguration()
    {
        var services = new ServiceCollection();
        services.AddOpenBaoKeyVaultIntegration(CreateConfiguration(new Dictionary<string, string?>
        {
            ["VaultStateOptions:AllowRootTokenFallback"] = "true"
        }));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ISynergy.Framework.KeyVault.Options.VaultStateOptions>>().Value;

        Assert.IsTrue(options.AllowRootTokenFallback);
    }
}
