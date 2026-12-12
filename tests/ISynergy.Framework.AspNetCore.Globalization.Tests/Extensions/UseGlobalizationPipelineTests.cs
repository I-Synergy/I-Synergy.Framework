using ISynergy.Framework.AspNetCore.Globalization.Enumerations;
using ISynergy.Framework.AspNetCore.Globalization.Options;
using ISynergy.Framework.AspNetCore.Globalization.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Globalization;

namespace ISynergy.Framework.AspNetCore.Globalization.Extensions;

[TestClass]
public class UseGlobalizationPipelineTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly string[] supportedCultures = ["en-US", "nl-NL"];

    [TestMethod]
    public async Task UseGlobalization_RouteProviderWithoutCultureSegment_HonoursQueryString()
    {
        using var host = await CreateHostAsync(RequestCultureProviderTypes.Route);
        using var client = host.GetTestClient();

        var culture = await client.GetStringAsync("/home?culture=nl-NL", TestContext.CancellationToken);

        Assert.AreEqual("nl-NL", culture);
    }

    [TestMethod]
    public async Task UseGlobalization_RouteProviderWithCultureSegment_UsesTheRouteCulture()
    {
        using var host = await CreateHostAsync(RequestCultureProviderTypes.Route);
        using var client = host.GetTestClient();

        var culture = await client.GetStringAsync("/nl-NL/home?culture=en-US", TestContext.CancellationToken);

        Assert.AreEqual("nl-NL", culture);
    }

    [TestMethod]
    public async Task UseGlobalization_RouteProviderWithoutCultureAnywhere_UsesTheDefaultCulture()
    {
        using var host = await CreateHostAsync(RequestCultureProviderTypes.Route);
        using var client = host.GetTestClient();

        var culture = await client.GetStringAsync("/home", TestContext.CancellationToken);

        Assert.AreEqual("en-US", culture);
    }

    private static async Task<IHost> CreateHostAsync(RequestCultureProviderTypes providerType)
    {
        var host = new HostBuilder()
            .ConfigureWebHost(webHost =>
            {
                webHost.UseTestServer();
                webHost.ConfigureServices(services =>
                {
                    services.Configure<GlobalizationOptions>(options =>
                    {
                        options.DefaultCulture = "en-US";
                        options.SupportedCultures = supportedCultures;
                        options.ProviderType = providerType;
                    });

                    services.AddSingleton<RouteDataRequestCultureProvider>();
                });
                webHost.Configure(app =>
                {
                    app.UseGlobalization();
                    app.Run(context => context.Response.WriteAsync(CultureInfo.CurrentUICulture.Name));
                });
            })
            .Build();

        await host.StartAsync();
        return host;
    }
}
