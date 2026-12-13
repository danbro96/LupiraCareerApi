using Lupira.Results;
using LupiraCareerApi.Core.Domain.Profiles;
using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Core.Mappers;
using Marten;

namespace LupiraCareerApi.Core.Application;

/// <summary>The caller's "about me" profile (one per principal). Read returns an empty shell if none exists yet,
/// so the editor always has something to bind. What of this is shown publicly is decided downstream by LupiraWeb.</summary>
public sealed class ProfileService(IDocumentSession session)
{
    public async Task<OpResult<ProfileDto>> GetAsync(Guid ownerId, CancellationToken ct = default)
    {
        var p = await session.Query<Profile>().FirstOrDefaultAsync(x => x.OwnerPrincipalId == ownerId, ct);
        return OpResult<ProfileDto>.Ok(p?.ToDto() ?? Empty(ownerId));
    }

    public async Task<OpResult<ProfileDto>> UpsertAsync(Guid ownerId, UpdateProfileRequest r, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(r.FullName)) return OpResult<ProfileDto>.Invalid("FullName is required.");

        var handle = string.IsNullOrWhiteSpace(r.PublicHandle) ? null : r.PublicHandle.Trim().ToLowerInvariant();
        if (r.IsPublished && handle is null) return OpResult<ProfileDto>.Invalid("A PublicHandle is required to publish.");
        if (handle is not null && await session.Query<Profile>().AnyAsync(x => x.PublicHandle == handle && x.OwnerPrincipalId != ownerId, ct))
            return OpResult<ProfileDto>.Conflict("That public handle is already taken.");

        var p = await session.Query<Profile>().FirstOrDefaultAsync(x => x.OwnerPrincipalId == ownerId, ct)
            ?? new Profile { Id = Guid.NewGuid(), OwnerPrincipalId = ownerId };

        p.FullName = r.FullName.Trim();
        p.Tagline = r.Tagline;
        p.Bio = r.Bio;
        p.Location = r.Location;
        p.Email = r.Email;
        p.Phone = r.Phone;
        p.GithubUrl = r.GithubUrl;
        p.LinkedInUrl = r.LinkedInUrl;
        p.WebsiteUrl = r.WebsiteUrl;
        p.PublicHandle = handle;
        p.IsPublished = r.IsPublished;
        session.Store(p);
        await session.SaveChangesAsync(ct);
        return OpResult<ProfileDto>.Ok(p.ToDto());
    }

    public async Task<OpResult<ProfileDto>> ReviseAsync(Guid ownerId, ReviseProfileRequest r, CancellationToken ct = default)
    {
        if (r.FullName is not null && string.IsNullOrWhiteSpace(r.FullName)) return OpResult<ProfileDto>.Invalid("FullName cannot be cleared.");

        var p = await session.Query<Profile>().FirstOrDefaultAsync(x => x.OwnerPrincipalId == ownerId, ct);
        if (p is null)
        {
            if (r.FullName is null) return OpResult<ProfileDto>.Invalid("FullName is required for a new profile.");
            p = new Profile { Id = Guid.NewGuid(), OwnerPrincipalId = ownerId };
        }

        if (r.FullName is not null) p.FullName = r.FullName.Trim();
        p.Tagline = Revise(p.Tagline, r.Tagline);
        p.Bio = Revise(p.Bio, r.Bio);
        p.Location = Revise(p.Location, r.Location);
        p.Email = Revise(p.Email, r.Email);
        p.Phone = Revise(p.Phone, r.Phone);
        p.GithubUrl = Revise(p.GithubUrl, r.GithubUrl);
        p.LinkedInUrl = Revise(p.LinkedInUrl, r.LinkedInUrl);
        p.WebsiteUrl = Revise(p.WebsiteUrl, r.WebsiteUrl);
        session.Store(p);
        await session.SaveChangesAsync(ct);
        return OpResult<ProfileDto>.Ok(p.ToDto());
    }

    private static string? Revise(string? current, string? given) =>
        given is null ? current : string.IsNullOrWhiteSpace(given) ? null : given;

    private static ProfileDto Empty(Guid ownerId) => new() { OwnerPrincipalId = ownerId, FullName = string.Empty };
}
