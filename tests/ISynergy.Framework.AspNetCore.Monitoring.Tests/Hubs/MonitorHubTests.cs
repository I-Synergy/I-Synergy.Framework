using ISynergy.Framework.AspNetCore.Monitoring.Abstractions;
using ISynergy.Framework.AspNetCore.Monitoring.Extensions;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Core.Constants;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Security.Claims;
using System.Threading;

namespace ISynergy.Framework.AspNetCore.Monitoring.Hubs;

[TestClass()]
public class MonitorHubTests
{
    private const string connectionId = "1";
    private const string userName = "userName";
    private readonly Guid userId = Guid.NewGuid();
    private readonly Guid groupName = Guid.NewGuid();

    private readonly Mock<IGroupManager> _mockGroupManager = new();
    private readonly Mock<IHubCallerClients> _mockClients = new();
    private readonly Mock<IClientProxy> _mockClientProxy = new();

    private static ClaimsPrincipal CreatePrincipal(string tenantClaimType, string tenantValue, string userIdValue)
    {
        var identity = new ClaimsIdentity("OAuth", Claims.Username, Claims.Role);
        identity.AddClaim(new Claim(tenantClaimType, tenantValue));
        identity.AddClaim(new Claim(Claims.Name, "Test"));
        identity.AddClaim(new Claim(Claims.Username, userName));
        identity.AddClaim(new Claim(Claims.UserId, userIdValue));

        return new ClaimsPrincipal(identity);
    }

    private MonitorHub CreateHub(ClaimsPrincipal user, MonitorSignalROptions? options = null)
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns(connectionId);
        context.Setup(x => x.User).Returns(user);

        _mockClients.Setup(x => x.OthersInGroup(It.IsAny<string>())).Returns(_mockClientProxy.Object);

