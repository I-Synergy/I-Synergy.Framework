namespace ISynergy.Framework.UI.Options;

public class UpdateOptions
{
    public string? Filename { get; set; }

    /// <summary>
    /// Absolute <c>https</c> URI that returns the latest version as <c>major.minor.build.revision</c>.
    /// </summary>
    public string? VersionEndpoint { get; set; }

    /// <summary>
    /// Absolute <c>https</c> URI that returns the update file.
    /// </summary>
    public string? DownloadEndpoint { get; set; }

    public int ApplicationId { get; set; }

    /// <summary>
    /// Optional hexadecimal SHA-256 digest of the update file. When set, the downloaded file is hashed and
    /// the update is rejected and deleted on mismatch. A hash check is not a substitute for Authenticode
    /// signature verification of the update binary, which remains a recommended follow-up.
    /// </summary>
    public string? ExpectedSha256 { get; set; }
}
