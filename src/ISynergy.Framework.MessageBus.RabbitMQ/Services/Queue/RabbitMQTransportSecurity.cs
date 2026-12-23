namespace ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;

/// <summary>
/// Transport rules shared by the publisher and the subscriber.
/// </summary>
internal static class RabbitMQTransportSecurity
{
    /// <summary>
    /// Refuses a plain <c>amqp://</c> connection string that points at a non-loopback host unless the caller opted in.
    /// <c>amqps://</c> is always accepted. The connection string is never included in the exception message,
    /// because it can carry a password.
    /// </summary>
    /// <param name="connectionString">The connection string to check.</param>
    /// <param name="allowInsecureTransport">Whether the options allow plain AMQP to any host.</param>
    /// <param name="optionsName">The options type named in the exception message.</param>
    /// <param name="paramName">The parameter name of the exception.</param>
    /// <exception cref="ArgumentException">The connection string uses plain AMQP to a non-loopback host without opt-in.</exception>
    public static void EnsureSecureTransport(string connectionString, bool allowInsecureTransport, string optionsName, string paramName)
    {
        if (allowInsecureTransport)
            return;

        // An unparsable connection string is left to the RabbitMQ client, so this check does not change its error reporting.
        if (!Uri.TryCreate(connectionString, UriKind.Absolute, out var uri))
            return;

        if (!string.Equals(uri.Scheme, "amqp", StringComparison.OrdinalIgnoreCase))
            return;

        if (IsLoopbackHost(uri.Host))
            return;

        throw new ArgumentException(
            "The RabbitMQ connection string uses plain amqp:// to a non-loopback host, which sends credentials and messages unencrypted. " +
            $"Use amqps:// or set {optionsName}.AllowInsecureTransport to true to opt in.",
            paramName);
    }

    private static bool IsLoopbackHost(string host)
    {
        var trimmed = host.Trim('[', ']');
        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
            return true;

        return System.Net.IPAddress.TryParse(trimmed, out var address) && System.Net.IPAddress.IsLoopback(address);
    }
}
