namespace LupiraCareerApi.Storage;

/// <summary>Bound from the <c>ObjectStorage</c> section: the S3-compatible store media blobs live in.</summary>
public sealed class ObjectStorageOptions
{
    public const string SectionName = "ObjectStorage";

    /// <summary>Endpoint presigned URLs are minted against; SigV4 signs the host, so it must be the one clients reach.</summary>
    public string PublicEndpoint { get; set; } = "https://s3.lupira.com";

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public string Bucket { get; set; } = "lupira-career";

    /// <summary>Must match the store's configured region (Garage: <c>s3_region</c>) or signatures fail.</summary>
    public string Region { get; set; } = "garage";
}