        return new MonitorHub(
            NullLogger<MonitorHub>.Instance,
            Microsoft.Extensions.Options.Options.Create(options ?? new MonitorSignalROptions()))
        {
            Clients = _mockClients.Object,
            Context = context.Object,
            Groups = _mockGroupManager.Object
        };
    }

    private MonitorHub CreateDefaultHub() =>
        CreateHub(CreatePrincipal(Claims.TenantId, groupName.ToString(), userId.ToString()));

    [TestMethod()]
    public async Task OnConnectedAsyncTest()
    {
        var hub = CreateDefaultHub();

        await hub.OnConnectedAsync();

        _mockClients.Verify(x => x.OthersInGroup(groupName.ToString()), Times.Once);
        _mockClients.Verify(x => x.All, Times.Never);
        _mockClientProxy.Verify(x => x.SendCoreAsync(
                "Connected",
                It.Is<object[]>(o => o != null),
                default), Times.Once);
    }

    [TestMethod()]
    public async Task OnConnectedAsync_OverlappingConnections_JoinOnlyTheirOwnGroups()
    {
        var services = new ServiceCollection();
        services.AddMonitorSignalR<object>();
        using var provider = services.BuildServiceProvider();

        var joined = new List<(string ConnectionId, string Group)>();
        var firstJoin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _mockGroupManager
            .Setup(x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((string connection, string group, CancellationToken _) =>
            {
                joined.Add((connection, group));
                return joined.Count == 1 ? firstJoin.Task : Task.CompletedTask;
            });
        _mockClients.Setup(x => x.OthersInGroup(It.IsAny<string>())).Returns(_mockClientProxy.Object);

        // The first connection waits while it joins its user group, and the second one connects in the meantime.
        var first = ConnectAsync(provider, "connection-a", "tenant-a", "user-a");
        await ConnectAsync(provider, "connection-b", "tenant-b", "user-b");
        firstJoin.SetResult();
        await first;

        Assert.AreSequenceEqual(
            new[]
            {
                ("connection-a", "user-a"), ("connection-a", TenantIds["tenant-a"].ToString()),
                ("connection-b", "user-b"), ("connection-b", TenantIds["tenant-b"].ToString())
            },
            joined,
            SequenceOrder.InAnyOrder);
    }

    private static readonly Dictionary<string, Guid> TenantIds = new()
    {
        ["tenant-a"] = Guid.NewGuid(),
        ["tenant-b"] = Guid.NewGuid()
    };

    // Does what SignalR does for a new connection: resolve the hub, set its context and invoke it.
    private Task ConnectAsync(IServiceProvider provider, string connection, string tenant, string user)
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns(connection);
        context.Setup(x => x.User).Returns(CreatePrincipal(Claims.TenantId, TenantIds[tenant].ToString(), user));

        var hub = provider.GetRequiredService<MonitorHub>();
        hub.Clients = _mockClients.Object;
        hub.Context = context.Object;
        hub.Groups = _mockGroupManager.Object;

        return hub.OnConnectedAsync();
    }

    [TestMethod()]
    public async Task OnDisconnectedAsyncTest()
    {
        var hub = CreateDefaultHub();

        await hub.OnDisconnectedAsync(null);

        _mockClients.Verify(x => x.OthersInGroup(groupName.ToString()), Times.Once);
        _mockClients.Verify(x => x.All, Times.Never);
        _mockClientProxy.Verify(x => x.SendCoreAsync(
                "Disconnected",
                It.Is<object[]>(o => o != null),
                default), Times.Once);
    }

    [TestMethod()]
    public async Task OnDisconnectedAsync_RemovesTheConnectionFromTheUserGroup()
    {
        var hub = CreateDefaultHub();

        await hub.OnDisconnectedAsync(null);

        _mockGroupManager.Verify(x => x.RemoveFromGroupAsync(connectionId, userId.ToString(), It.IsAny<CancellationToken>()), Times.Once);
        _mockGroupManager.Verify(x => x.RemoveFromGroupAsync(connectionId, groupName.ToString(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod()]
    public async Task OnConnectedAsync_ConfiguredTenantClaim_UsesThatClaimForTheTenantGroup()
    {
        var options = new MonitorSignalROptions { TenantIdClaimType = "tenant_id" };
        var hub = CreateHub(CreatePrincipal("tenant_id", groupName.ToString(), userId.ToString()), options);

        await hub.OnConnectedAsync();

        _mockClients.Verify(x => x.OthersInGroup(groupName.ToString()), Times.Once);
    }

    [TestMethod()]
    public async Task OnConnectedAsync_UnauthenticatedConnection_AbortsWithoutJoiningGroups()
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns(connectionId);
        context.Setup(x => x.User).Returns(new ClaimsPrincipal(new ClaimsIdentity()));
        var hub = new MonitorHub(NullLogger<MonitorHub>.Instance, Microsoft.Extensions.Options.Options.Create(new MonitorSignalROptions()))
        {
            Clients = _mockClients.Object,
            Context = context.Object,
            Groups = _mockGroupManager.Object
        };

        await hub.OnConnectedAsync();

        context.Verify(x => x.Abort(), Times.Once);
        _mockGroupManager.Verify(x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod()]
    public async Task OnDisconnectedAsync_UnauthenticatedConnection_DoesNotThrow()
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns(connectionId);
        context.Setup(x => x.User).Returns(new ClaimsPrincipal(new ClaimsIdentity()));
        var hub = new MonitorHub(NullLogger<MonitorHub>.Instance, Microsoft.Extensions.Options.Options.Create(new MonitorSignalROptions()))
        {
            Clients = _mockClients.Object,
            Context = context.Object,
            Groups = _mockGroupManager.Object
        };

        await hub.OnDisconnectedAsync(null);

        _mockGroupManager.Verify(x => x.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ClaimsPrincipal CreateOpenIdPrincipal(string subject) =>
        new(new ClaimsIdentity([new Claim("sub", subject), new Claim("name", "Test")], "OAuth"));

    private (MonitorHub Hub, Mock<HubCallerContext> Context) CreateHubWithProviders(ClaimsPrincipal user, MonitorSignalROptions options, params IMonitorGroupProvider[] providers)
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns(connectionId);
        context.Setup(x => x.User).Returns(user);
        _mockClients.Setup(x => x.OthersInGroup(It.IsAny<string>())).Returns(_mockClientProxy.Object);

        var hub = new MonitorHub(NullLogger<MonitorHub>.Instance, Microsoft.Extensions.Options.Options.Create(options), providers)
        {
            Clients = _mockClients.Object,
            Context = context.Object,
            Groups = _mockGroupManager.Object
        };

        return (hub, context);
    }

    [TestMethod()]
    public async Task OnConnectedAsync_OpenIdTokenWithoutTenant_JoinsOnlyTheUserGroup()
    {
        var options = new MonitorSignalROptions { UserIdClaimType = "sub", UsernameClaimType = "name", RequireTenant = false };
        var (hub, _) = CreateHubWithProviders(CreateOpenIdPrincipal("42"), options);

        await hub.OnConnectedAsync();

        _mockGroupManager.Verify(x => x.AddToGroupAsync(connectionId, "42", It.IsAny<CancellationToken>()), Times.Once);
        _mockGroupManager.VerifyNoOtherCalls();
        _mockClients.Verify(x => x.OthersInGroup(It.IsAny<string>()), Times.Never);
    }

    [TestMethod()]
    public async Task OnConnectedAsync_AnonymousAllowed_JoinsTheGroupsOfTheProviders()
    {
        var provider = new Mock<IMonitorGroupProvider>();
        provider.Setup(x => x.GetGroupsAsync(It.IsAny<HubCallerContext>(), It.IsAny<CancellationToken>())).ReturnsAsync(["application"]);
        var (hub, context) = CreateHubWithProviders(new ClaimsPrincipal(new ClaimsIdentity()), new MonitorSignalROptions { AllowAnonymous = true, RequireTenant = false }, provider.Object);

        await hub.OnConnectedAsync();
        await hub.OnDisconnectedAsync(null);

        context.Verify(x => x.Abort(), Times.Never);
        _mockGroupManager.Verify(x => x.AddToGroupAsync(connectionId, "application", It.IsAny<CancellationToken>()), Times.Once);
        _mockGroupManager.VerifyNoOtherCalls();
    }

    [TestMethod()]
    public async Task OnConnectedAsync_AnonymousNotAllowed_DoesNotAskTheProviders()
    {
        var provider = new Mock<IMonitorGroupProvider>(MockBehavior.Strict);
        var (hub, context) = CreateHubWithProviders(new ClaimsPrincipal(new ClaimsIdentity()), new MonitorSignalROptions(), provider.Object);

        await hub.OnConnectedAsync();

        context.Verify(x => x.Abort(), Times.Once);
    }

    [TestMethod()]
    public async Task OnConnectedAsync_PresenceOff_TellsNobody()
    {
        var principal = CreatePrincipal(Claims.TenantId, groupName.ToString(), userId.ToString());
        var (hub, _) = CreateHubWithProviders(principal, new MonitorSignalROptions { AnnouncePresence = false });

        await hub.OnConnectedAsync();

        _mockClients.Verify(x => x.OthersInGroup(It.IsAny<string>()), Times.Never);
    }
}
