using System.Security.Cryptography.X509Certificates;

namespace ISynergy.Framework.AspNetCore.Utilities;

/// <summary>
/// Class X509CertUtilities.
/// </summary>
public static class X509CertUtilities
{
    /// <summary>
    /// Finds the cert from store.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="location">The location.</param>
    /// <param name="findType">Type of the find.</param>
    /// <param name="findValue">The find value.</param>
    /// <param name="validOnly">if set to <c>true</c> [valid only].</param>
    /// <returns>System.Nullable&lt;X509Certificate2&gt;.</returns>
    public static X509Certificate2? FindCertFromStore(StoreName name, StoreLocation location, X509FindType findType, object findValue, bool validOnly)
    {
        using var store = new X509Store(name, location);
        store.Open(OpenFlags.ReadOnly);

        // Find returns a new copy of every match, and each copy holds native resources. Keep the first match and
        // dispose the rest.
        var matches = store.Certificates.Find(findType, findValue, validOnly);

        if (matches.Count == 0)
            return null;

        for (var i = 1; i < matches.Count; i++)
            matches[i].Dispose();

        return matches[0];
    }
}
