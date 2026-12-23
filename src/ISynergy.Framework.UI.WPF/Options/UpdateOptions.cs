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
    /// Hexadecimal SHA-256 digest of the update file. When set, the downloaded file is hashed and
    /// the update is rejected and deleted on mismatch.
    /// </summary>
    public string? ExpectedSha256 { get; set; }

    /// <summary>
    /// Common name or full certificate subject of the publisher that must have signed the update file. When set,
    /// the file must carry an Authenticode signature that Windows trusts and that belongs to this publisher.
    /// </summary>
    /// <remarks>
    /// An update is launched only when <see cref="ExpectedSha256"/> or this property is configured, unless
    /// <see cref="AllowUnverifiedUpdates"/> is set. When both are configured, both checks must pass.
    /// </remarks>
    public string? ExpectedPublisher { get; set; }

    /// <summary>
    /// Allows an update to be launched when neither <see cref="ExpectedSha256"/> nor <see cref="ExpectedPublisher"/>
    /// is configured. The default is <c>false</c>. Configured checks are still enforced.
    /// </summary>
    public bool AllowUnverifiedUpdates { get; set; }
}
