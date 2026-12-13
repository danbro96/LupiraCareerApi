namespace LupiraCareerApi.Core.Dtos;

public sealed class MediaUploadRequest
{
    /// <summary>The MIME type the file will be uploaded with; the PUT must send the same Content-Type.</summary>
    public required string ContentType { get; set; }

    /// <summary>Original file name; only its extension is kept.</summary>
    public string? FileName { get; set; }
}
