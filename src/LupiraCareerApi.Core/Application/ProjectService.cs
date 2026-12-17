using Lupira.Results;
using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Projects.Events;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Core.Mappers;
using Marten;

namespace LupiraCareerApi.Core.Application;

/// <summary>Creates and curates the caller's projects, optionally filed under an engagement. Owner-scoped.</summary>
public sealed class ProjectService(IDocumentSession session)
{
    private const string LinkHoursProblem = "Hours must be positive and no more than the project's hours.";

    public async Task<OpResult<List<ProjectDto>>> ListAsync(Guid ownerId, Guid? engagementId = null, CancellationToken ct = default)
    {
        var q = session.Query<Project>().Where(p => p.OwnerPrincipalId == ownerId);
        if (engagementId is Guid eid) q = q.Where(p => p.EngagementId == eid);
        var items = await q.ToListAsync(ct);
        return OpResult<List<ProjectDto>>.Ok([.. items.OrderByDescending(p => p.Start ?? DateOnly.MinValue).Select(p => p.ToDto())]);
    }

    public async Task<OpResult<ProjectDto>> GetAsync(Guid ownerId, Guid id, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        return p is null ? OpResult<ProjectDto>.NotFound() : OpResult<ProjectDto>.Ok(p.ToDto());
    }

    public async Task<OpResult<ProjectDto>> CreateAsync(Guid ownerId, CreateProjectRequest r, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(r.Title)) return OpResult<ProjectDto>.Invalid("Title is required.");
        if (r.Slug is not null && await CheckSlugAsync(ownerId, null, r.Slug, ct) is { } slugProblem) return slugProblem;
        if (r.EngagementId is Guid eid)
        {
            var eng = await session.LoadAsync<Engagement>(eid, ct);
            if (eng is null || eng.OwnerPrincipalId != ownerId)
                return OpResult<ProjectDto>.Invalid("EngagementId must reference one of your engagements.");
        }

        var id = Guid.NewGuid();
        session.Events.StartStream<Project>(id, new ProjectStarted(id, ownerId, r.Kind, r.Title.Trim(), r.Description, r.EngagementId, r.Url, r.Start));
        session.Events.Append(id, new ProjectSlugSet(id, r.Slug ?? await FreeSlugAsync(ownerId, ProjectSlug.From(r.Title), ct)));
        if (!string.IsNullOrWhiteSpace(r.Narrative)) session.Events.Append(id, new ProjectNarrated(id, r.Narrative));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    public async Task<OpResult<ProjectDto>> UpdateAsync(Guid ownerId, Guid id, UpdateProjectRequest r, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null) return OpResult<ProjectDto>.NotFound();
        var newSlug = r.Slug is not null && r.Slug != p.Slug ? r.Slug : null;
        if (newSlug is not null && await CheckSlugAsync(ownerId, id, newSlug, ct) is { } slugProblem) return slugProblem;
        if (r.Hours is int hours && (hours < 0 || p.Skills.Any(l => l.Hours > hours && hours > 0)))
            return OpResult<ProjectDto>.Invalid("Hours must be positive and cover every skill link's hours.");
        if (r.TeamSize < 0) return OpResult<ProjectDto>.Invalid("TeamSize must be positive.");
        if (r.Impact?.Any(i => string.IsNullOrWhiteSpace(i.Label) || string.IsNullOrWhiteSpace(i.Value)) == true)
            return OpResult<ProjectDto>.Invalid("Every impact figure needs a label and a value.");
        if (r.Title is not null) session.Events.Append(id, new ProjectRenamed(id, r.Title.Trim()));
        if (newSlug is not null) session.Events.Append(id, new ProjectSlugSet(id, newSlug));
        if (r.Kind is ProjectKind kind) session.Events.Append(id, new ProjectReclassified(id, kind));
        if (r.Start is DateOnly start) session.Events.Append(id, new ProjectStartCorrected(id, start));
        if (r.Description is not null) session.Events.Append(id, new ProjectDescribed(id, r.Description));
        if (r.Url is not null) session.Events.Append(id, new ProjectUrlSet(id, r.Url));
        if (r.Narrative is not null)
            session.Events.Append(id, new ProjectNarrated(id, string.IsNullOrWhiteSpace(r.Narrative) ? null : r.Narrative));
        if (r.Hours is int projectHours) session.Events.Append(id, new ProjectHoursSet(id, projectHours > 0 ? projectHours : null));
        if (r.Role is ProjectRole role) session.Events.Append(id, new ProjectRoleSet(id, role));
        if (r.TeamSize is int team) session.Events.Append(id, new ProjectTeamSizeSet(id, team > 0 ? team : null));
        if (r.Audience is ProjectAudience audience) session.Events.Append(id, new ProjectAudienceSet(id, audience));
        if (r.Impact is not null)
            session.Events.Append(id, new ProjectImpactSet(id, [.. r.Impact.Select(i => new ImpactFigure { Label = i.Label.Trim(), Value = i.Value.Trim() })]));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    public Task<OpResult<ProjectDto>> ShipAsync(Guid ownerId, Guid id, ShipProjectRequest r, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectShipped(id, r.ShippedOn, r.Outcome), ct);

