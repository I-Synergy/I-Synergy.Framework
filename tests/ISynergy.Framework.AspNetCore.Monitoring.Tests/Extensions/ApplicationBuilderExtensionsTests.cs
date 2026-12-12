using ISynergy.Framework.AspNetCore.Monitoring.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.AspNetCore.Monitoring.Extensions;

[TestClass()]
public class ApplicationBuilderExtensionsTests
{
    [TestMethod()]
    public async Task UseMonitorSignalR_Default_RequiresTheOpenIddictScheme()
    {
        await using var app = await CreateAppAsync(null);

        var authorize = GetMonitorAuthorizeData(app);

        Assert.AreEqual("OpenIddict.Validation.AspNetCore", authorize.AuthenticationSchemes);
    }

    [TestMethod()]
    public async Task UseMonitorSignalR_ConfiguredScheme_RequiresThatScheme()
    {
        await using var app = await CreateAppAsync(options => options.AuthenticationScheme = "Bearer");

        var authorize = GetMonitorAuthorizeData(app);

        Assert.AreEqual("Bearer", authorize.AuthenticationSchemes);
    }

    [TestMethod()]
    public async Task UseMonitorSignalR_NullScheme_RequiresAuthenticationWithTheDefaultScheme()
    {
        await using var app = await CreateAppAsync(options => options.AuthenticationScheme = null);

        var authorize = GetMonitorAuthorizeData(app);

        Assert.IsTrue(string.IsNullOrEmpty(authorize.AuthenticationSchemes));
    }

    private static async Task<WebApplication> CreateAppAsync(Action<MonitorSignalROptions>? configure)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddMonitorSignalR<object>(configure);

        var app = builder.Build();
        app.UseRouting();
        app.UseMonitorSignalR();
        await app.StartAsync();

        return app;
    }

    private static AuthorizeAttribute GetMonitorAuthorizeData(WebApplication app)
    {
        var endpoint = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == "/monitor");

        return endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Single() as AuthorizeAttribute
            ?? throw new InvalidOperationException("The monitor hub endpoint has no authorization metadata.");
    }
}
