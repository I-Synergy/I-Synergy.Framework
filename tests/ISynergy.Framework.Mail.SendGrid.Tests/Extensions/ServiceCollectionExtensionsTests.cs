using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.Models;
using ISynergy.Framework.Mail.SendGrid.Extensions;
using ISynergy.Framework.Mail.SendGrid.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Mail.SendGrid.Tests.Extensions;

/// <summary>
/// Tests the registration of the SendGrid mail integration. The container is built and the mail service is created,
/// but no mail is sent and nothing connects to SendGrid.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    private sealed class ExistingMailService : IMailService
    {
        public Task<bool> SendEmailAsync(MailMessage emailMessage, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private static IConfiguration CreateConfiguration(string prefix = "") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{prefix}SendGridMailOptions:ClientId"] = "client-1",
                [$"{prefix}SendGridMailOptions:ClientSecret"] = "secret-1",
                [$"{prefix}SendGridMailOptions:Endpoint"] = "https://mail.test",
                [$"{prefix}SendGridMailOptions:EmailAddress"] = "noreply@test.example",
                [$"{prefix}SendGridMailOptions:Sender"] = "Test Sender",
                [$"{prefix}SendGridMailOptions:Key"] = "SG.test-key"
            })
            .Build();

    [TestMethod]
    public void AddSendGridMailIntegration_Always_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddSendGridMailIntegration(CreateConfiguration());

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddSendGridMailIntegration_AllValuesConfigured_BindsEveryOption()
    {
        var services = new ServiceCollection();
        services.AddSendGridMailIntegration(CreateConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SendGridMailOptions>>().Value;

        Assert.AreEqual("client-1", options.ClientId);
        Assert.AreEqual("secret-1", options.ClientSecret);
        Assert.AreEqual("https://mail.test", options.Endpoint);
        Assert.AreEqual("noreply@test.example", options.EmailAddress);
        Assert.AreEqual("Test Sender", options.Sender);
        Assert.AreEqual("SG.test-key", options.Key);
    }

    [TestMethod]
    public void AddSendGridMailIntegration_ValuesMissing_KeepsTheDefaults()
    {
        var services = new ServiceCollection();
        services.AddSendGridMailIntegration(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SendGridMailOptions>>().Value;

        Assert.IsNull(options.ClientId);
        Assert.IsNull(options.ClientSecret);
        Assert.IsNull(options.Endpoint);
        Assert.AreEqual(string.Empty, options.EmailAddress);
        Assert.AreEqual(string.Empty, options.Sender);
        Assert.AreEqual(string.Empty, options.Key);
    }

    [TestMethod]
    public void AddSendGridMailIntegration_WithPrefix_BindsFromThePrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddSendGridMailIntegration(CreateConfiguration("Mail:"), "Mail:");
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SendGridMailOptions>>().Value;

        Assert.AreEqual("SG.test-key", options.Key);
        Assert.AreEqual("noreply@test.example", options.EmailAddress);
    }

    [TestMethod]
    public void AddSendGridMailIntegration_WithPrefix_IgnoresTheUnprefixedSection()
    {
        var services = new ServiceCollection();
        services.AddSendGridMailIntegration(CreateConfiguration(), "Mail:");
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var options = provider.GetRequiredService<IOptions<SendGridMailOptions>>().Value;

        Assert.AreEqual(string.Empty, options.Key);
    }

    [TestMethod]
    public void AddSendGridMailIntegration_Resolved_ReturnsOneSingletonMailService()
    {
        var services = new ServiceCollection();
        services.AddSendGridMailIntegration(CreateConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var first = provider.GetRequiredService<IMailService>();
        var second = provider.GetRequiredService<IMailService>();

        Assert.AreSame(first, second);
        Assert.AreEqual(
            ServiceLifetime.Singleton,
            services.Single(d => d.ServiceType == typeof(IMailService)).Lifetime);
    }

    [TestMethod]
    public void AddSendGridMailIntegration_KeyNotConfigured_ThrowsWhenTheMailServiceIsResolved()
    {
        var services = new ServiceCollection();
        services.AddSendGridMailIntegration(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SendGridMailOptions:EmailAddress"] = "noreply@test.example",
                ["SendGridMailOptions:Sender"] = "Test Sender"
            })
            .Build());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        Assert.ThrowsExactly<ArgumentNullException>(() => provider.GetRequiredService<IMailService>());
    }

    [TestMethod]
    public void AddSendGridMailIntegration_MailServiceAlreadyRegistered_KeepsTheExistingService()
    {
        var existing = new ExistingMailService();
        var services = new ServiceCollection();
        services.AddSingleton<IMailService>(existing);
        services.AddSendGridMailIntegration(CreateConfiguration());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        Assert.AreSame(existing, provider.GetRequiredService<IMailService>());
    }
}
