namespace ISynergy.Framework.Documents.Syncfusion.Options;

/// <summary>
/// Syncfusion license options.
/// </summary>
public class SyncfusionLicenseOptions
{
    /// <summary>
    /// License key.
    /// </summary>
    public string LicenseKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether Syncfusion usage telemetry is left enabled. Defaults to <c>false</c>:
    /// <c>AddDocumentsIntegration</c> disables it for the whole process.
    /// </summary>
    public bool EnableTelemetry { get; set; }
}
