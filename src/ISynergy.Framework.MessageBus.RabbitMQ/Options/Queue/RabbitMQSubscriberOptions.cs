using ISynergy.Framework.MessageBus.Options.Base;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;

/// <summary>
/// Queue MessageBus subscriber options for RabbitMQ.
/// </summary>
public class RabbitMQSubscriberOptions : BaseQueueOption
{
    /// <summary>
    /// Gets or sets the exchange name. Empty string uses the RabbitMQ default exchange.
    /// </summary>
    public string ExchangeName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the exchange type (e.g. direct, fanout, topic, headers). Defaults to direct.
    /// </summary>
    public string ExchangeType { get; set; } = global::RabbitMQ.Client.ExchangeType.Direct;

    /// <summary>
    /// Gets or sets a value indicating whether a plain <c>amqp://</c> connection to a non-loopback host is allowed.
    /// Defaults to <c>false</c>: such a connection is refused because the credentials and messages travel unencrypted.
    /// Set this only for a broker on a network that is already trusted.
    /// </summary>
    public bool AllowInsecureTransport { get; set; }
}
