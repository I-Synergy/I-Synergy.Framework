namespace ISynergy.Framework.Monitoring.Options;

/// <summary>
/// Client monitor options.
/// </summary>
public class ClientMonitorOptions
{
    /// <summary>
    /// Endpoint url.
    /// </summary>
    public string EndpointUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether a lost connection is restored by itself. The client keeps trying, with
    /// at most about a minute between two attempts. Defaults to <see langword="false"/>.
    /// </summary>
    public bool AutomaticReconnect { get; set; }
}
