using Lupira.Results;
using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Media.Events;
using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Core.Mappers;
using LupiraCareerApi.Core.Storage;
using Marten;

namespace LupiraCareerApi.Core.Application;

/// <summary>The caller's media assets (blobs in the object store; <see cref="MediaAsset.BlobRef"/> is the object
/// key, always under the owner's own prefix) and their links to projects/skills. Owner-scoped.</summary>
public sealed class MediaService(IDocumentSession session, IMediaStore store)
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromHours(1);

    public async Task<OpResult<List<MediaDto>>> ListAsync(Guid ownerId, CancellationToken ct = default)
    {
        var items = await session.Query<MediaAsset>().Where(m => m.OwnerPrincipalId == ownerId).ToListAsync(ct);
        return OpResult<List<MediaDto>>.Ok(await ToDtosAsync(items));
    }

    public async Task<OpResult<List<MediaDto>>> ForProjectAsync(Guid ownerId, Guid projectId, CancellationToken ct = default)
    {
        var items = await session.Query<MediaAsset>().Where(m => m.OwnerPrincipalId == ownerId && m.LinkedProjects.Any(p => p.ProjectId == projectId)).ToListAsync(ct);
        return OpResult<List<MediaDto>>.Ok(await ToDtosAsync(items));
    }

    public async Task<OpResult<MediaDto>> GetAsync(Guid ownerId, Guid id, CancellationToken ct = default)
    {
        var m = await LoadOwnedAsync(ownerId, id, ct);
        return m is null ? OpResult<MediaDto>.NotFound() : OpResult<MediaDto>.Ok(m.ToDto(await store.PresignReadAsync(m.BlobRef)));
    }

    public async Task<OpResult<MediaDto>> RegisterAsync(Guid ownerId, RegisterMediaRequest r, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(r.BlobRef)) return OpResult<MediaDto>.Invalid("BlobRef is required.");
        if (string.IsNullOrWhiteSpace(r.MimeType)) return OpResult<MediaDto>.Invalid("MimeType is required.");
        if (!r.BlobRef.Trim().StartsWith(OwnerPrefix(ownerId), StringComparison.Ordinal))
            return OpResult<MediaDto>.Invalid("BlobRef must be a key handed out by a media upload request.");
        var id = Guid.NewGuid();
        session.Events.StartStream<MediaAsset>(id, new MediaRegistered(id, ownerId, r.BlobRef.Trim(), r.MimeType.Trim(), r.Width, r.Height, r.AltText ?? string.Empty, r.Caption, DateTimeOffset.UtcNow));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    public async Task<OpResult<MediaUploadDto>> RequestUploadAsync(Guid ownerId, MediaUploadRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.ContentType)) return OpResult<MediaUploadDto>.Invalid("ContentType is required.");
        var extension = Path.GetExtension(r.FileName ?? string.Empty).ToLowerInvariant();
        if (!extension.Skip(1).All(char.IsAsciiLetterOrDigit)) extension = string.Empty;
        var blobRef = $"{OwnerPrefix(ownerId)}{Guid.NewGuid():N}{extension}";
        var expiresAt = DateTimeOffset.UtcNow + UploadLifetime;
        var url = await store.PresignUploadAsync(blobRef, r.ContentType.Trim(), expiresAt);
        return OpResult<MediaUploadDto>.Ok(new MediaUploadDto { BlobRef = blobRef, UploadUrl = url.ToString(), ExpiresAt = expiresAt });
    }

    public async Task<OpResult<MediaDto>> LinkToProjectAsync(Guid ownerId, Guid id, Guid projectId, MediaRole role, CancellationToken ct = default)
    {
        if (await LoadOwnedAsync(ownerId, id, ct) is null) return OpResult<MediaDto>.NotFound();
        if (!await session.OwnsProjectAsync(ownerId, projectId, ct)) return OpResult<MediaDto>.Invalid(Ownership.NotYourProject);
        return await AppendAsync(ownerId, id, new MediaLinkedToProject(id, projectId, role, DateTimeOffset.UtcNow), ct);
    }

    public async Task<OpResult<MediaDto>> LinkToSkillAsync(Guid ownerId, Guid id, Guid skillId, string? note, CancellationToken ct = default)
    {
        if (await LoadOwnedAsync(ownerId, id, ct) is null) return OpResult<MediaDto>.NotFound();
        if (!await session.OwnsSkillAsync(ownerId, skillId, ct)) return OpResult<MediaDto>.Invalid(Ownership.NotYourSkill);
        return await AppendAsync(ownerId, id, new MediaLinkedToSkill(id, skillId, note, DateTimeOffset.UtcNow), ct);
    }

    public Task<OpResult<MediaDto>> UnlinkAsync(Guid ownerId, Guid id, MediaTargetKind targetKind, Guid targetId, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new MediaUnlinked(id, targetKind, targetId, DateTimeOffset.UtcNow), ct);

    public Task<OpResult<MediaDto>> ArchiveAsync(Guid ownerId, Guid id, string? reason, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new MediaArchived(id, reason, DateTimeOffset.UtcNow), ct);

    public Task<OpResult<MediaDto>> SetPublishedAsync(Guid ownerId, Guid id, bool published, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, published ? new MediaPublished(id, DateTimeOffset.UtcNow) : new MediaUnpublished(id, DateTimeOffset.UtcNow), ct);

    private async Task<OpResult<MediaDto>> AppendAsync(Guid ownerId, Guid id, object @event, CancellationToken ct)
    {
        var m = await LoadOwnedAsync(ownerId, id, ct);
        if (m is null) return OpResult<MediaDto>.NotFound();
        session.Events.Append(id, @event);
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    private static string OwnerPrefix(Guid ownerId) => $"media/{ownerId}/";

    private async Task<List<MediaDto>> ToDtosAsync(IEnumerable<MediaAsset> items)
    {
        var dtos = new List<MediaDto>();
        foreach (var m in items) dtos.Add(m.ToDto(await store.PresignReadAsync(m.BlobRef)));
        return dtos;
    }

    private async Task<MediaAsset?> LoadOwnedAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        var m = await session.LoadAsync<MediaAsset>(id, ct);
        return m is null || m.OwnerPrincipalId != ownerId ? null : m;
    }
}
