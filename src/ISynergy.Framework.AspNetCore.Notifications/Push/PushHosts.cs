namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Recognizes the servers of a push service.
/// </summary>
internal static class PushHosts
{
    /// <summary>Determines whether an address is an ordinary https address on one of the hosts or a subdomain of it.</summary>
    public static bool Contains(IEnumerable<string> hosts, string address) =>
        address.Length <= 2048
        && Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && hosts.Any(host => uri.IdnHost.Equals(host, StringComparison.OrdinalIgnoreCase) || uri.IdnHost.EndsWith("." + host, StringComparison.OrdinalIgnoreCase));
}
