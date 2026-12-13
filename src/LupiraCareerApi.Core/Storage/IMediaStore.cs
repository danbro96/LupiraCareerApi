namespace LupiraCareerApi.Core.Storage;

/// <summary>Presigns object-store URLs so media bytes never pass through the API.</summary>
public interface IMediaStore
{
    Task<Uri> PresignUploadAsync(string blobRef, string contentType, DateTimeOffset expiresAt);

    Task<Uri> PresignReadAsync(string blobRef);
}
