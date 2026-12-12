using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class WebApplicationExtensionsTest
{
    public TestContext TestContext { get; set; } = null!;

    private static async Task<WebApplication> BuildAppAsync(bool registerPolicies, bool useOutputCache, bool useRequestTimeouts)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        if (useOutputCache)
            builder.Services.AddOutputCache();

        if (useRequestTimeouts)
            builder.Services.AddRequestTimeouts();

        if (registerPolicies)
            builder.Services.AddDefaultHealthPolicies();

        var app = builder.Build();

        if (useOutputCache)
            app.UseOutputCache();

        if (useRequestTimeouts)
            app.UseRequestTimeouts();

        app.MapDefaultHealthEndpoints();
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app) =>
        ((TestServer)app.Services.GetRequiredService<IServer>()).CreateClient();

    [TestMethod]
    public void AddDefaultHealthPolicies_RegistersHealthChecksRequestTimeoutPolicy()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDefaultHealthPolicies();

        var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptions<RequestTimeoutOptions>>().Value;

        Assert.IsTrue(options.Policies.ContainsKey("HealthChecks"));
    }

    [TestMethod]
    public void AddDefaultHealthPolicies_Always_ReturnsSameServiceCollection()
    {
        var builder = WebApplication.CreateBuilder();

        var result = builder.Services.AddDefaultHealthPolicies();

        Assert.AreSame(builder.Services, result);
    }

    [TestMethod]
    public async Task MapDefaultHealthEndpoints_HealthRouteWithHelper_Returns200()
    {
        await using var app = await BuildAppAsync(registerPolicies: true, useOutputCache: true, useRequestTimeouts: true);
        using var client = CreateClient(app);

        var response = await client.GetAsync("/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task MapDefaultHealthEndpoints_AliveRouteWithHelper_Returns200()
    {
        await using var app = await BuildAppAsync(registerPolicies: true, useOutputCache: true, useRequestTimeouts: true);
        using var client = CreateClient(app);

        var response = await client.GetAsync("/alive", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task MapDefaultHealthEndpoints_RequestTimeoutsWithoutHelper_ThrowsInvalidOperationException()
    {
        // Documents the failure the helper prevents: the timeout middleware looks up the
        // "HealthChecks" policy, which the library does not register by itself.
        await using var app = await BuildAppAsync(registerPolicies: false, useOutputCache: false, useRequestTimeouts: true);
        using var client = CreateClient(app);

        InvalidOperationException? exception = null;
        try
        {
            await client.GetAsync("/health", TestContext.CancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            exception = ex;
        }

        Assert.IsNotNull(exception);
    }

    [TestMethod]
    public async Task MapDefaultHealthEndpoints_HealthRouteWithOutputCache_ServesSecondResponseFromCache()
    {
        await using var app = await BuildAppAsync(registerPolicies: true, useOutputCache: true, useRequestTimeouts: false);
        using var client = CreateClient(app);

        var first = await client.GetAsync("/health", TestContext.CancellationToken);
        var second = await client.GetAsync("/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, second.StatusCode);
        Assert.IsTrue(second.Headers.Contains("Age"));
    }

    [TestMethod]
    public async Task MapDefaultHealthEndpoints_HealthAndAliveRoutes_DeclareProducesMetadata()
    {
        await using var app = await BuildAppAsync(registerPolicies: true, useOutputCache: false, useRequestTimeouts: false);
        var endpoints = app.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        foreach (var path in new[] { "/health", "/alive" })
        {
            var endpoint = endpoints
                .OfType<RouteEndpoint>()
                .Single(e => e.RoutePattern.RawText == path);

            var produces = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().ToList();

            var success = produces.SingleOrDefault(m => m.StatusCode == StatusCodes.Status200OK);
            var unavailable = produces.SingleOrDefault(m => m.StatusCode == StatusCodes.Status503ServiceUnavailable);

            Assert.IsNotNull(success, $"{path} does not declare 200");
            Assert.IsNotNull(unavailable, $"{path} does not declare 503");
            Assert.Contains("text/plain", success.ContentTypes);
            Assert.Contains("text/plain", unavailable.ContentTypes);
        }
    }
}
