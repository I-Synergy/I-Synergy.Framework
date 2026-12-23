namespace ISynergy.Framework.EventSourcing.Storage.S3.Options;

/// <summary>
/// Options for the S3 event archive storage.
/// </summary>
public sealed class S3EventArchiveStorageOptions
{
    /// <summary>
    /// Gets or sets the AWS account id that must own the tenant buckets. When set, it is sent with every object read
    /// and write, and S3 refuses the request if another account owns the bucket. The default is <c>null</c>, which
    /// sends no owner check.
    /// </summary>
    public string? ExpectedBucketOwner { get; set; }
}
