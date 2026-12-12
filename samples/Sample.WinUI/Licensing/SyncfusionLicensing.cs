using Syncfusion.Licensing;

namespace Sample.Licensing;

/// <summary>
/// Registers the Syncfusion license key from the <c>SYNCFUSION_LICENSE_KEY</c> environment variable of the process.
/// </summary>
/// <remarks>
/// Without the variable nothing is registered and Syncfusion runs in its trial mode, as before. The key is never printed,
/// logged or written anywhere; callers only learn whether a key was registered.
/// </remarks>
public static class SyncfusionLicensing
{
    /// <summary>
    /// The environment variable that holds the license key.
    /// </summary>
    public const string LicenseKeyVariable = "SYNCFUSION_LICENSE_KEY";

    /// <summary>
    /// Registers the license key when the variable is set and not empty. Call before any Syncfusion control is created.
    /// </summary>
    /// <returns><c>true</c> when a key was registered; otherwise <c>false</c>.</returns>
    public static bool RegisterFromEnvironment()
    {
        var key = Environment.GetEnvironmentVariable(LicenseKeyVariable, EnvironmentVariableTarget.Process);
        if (string.IsNullOrWhiteSpace(key))
            return false;

        SyncfusionLicenseProvider.RegisterLicense(key);
        return true;
    }
}
