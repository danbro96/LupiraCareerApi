using Lupira.Results;
using LupiraCareerApi.Core.Domain.Experiences;
using LupiraCareerApi.Core.Domain.Profiles;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using Marten;

namespace LupiraCareerApi.Core.Application;

/// <summary>
/// The public, read-only portfolio surface. Resolves a published <see cref="Profile.PublicHandle"/> to its owner,
/// then serves that owner's career graph minus the private parts — goals are never included; engagements, projects,
/// skills, media and artifacts appear only once published (a project also needs its engagement published); archived items and
/// retired skills are filtered out; links and timeline entries pointing at a hidden item are dropped. Owner identity
/// comes from the handle, not the caller, so the caller only needs a valid token (the surface is gated, not
/// owner-scoped). Unknown or unpublished
/// handles read as <see cref="OpStatus.NotFound"/>, making an unpublished portfolio indistinguishable from a missing
/// one. Composition reuses the owner-scoped services unchanged — they already take the owner id as a parameter.
/// </summary>
public sealed class PublicPortfolioService(
    IDocumentSession session,
    ProfileService profiles,
    ResumeService resume,
    EngagementService engagements,
    ProjectService projects,
    SkillService skills,
    MediaService media,
    ArtifactService artifacts)
{
    public Task<OpResult<ProfileDto>> GetProfileAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, owner => profiles.GetAsync(owner, ct), ct);

    public Task<OpResult<PublicPortfolioDto>> GetPortfolioAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var r = (await resume.GetResumeAsync(owner, ct)).Value!;
            var scope = PublicScope.Of(r.Engagements, r.Projects, r.Skills);
            var experience = (await resume.GetExperienceAsync(owner, ct)).Value!;
            var mediaItems = (await media.ListAsync(owner, ct)).Value!;
            var artifactItems = (await artifacts.ListAsync(owner, ct)).Value!;

            return OpResult<PublicPortfolioDto>.Ok(new PublicPortfolioDto
            {
                Profile = r.Profile,
                Engagements = [.. r.Engagements.Where(e => scope.Engagements.Contains(e.Id)).Select(scope.Strip)],
                Projects = [.. r.Projects.Where(p => scope.Projects.Contains(p.Id)).Select(scope.Strip)],
                Skills = [.. r.Skills.Where(s => scope.Skills.Contains(s.Id)).Select(scope.Strip)],
                Experience = [.. experience.Where(scope.Shows).Select(scope.Strip)],
                Media = [.. mediaItems.Where(IsPublished).Select(scope.Strip)],
                Artifacts = [.. artifactItems.Where(IsPublished).Select(scope.Strip)],
            });
        }, ct);

    public Task<OpResult<List<EngagementDto>>> ListEngagementsAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            var r = await engagements.ListAsync(owner, ct);
            return r.IsOk ? OpResult<List<EngagementDto>>.Ok([.. r.Value!.Where(e => scope.Engagements.Contains(e.Id)).Select(scope.Strip)]) : r;
        }, ct);

    public Task<OpResult<EngagementDto>> GetEngagementAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var r = await engagements.GetAsync(owner, id, ct);
            if (!r.IsOk) return r;
            return r.Value!.IsPublished ? OpResult<EngagementDto>.Ok((await ScopeAsync(owner, ct)).Strip(r.Value!)) : OpResult<EngagementDto>.NotFound();
        }, ct);

    public Task<OpResult<List<ProjectDto>>> ListProjectsAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            var r = await projects.ListAsync(owner, null, ct);
            return r.IsOk ? OpResult<List<ProjectDto>>.Ok([.. r.Value!.Where(p => scope.Projects.Contains(p.Id)).Select(scope.Strip)]) : r;
        }, ct);

    public Task<OpResult<ProjectDto>> GetProjectAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            if (!scope.Projects.Contains(id)) return OpResult<ProjectDto>.NotFound();
            var r = await projects.GetAsync(owner, id, ct);
            return r.IsOk ? OpResult<ProjectDto>.Ok(scope.Strip(r.Value!)) : r;
        }, ct);

    public Task<OpResult<ProjectDto>> GetProjectBySlugAsync(string handle, string slug, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var all = (await projects.ListAsync(owner, null, ct)).Value!;
            var scope = PublicScope.Of((await engagements.ListAsync(owner, ct)).Value!, all, (await skills.ListAsync(owner, ct)).Value!);
            var match = all.FirstOrDefault(p => p.Slug == slug && scope.Projects.Contains(p.Id));
            return match is null ? OpResult<ProjectDto>.NotFound() : OpResult<ProjectDto>.Ok(scope.Strip(match));
        }, ct);

    public Task<OpResult<List<SkillDto>>> ListSkillsAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            var r = await skills.ListAsync(owner, ct);
            return r.IsOk ? OpResult<List<SkillDto>>.Ok([.. r.Value!.Where(s => scope.Skills.Contains(s.Id)).Select(scope.Strip)]) : r;
        }, ct);

    public Task<OpResult<SkillDto>> GetSkillAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var r = await skills.GetAsync(owner, id, ct);
            if (!r.IsOk) return r;
            return IsPublished(r.Value!) ? OpResult<SkillDto>.Ok((await ScopeAsync(owner, ct)).Strip(r.Value!)) : OpResult<SkillDto>.NotFound();
        }, ct);

    public Task<OpResult<SkillTimelineDto>> GetSkillTimelineAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            if (!await IsPublishedSkillAsync(owner, id, ct)) return OpResult<SkillTimelineDto>.NotFound();
            var scope = await ScopeAsync(owner, ct);
            var r = await skills.GetTimelineAsync(owner, id, ct);
            if (r.IsOk) r.Value!.Entries = [.. r.Value.Entries.Where(scope.Shows)];
            return r;
        }, ct);

    public Task<OpResult<SkillMaturityDto>> GetSkillMaturityAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
            await IsPublishedSkillAsync(owner, id, ct)
                ? await skills.GetMaturityAsync(owner, id, ct)
                : OpResult<SkillMaturityDto>.NotFound(), ct);

    public Task<OpResult<List<ExperienceItemDto>>> GetExperienceAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            var experience = (await resume.GetExperienceAsync(owner, ct)).Value!;
            return OpResult<List<ExperienceItemDto>>.Ok([.. experience.Where(scope.Shows).Select(scope.Strip)]);
        }, ct);

    public Task<OpResult<List<MediaDto>>> ListMediaAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            var r = await media.ListAsync(owner, ct);
            return r.IsOk ? OpResult<List<MediaDto>>.Ok([.. r.Value!.Where(IsPublished).Select(scope.Strip)]) : r;
        }, ct);

    public Task<OpResult<MediaDto>> GetMediaAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var r = await media.GetAsync(owner, id, ct);
            if (!r.IsOk) return r;
            return IsPublished(r.Value!) ? OpResult<MediaDto>.Ok((await ScopeAsync(owner, ct)).Strip(r.Value!)) : OpResult<MediaDto>.NotFound();
        }, ct);

    public Task<OpResult<List<ArtifactDto>>> ListArtifactsAsync(string handle, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var scope = await ScopeAsync(owner, ct);
            var r = await artifacts.ListAsync(owner, ct);
            return r.IsOk ? OpResult<List<ArtifactDto>>.Ok([.. r.Value!.Where(IsPublished).Select(scope.Strip)]) : r;
        }, ct);

    public Task<OpResult<ArtifactDto>> GetArtifactAsync(string handle, Guid id, CancellationToken ct = default) =>
        WithOwnerAsync(handle, async owner =>
        {
            var r = await artifacts.GetAsync(owner, id, ct);
            if (!r.IsOk) return r;
            return IsPublished(r.Value!) ? OpResult<ArtifactDto>.Ok((await ScopeAsync(owner, ct)).Strip(r.Value!)) : OpResult<ArtifactDto>.NotFound();
        }, ct);

    /// <summary>Resolves the published handle to its owner and runs <paramref name="inner"/> with the owner id;
    /// an unknown or unpublished handle short-circuits to <see cref="OpStatus.NotFound"/>.</summary>
    private async Task<OpResult<T>> WithOwnerAsync<T>(string handle, Func<Guid, Task<OpResult<T>>> inner, CancellationToken ct)
    {
        var normalized = handle?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized)) return OpResult<T>.NotFound();
        var profile = await session.Query<Profile>().FirstOrDefaultAsync(p => p.PublicHandle == normalized && p.IsPublished, ct);
        return profile is null ? OpResult<T>.NotFound() : await inner(profile.OwnerPrincipalId);
    }

    private async Task<PublicScope> ScopeAsync(Guid owner, CancellationToken ct) =>
        PublicScope.Of(
            (await engagements.ListAsync(owner, ct)).Value!,
            (await projects.ListAsync(owner, null, ct)).Value!,
            (await skills.ListAsync(owner, ct)).Value!);

    private async Task<bool> IsPublishedSkillAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var s = await skills.GetAsync(owner, id, ct);
        return s.IsOk && IsPublished(s.Value!);
    }

    private static bool IsPublished(SkillDto s) => s.IsPublished && !s.Retired;

    private static bool IsPublished(MediaDto m) => m.IsPublished && !m.Archived;

    private static bool IsPublished(ArtifactDto a) => a.IsPublished && !a.Archived;

    private sealed record PublicScope(HashSet<Guid> Engagements, HashSet<Guid> Projects, HashSet<Guid> Skills)
    {
        public static PublicScope Of(IEnumerable<EngagementDto> engagements, IEnumerable<ProjectDto> projects, IEnumerable<SkillDto> skills)
        {
            var publicEngagements = engagements.Where(e => e.IsPublished).Select(e => e.Id).ToHashSet();
            var publicProjects = projects
                .Where(p => p.IsPublished && p.Status != ProjectStatus.Archived
                    && (p.EngagementId is not Guid eid || publicEngagements.Contains(eid)))
                .Select(p => p.Id)
                .ToHashSet();
            return new PublicScope(publicEngagements, publicProjects, [.. skills.Where(IsPublished).Select(s => s.Id)]);
        }

        public bool Shows(ExperienceItemDto x) =>
            (x.Kind == ExperienceKind.Engagement ? Engagements : Projects).Contains(x.Id);

        public bool Shows(SkillTimelineEntryDto e) => e.ContextKind switch
        {
            SkillContextKind.InEngagement => e.ContextId is Guid id && Engagements.Contains(id),
            SkillContextKind.InProject => e.ContextId is Guid id && Projects.Contains(id),
            _ => true,
        };

        public EngagementDto Strip(EngagementDto e)
        {
            e.Skills = [.. e.Skills.Where(l => Skills.Contains(l.SkillId))];
            return e;
        }

        public ProjectDto Strip(ProjectDto p)
        {
            p.Skills = [.. p.Skills.Where(l => Skills.Contains(l.SkillId))];
            return p;
        }

        public SkillDto Strip(SkillDto s)
        {
            if (s.ParentSkillId is Guid parent && !Skills.Contains(parent)) s.ParentSkillId = null;
            return s;
        }

        public ExperienceItemDto Strip(ExperienceItemDto x)
        {
            x.SkillIds = [.. x.SkillIds.Where(Skills.Contains)];
            return x;
        }

        public MediaDto Strip(MediaDto m)
        {
            m.LinkedProjects = [.. m.LinkedProjects.Where(l => Projects.Contains(l.ProjectId))];
            m.LinkedSkillIds = [.. m.LinkedSkillIds.Where(Skills.Contains)];
            return m;
        }

        public ArtifactDto Strip(ArtifactDto a)
        {
            a.LinkedProjectIds = [.. a.LinkedProjectIds.Where(Projects.Contains)];
            a.LinkedEngagementIds = [.. a.LinkedEngagementIds.Where(Engagements.Contains)];
            a.LinkedSkills = [.. a.LinkedSkills.Where(l => Skills.Contains(l.SkillId))];
            return a;
        }
    }
}
