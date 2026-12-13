namespace LupiraCareerApi.Core.Dtos;

/// <summary>Where to PUT a media file, and the key to register it under once uploaded.</summary>
public sealed class MediaUploadDto
{
    public required string BlobRef { get; set; }

    public required string UploadUrl { get; set; }

    public required DateTimeOffset ExpiresAt { get; set; }
}
