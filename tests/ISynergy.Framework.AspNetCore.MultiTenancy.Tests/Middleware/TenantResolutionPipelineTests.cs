using System.Security.Claims;
using System.Text.Encodings.Web;
using ISynergy.Framework.AspNetCore.MultiTenancy.Extensions;
using ISynergy.Framework.Core.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.MultiTenancy.Middleware;

/// <summary>
/// Runs the middleware in a real pipeline, with <c>UseAuthentication()</c> and a test authentication scheme.
/// The request header <c>X-Test-Tenant</c> makes the test scheme authenticate with that tenant claim.
/// </summary>
[TestClass]
public class TenantResolutionPipelineTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string TestScheme = "Test";

    [TestInitialize]
    public void ResetContext() => TenantContext.Set(Guid.Empty, string.Empty);

    private static async Task<IHost> StartAsync(bool authenticationFirst, bool requireTenant = true)
    {
        var host = new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddAuthentication(TestScheme)
                        .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestScheme, _ => { });
                    services.AddMultiTenancyIntegration(options => options.RequireTenant = requireTenant);
                })
                .Configure(app =>
                {
                    if (authenticationFirst)
                    {
                        app.UseAuthentication();
                        app.UseMultiTenancyMiddleware();
                    }
                    else
                    {
                        app.UseMultiTenancyMiddleware();
                        app.UseAuthentication();
                    }

                    app.Run(context =>
                    {
                        context.Response.Headers["X-Tenant"] = TenantContext.TenantId.ToString();
                        return context.Response.WriteAsync("ok");
                    });
                }))
            .Build();

        await host.StartAsync();
        return host;
    }

    [TestMethod]
    public async Task Pipeline_AnonymousRequestInCorrectOrder_PassesWithEmptyTenant()
    {
        using var host = await StartAsync(authenticationFirst: true);
        var client = host.GetTestClient();

        var response = await client.GetAsync("/login", TestContext.CancellationToken);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(Guid.Empty.ToString(), response.Headers.GetValues("X-Tenant").Single());
    }

    [TestMethod]
    public async Task Pipeline_AuthenticatedRequestInCorrectOrder_ResolvesTenant()
    {
        using var host = await StartAsync(authenticationFirst: true);
        var client = host.GetTestClient();
        var tenantId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/items");
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());

        var response = await client.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(tenantId.ToString(), response.Headers.GetValues("X-Tenant").Single());
    }

    [TestMethod]
    public async Task Pipeline_AuthenticatedRequestWithoutTenantClaim_IsRejected()
    {
        using var host = await StartAsync(authenticationFirst: true);
        var client = host.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/items");
        request.Headers.Add("X-Test-Tenant", "not-a-guid");

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.SendAsync(request, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Pipeline_AnyRequestInWrongOrder_IsRejectedWhenTenantRequired()
    {
        using var host = await StartAsync(authenticationFirst: false);
        var client = host.GetTestClient();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.GetAsync("/login", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Pipeline_AnyRequestInWrongOrder_PassesWhenTenantNotRequired()
    {
        using var host = await StartAsync(authenticationFirst: false, requireTenant: false);
        var client = host.GetTestClient();

        var response = await client.GetAsync("/login", TestContext.CancellationToken);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Tenant", out var tenant))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(new[] { new Claim(Claims.TenantId, tenant.ToString()) }, Scheme.Name);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