    public Task<OpResult<ProjectDto>> ShelveAsync(Guid ownerId, Guid id, ShelveProjectRequest r, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectShelved(id, r.ShelvedOn, r.Reason), ct);

    public Task<OpResult<ProjectDto>> ArchiveAsync(Guid ownerId, Guid id, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectArchived(id), ct);

    public Task<OpResult<ProjectDto>> ReopenAsync(Guid ownerId, Guid id, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectReopened(id), ct);

    public async Task<OpResult<ProjectDto>> AttachSkillAsync(Guid ownerId, Guid id, Guid skillId, ProjectSkillLinkRequest r, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null) return OpResult<ProjectDto>.NotFound();
        if (!await session.OwnsSkillAsync(ownerId, skillId, ct)) return OpResult<ProjectDto>.Invalid(Ownership.NotYourSkill);
        if (r.Hours is int hours && (hours <= 0 || hours > p.Hours)) return OpResult<ProjectDto>.Invalid(LinkHoursProblem);
        object e = p.Skills.Any(l => l.SkillId == skillId)
            ? new ProjectSkillLinkRevised(id, skillId, r.Intensity, r.Hours)
            : new ProjectSkillAttached(id, skillId, r.On, r.Intensity, r.Hours);
        return await AppendAsync(ownerId, id, e, ct);
    }

    public async Task<OpResult<ProjectDto>> RecordMilestoneAsync(Guid ownerId, Guid id, ProjectMilestoneRequest r, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null) return OpResult<ProjectDto>.NotFound();
        if (await CheckMilestoneAsync(ownerId, p, r, ct) is { } problem) return problem;
        return await AppendAsync(ownerId, id, new ProjectMilestoneRecorded(id, Guid.NewGuid(), r.On, r.Title.Trim(), BlankToNull(r.Note), r.MediaId), ct);
    }

    public async Task<OpResult<ProjectDto>> ReviseMilestoneAsync(Guid ownerId, Guid id, Guid milestoneId, ProjectMilestoneRequest r, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null || p.Milestones.All(m => m.Id != milestoneId)) return OpResult<ProjectDto>.NotFound();
        if (await CheckMilestoneAsync(ownerId, p, r, ct) is { } problem) return problem;
        return await AppendAsync(ownerId, id, new ProjectMilestoneRevised(id, milestoneId, r.On, r.Title.Trim(), BlankToNull(r.Note), r.MediaId), ct);
    }

    public async Task<OpResult<ProjectDto>> RemoveMilestoneAsync(Guid ownerId, Guid id, Guid milestoneId, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null || p.Milestones.All(m => m.Id != milestoneId)) return OpResult<ProjectDto>.NotFound();
        return await AppendAsync(ownerId, id, new ProjectMilestoneRemoved(id, milestoneId), ct);
    }

    public async Task<OpResult<ProjectSkillsResultDto>> SetSkillsAsync(Guid ownerId, Guid id, SetProjectSkillsRequest r, CancellationToken ct = default)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null) return OpResult<ProjectSkillsResultDto>.NotFound();
        if (r.Skills.Select(e => e.SkillId).Distinct().Count() != r.Skills.Count)
            return OpResult<ProjectSkillsResultDto>.Invalid("Each skill can be listed once.");
        var skills = (await session.Query<Skill>().Where(s => s.OwnerPrincipalId == ownerId).ToListAsync(ct)).ToDictionary(s => s.Id);
        if (r.Skills.Any(e => !skills.ContainsKey(e.SkillId))) return OpResult<ProjectSkillsResultDto>.Invalid(Ownership.NotYourSkill);
        if (r.Skills.Any(e => e.Hours is int hours && (hours <= 0 || hours > p.Hours)))
            return OpResult<ProjectSkillsResultDto>.Invalid(LinkHoursProblem);

        var warnings = ProjectSkillWarnings.For(r.Skills, skills, p.Hours);
        if (r.DryRun)
        {
            var preview = p.ToDto();
            preview.Skills = [.. r.Skills.Select(e => new ProjectSkillLinkDto { SkillId = e.SkillId, Intensity = e.Intensity, Hours = e.Hours })];
            return OpResult<ProjectSkillsResultDto>.Ok(new ProjectSkillsResultDto { Project = preview, Warnings = warnings, Saved = false });
        }

        foreach (var e in SkillLinkChanges(p, r.Skills)) session.Events.Append(id, e);
        await session.SaveChangesAsync(ct);
        var saved = await GetAsync(ownerId, id, ct);
        return OpResult<ProjectSkillsResultDto>.Ok(new ProjectSkillsResultDto { Project = saved.Value!, Warnings = warnings, Saved = true });
    }

    public Task<OpResult<ProjectDto>> DetachSkillAsync(Guid ownerId, Guid id, Guid skillId, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectSkillDetached(id, skillId), ct);

    public async Task<OpResult<ProjectDto>> AttachToEngagementAsync(Guid ownerId, Guid id, Guid engagementId, CancellationToken ct = default)
    {
        var eng = await session.LoadAsync<Engagement>(engagementId, ct);
        if (eng is null || eng.OwnerPrincipalId != ownerId)
            return OpResult<ProjectDto>.Invalid("EngagementId must reference one of your engagements.");
        return await AppendAsync(ownerId, id, new ProjectAttachedToEngagement(id, engagementId), ct);
    }

    public Task<OpResult<ProjectDto>> DetachFromEngagementAsync(Guid ownerId, Guid id, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectDetachedFromEngagement(id), ct);

    public Task<OpResult<ProjectDto>> SetPublishedAsync(Guid ownerId, Guid id, bool published, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, published ? new ProjectPublished(id) : new ProjectUnpublished(id), ct);

    public Task<OpResult<ProjectDto>> SetProminenceAsync(Guid ownerId, Guid id, Prominence prominence, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new ProjectProminenceSet(id, prominence), ct);

    private static IEnumerable<object> SkillLinkChanges(Project p, IReadOnlyList<ProjectSkillEntryRequest> wanted)
    {
        foreach (var e in wanted)
        {
            var current = p.Skills.FirstOrDefault(l => l.SkillId == e.SkillId);
            if (current is null) yield return new ProjectSkillAttached(p.Id, e.SkillId, null, e.Intensity, e.Hours);
            else if (current.Intensity != e.Intensity || current.Hours != e.Hours) yield return new ProjectSkillLinkRevised(p.Id, e.SkillId, e.Intensity, e.Hours);
        }

        foreach (var l in p.Skills.Where(l => wanted.All(e => e.SkillId != l.SkillId)))
            yield return new ProjectSkillDetached(p.Id, l.SkillId);
    }

    private static string? BlankToNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<OpResult<ProjectDto>?> CheckMilestoneAsync(Guid ownerId, Project p, ProjectMilestoneRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Title)) return OpResult<ProjectDto>.Invalid("Title is required.");
        if (p.Start is DateOnly start && r.On < start) return OpResult<ProjectDto>.Invalid("On can't be before the project's start.");
        if (r.MediaId is Guid mediaId)
        {
            var media = await session.LoadAsync<MediaAsset>(mediaId, ct);
            if (media is null || media.OwnerPrincipalId != ownerId || media.LinkedProjects.All(l => l.ProjectId != p.Id))
                return OpResult<ProjectDto>.Invalid("MediaId must reference one of your media linked to this project.");
        }

        return null;
    }

    private async Task<OpResult<ProjectDto>> AppendAsync(Guid ownerId, Guid id, object @event, CancellationToken ct)
    {
        var p = await LoadOwnedAsync(ownerId, id, ct);
        if (p is null) return OpResult<ProjectDto>.NotFound();
        session.Events.Append(id, @event);
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    private async Task<OpResult<ProjectDto>?> CheckSlugAsync(Guid ownerId, Guid? projectId, string slug, CancellationToken ct)
    {
        if (!ProjectSlug.IsValid(slug))
            return OpResult<ProjectDto>.Invalid("Slug must be lowercase letters and digits in words joined by single hyphens.");
        var taken = await session.Query<Project>().AnyAsync(p => p.OwnerPrincipalId == ownerId && p.Slug == slug && p.Id != projectId, ct);
        return taken ? OpResult<ProjectDto>.Conflict("Another of your projects already uses that slug.") : null;
    }

    private async Task<string> FreeSlugAsync(Guid ownerId, string baseSlug, CancellationToken ct)
    {
        var used = (await session.Query<Project>()
            .Where(p => p.OwnerPrincipalId == ownerId && p.Slug.StartsWith(baseSlug))
            .Select(p => p.Slug)
            .ToListAsync(ct)).ToHashSet();
        var slug = baseSlug;
        for (var n = 2; used.Contains(slug); n++) slug = $"{baseSlug}-{n}";
        return slug;
    }

    private async Task<Project?> LoadOwnedAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        var p = await session.LoadAsync<Project>(id, ct);
        return p is null || p.OwnerPrincipalId != ownerId ? null : p;
    }
}
