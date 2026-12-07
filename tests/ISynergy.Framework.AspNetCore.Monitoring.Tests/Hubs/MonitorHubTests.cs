using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Core.Constants;
using Microsoft.AspNetCore.SignalR;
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
}
