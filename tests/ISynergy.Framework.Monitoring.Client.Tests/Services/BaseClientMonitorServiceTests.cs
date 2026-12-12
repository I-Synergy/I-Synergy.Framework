using ISynergy.Framework.Monitoring.Client.Services;
using ISynergy.Framework.Monitoring.Messages;
using ISynergy.Framework.Monitoring.Options;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Net;

namespace ISynergy.Framework.Monitoring.Client.Tests.Services;

[TestClass]
public class BaseClientMonitorServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string EndpointUrl = "http://localhost.invalid/monitor";

    [TestMethod]
    public async Task ConnectWithTokenProviderAsync_RestartedConnection_SendsTheTokenCurrentAtThatRequest()
    {
        var handler = new RecordingHandler();
        var token = "token-1";
        await using var service = new RecordingClientMonitorService(handler);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.ConnectWithTokenProviderAsync(() => Task.FromResult<string?>(token), _ => { }));
        Assert.AreEqual("Bearer token-1", handler.Authorizations.Last());

        // The token expired and was refreshed: the next request of the same connection must use the new token.
        token = "token-2";
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.Connection!.StartAsync(TestContext.CancellationToken));

        Assert.AreEqual("Bearer token-2", handler.Authorizations.Last());
    }

    [TestMethod]
    public async Task ConnectAsync_StringToken_SendsThatToken()
    {
        var handler = new RecordingHandler();
        await using var service = new RecordingClientMonitorService(handler);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.ConnectAsync("static-token", _ => { }));

        Assert.AreEqual("Bearer static-token", handler.Authorizations.Last());
    }

    [TestMethod]
    public async Task ConnectAsync_CalledTwice_ReplacesTheConnection()
    {
        var handler = new RecordingHandler();
        await using var service = new RecordingClientMonitorService(handler);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.ConnectAsync("first", _ => { }));
        var first = service.Connection;

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.ConnectAsync("second", _ => { }));

        Assert.AreNotSame(first, service.Connection);
    }

    [TestMethod]
    public void Dispose_WithoutConnection_DoesNotThrow()
    {
        var service = new RecordingClientMonitorService(new RecordingHandler());

        ((IDisposable)service).Dispose();
        ((IDisposable)service).Dispose();

        Assert.IsNull(service.Connection, "Disposing a service that never connected must leave no connection.");
    }

    [TestMethod]
    public async Task Dispose_AfterConnect_DisposesSynchronously()
    {
        var service = new RecordingClientMonitorService(new RecordingHandler());
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.ConnectAsync("token", _ => { }));

        ((IDisposable)service).Dispose();

        Assert.IsNull(service.Connection);
    }

    [TestMethod]
    public async Task DisposeAsync_AfterConnect_DisposesTheConnection()
    {
        var service = new RecordingClientMonitorService(new RecordingHandler());
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.ConnectAsync("token", _ => { }));

        await service.DisposeAsync();

        Assert.IsNull(service.Connection);
    }

    [TestMethod]
    public void ServiceProvider_SingletonService_DisposesWithTheContainerSynchronously()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions<ClientMonitorOptions>().Configure(o => o.EndpointUrl = EndpointUrl);
        services.AddSingleton<RecordingClientMonitorService>(_ => new RecordingClientMonitorService(new RecordingHandler()));
        var provider = services.BuildServiceProvider();

        var service = provider.GetRequiredService<RecordingClientMonitorService>();
        Assert.IsNotNull(service);

        // Synchronous container disposal must not throw for an IAsyncDisposable-only singleton.
        provider.Dispose();
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string?> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorizations.Add(request.Headers.Authorization?.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }

    private sealed class RecordingClientMonitorService(RecordingHandler handler)
        : BaseClientMonitorService(
            Microsoft.Extensions.Options.Options.Create(new ClientMonitorOptions { EndpointUrl = EndpointUrl }),
            NullLogger<BaseClientMonitorService>.Instance)
    {
        public HubConnection? Connection => _connection;

        public override void OnConnected(HubMessage message)
        {
        }

        public override void OnDisconnected(HubMessage message)
        {
        }

        protected override void ConfigureHttpConnection(HttpConnectionOptions options)
        {
            options.HttpMessageHandlerFactory = _ => handler;
        }
    }
}
