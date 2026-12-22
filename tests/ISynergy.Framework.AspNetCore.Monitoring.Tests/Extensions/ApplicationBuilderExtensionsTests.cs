using ISynergy.Framework.AspNetCore.Monitoring.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;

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

    [TestMethod()]
    [DataRow(true)]
    [DataRow(false)]
    public async Task UseMonitorSignalR_ExpiredAuthentication_ClosesTheConnectionUnlessOptedOut(bool close)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication(ShortLivedAuthentication.Scheme)
            .AddScheme<AuthenticationSchemeOptions, ShortLivedAuthentication>(ShortLivedAuthentication.Scheme, null);
        builder.Services.AddAuthorization();
        builder.Services.AddMonitorSignalR<object>(options =>
        {
            options.AuthenticationScheme = ShortLivedAuthentication.Scheme;
            // The default is to close; only the opt-out is set explicitly.
            if (!close)
                options.CloseOnAuthenticationExpiration = false;
        });
        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMonitorSignalR();
        await app.StartAsync(TestContext.CancellationToken);

        using var socket = new ClientWebSocket();
        var address = new UriBuilder(app.Urls.First()) { Scheme = "ws", Path = "/monitor" }.Uri;
        await socket.ConnectAsync(address, TestContext.CancellationToken);
        await socket.SendAsync(
            Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"),
            WebSocketMessageType.Text, endOfMessage: true, TestContext.CancellationToken);

        var closed = WaitForCloseAsync(socket, TestContext.CancellationToken);
        var completed = await Task.WhenAny(closed, Task.Delay(TimeSpan.FromSeconds(close ? 15 : 4), TestContext.CancellationToken));

        Assert.AreEqual(close, completed == closed);
        socket.Abort();
    }

    public TestContext TestContext { get; set; } = null!;

    private static async Task WaitForCloseAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[1024];
        WebSocketReceiveResult result;

        do
        {
            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
        }
        while (result.MessageType != WebSocketMessageType.Close);
    }

    private sealed class ShortLivedAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public new const string Scheme = "ShortLived";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim("tenant", Guid.NewGuid().ToString()), new Claim("user", "u1"), new Claim("username", "bob")], Scheme);
            var properties = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(1) };

            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), properties, Scheme)));
        }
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
