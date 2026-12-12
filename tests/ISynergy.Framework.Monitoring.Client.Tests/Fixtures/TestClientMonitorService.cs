using ISynergy.Framework.Monitoring.Client.Services;
using ISynergy.Framework.Monitoring.Messages;
using ISynergy.Framework.Monitoring.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Monitoring.Client.Tests.Fixtures;

/// <summary>
/// Minimal client monitor service that exposes the options it was created with.
/// </summary>
public sealed class TestClientMonitorService(
    IOptions<ClientMonitorOptions> options,
    ILogger<BaseClientMonitorService> logger) : BaseClientMonitorService(options, logger)
{
    public string EndpointUrl => _clientMonitorOptions.EndpointUrl;

    public override void OnConnected(HubMessage message)
    {
    }

    public override void OnDisconnected(HubMessage message)
    {
    }
}
