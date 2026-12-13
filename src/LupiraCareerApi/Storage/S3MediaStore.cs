using System.Collections.Concurrent;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using LupiraCareerApi.Core.Storage;
using Microsoft.Extensions.Options;

namespace LupiraCareerApi.Storage;

/// <summary>AWSSDK.S3 presigning against the store's public endpoint. Signing is offline: no request leaves the client.</summary>
public sealed class S3MediaStore : IMediaStore, IDisposable
{
    private static readonly TimeSpan ReadLifetime = TimeSpan.FromHours(24);

    private readonly AmazonS3Client _client;
    private readonly Protocol _protocol;
    private readonly string _bucket;
    private readonly ConcurrentDictionary<string, (Uri Url, DateTimeOffset MintedAt)> _reads = new();

    public S3MediaStore(IOptions<ObjectStorageOptions> options)
    {
        var opts = options.Value;
        _client = new AmazonS3Client(new BasicAWSCredentials(opts.AccessKey, opts.SecretKey), new AmazonS3Config
        {
            ServiceURL = opts.PublicEndpoint,
            ForcePathStyle = true,
            AuthenticationRegion = opts.Region,
            // SDK v4 defaults to CRC checksum trailers that third-party S3 backends reject.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
        _protocol = opts.PublicEndpoint.StartsWith("https", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTPS : Protocol.HTTP;
        _bucket = opts.Bucket;
    }

    public Task<Uri> PresignUploadAsync(string blobRef, string contentType, DateTimeOffset expiresAt) =>
        PresignAsync(blobRef, HttpVerb.PUT, expiresAt, contentType);

    public async Task<Uri> PresignReadAsync(string blobRef)
    {
        var now = DateTimeOffset.UtcNow;
        // Reusing a URL for half its lifetime keeps it stable, so browsers can cache the image.
        if (_reads.TryGetValue(blobRef, out var cached) && now - cached.MintedAt < ReadLifetime / 2) return cached.Url;
        var url = await PresignAsync(blobRef, HttpVerb.GET, now + ReadLifetime, null);
        _reads[blobRef] = (url, now);
        return url;
    }

    public void Dispose() => _client.Dispose();

    private async Task<Uri> PresignAsync(string blobRef, HttpVerb verb, DateTimeOffset expiresAt, string? contentType) =>
        new(await _client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = blobRef,
            Verb = verb,
            Protocol = _protocol,
            Expires = expiresAt.UtcDateTime,
            ContentType = contentType,
        }));
}
