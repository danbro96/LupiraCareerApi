using Lupira.Results;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Domain.Skills.Events;
using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Core.Mappers;
using Marten;

namespace LupiraCareerApi.Core.Application;

/// <summary>Registers the caller's skills and records the dated edge events (learned/applied/deepened/…) that drive
/// the maturity trajectory and timeline read models. Owner-scoped.</summary>
public sealed class SkillService(IDocumentSession session)
{
    public async Task<OpResult<List<SkillDto>>> ListAsync(Guid ownerId, CancellationToken ct = default)
    {
        var items = await session.Query<Skill>().Where(s => s.OwnerPrincipalId == ownerId).ToListAsync(ct);
        return OpResult<List<SkillDto>>.Ok([.. items.OrderBy(s => s.Name).Select(s => s.ToDto())]);
    }

    public async Task<OpResult<SkillDto>> GetAsync(Guid ownerId, Guid id, CancellationToken ct = default)
    {
        var s = await LoadOwnedAsync(ownerId, id, ct);
        return s is null ? OpResult<SkillDto>.NotFound() : OpResult<SkillDto>.Ok(s.ToDto());
    }

    public async Task<OpResult<SkillDto>> RegisterAsync(Guid ownerId, RegisterSkillRequest r, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(r.Name)) return OpResult<SkillDto>.Invalid("Name is required.");
        if (r.ParentSkillId is Guid parentId && await ParentProblemAsync(ownerId, null, parentId, ct) is { } problem) return OpResult<SkillDto>.Invalid(problem);
        var id = Guid.NewGuid();
        session.Events.StartStream<Skill>(id, new SkillRegistered(id, ownerId, r.Name.Trim(), r.Category, r.Aliases, r.ParentSkillId));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    /// <summary>PATCH: applies only the provided fields, each as its own event.</summary>
    public async Task<OpResult<SkillDto>> UpdateAsync(Guid ownerId, Guid id, UpdateSkillRequest r, CancellationToken ct = default)
    {
        var s = await LoadOwnedAsync(ownerId, id, ct);
        if (s is null) return OpResult<SkillDto>.NotFound();
        if (r.ParentSkillId is Guid parentId && await ParentProblemAsync(ownerId, id, parentId, ct) is { } problem) return OpResult<SkillDto>.Invalid(problem);
        if (r.Name is not null) session.Events.Append(id, new SkillRenamed(id, r.Name.Trim()));
        if (r.Category is SkillCategory cat) session.Events.Append(id, new SkillCategoryChanged(id, cat));
        if (r.ParentSkillId is Guid parent) session.Events.Append(id, new SkillReparented(id, parent));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    public Task<OpResult<SkillDto>> AddAliasAsync(Guid ownerId, Guid id, string alias, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new SkillAliasAdded(id, alias), ct);

    public Task<OpResult<SkillDto>> RetireAsync(Guid ownerId, Guid id, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new SkillRetired(id), ct);

    public Task<OpResult<SkillDto>> SetPublishedAsync(Guid ownerId, Guid id, bool published, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, published ? new SkillPublished(id) : new SkillUnpublished(id), ct);

    public Task<OpResult<SkillDto>> SetProminenceAsync(Guid ownerId, Guid id, Prominence prominence, CancellationToken ct = default) =>
        AppendAsync(ownerId, id, new SkillProminenceSet(id, prominence), ct);

    public Task<OpResult<SkillDto>> LearnAsync(Guid ownerId, Guid id, LearnSkillRequest r, CancellationToken ct = default) =>
        AppendEdgeAsync(ownerId, id, r.Context, new SkillLearned(id, r.OccurredOn, r.InitialMaturity, r.Context, r.Evidence, r.Location), ct);

    /// <summary>Corrects the recorded learning; only before the skill has been deepened, so the trajectory stays ordered.</summary>
    public async Task<OpResult<SkillDto>> ReviseLearningAsync(Guid ownerId, Guid id, LearnSkillRequest r, CancellationToken ct = default)
    {
        var s = await LoadOwnedAsync(ownerId, id, ct);
        if (s is null) return OpResult<SkillDto>.NotFound();
        if (s.FirstLearnedOn is null) return OpResult<SkillDto>.Invalid("The skill has no learning to revise yet.");
        if ((await ActiveDeepeningsAsync(id, ct)).Count > 0) return OpResult<SkillDto>.Invalid("A deepened skill's learning can no longer be revised.");
        if (await ContextProblemAsync(ownerId, r.Context, ct) is { } problem) return OpResult<SkillDto>.Invalid(problem);
        session.Events.Append(id, new SkillLearningRevised(id, r.OccurredOn, r.InitialMaturity, r.Context, r.Evidence, r.Location));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    public Task<OpResult<SkillDto>> ApplyAsync(Guid ownerId, Guid id, ApplySkillRequest r, CancellationToken ct = default) =>
        AppendEdgeAsync(ownerId, id, r.Context, new SkillApplied(id, r.OccurredOn, r.Intensity, r.Context, r.Evidence, r.Location), ct);

    public Task<OpResult<SkillDto>> DeepenAsync(Guid ownerId, Guid id, DeepenSkillRequest r, CancellationToken ct = default) =>
        AppendEdgeAsync(ownerId, id, r.Context, new SkillDeepened(id, r.OccurredOn, r.FromMaturity, r.ToMaturity, r.Note, r.Context, r.Evidence, r.Location), ct);

    /// <summary>Withdraws the latest deepening, so a mis-recorded step can be recorded again.</summary>
    public async Task<OpResult<SkillDto>> RetractLatestDeepeningAsync(Guid ownerId, Guid id, CancellationToken ct = default)
    {
        if (await LoadOwnedAsync(ownerId, id, ct) is null) return OpResult<SkillDto>.NotFound();
        if ((await ActiveDeepeningsAsync(id, ct)).LastOrDefault() is not { } latest) return OpResult<SkillDto>.Invalid("The skill has no deepening to retract.");
        session.Events.Append(id, new SkillDeepeningRetracted(id, latest.OccurredOn, latest.FromMaturity, latest.ToMaturity));
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    public async Task<OpResult<SkillTimelineDto>> GetTimelineAsync(Guid ownerId, Guid id, CancellationToken ct = default)
    {
        var t = await session.LoadAsync<SkillTimeline>(id, ct);
        return t is null || t.OwnerPrincipalId != ownerId ? OpResult<SkillTimelineDto>.NotFound() : OpResult<SkillTimelineDto>.Ok(t.ToDto());
    }

    public async Task<OpResult<SkillMaturityDto>> GetMaturityAsync(Guid ownerId, Guid id, CancellationToken ct = default)
    {
        var m = await session.LoadAsync<SkillMaturity>(id, ct);
        return m is null || m.OwnerPrincipalId != ownerId ? OpResult<SkillMaturityDto>.NotFound() : OpResult<SkillMaturityDto>.Ok(m.ToDto());
    }

    private async Task<OpResult<SkillDto>> AppendAsync(Guid ownerId, Guid id, object @event, CancellationToken ct)
    {
        var s = await LoadOwnedAsync(ownerId, id, ct);
        if (s is null) return OpResult<SkillDto>.NotFound();
        session.Events.Append(id, @event);
        await session.SaveChangesAsync(ct);
        return await GetAsync(ownerId, id, ct);
    }

    private async Task<OpResult<SkillDto>> AppendEdgeAsync(Guid ownerId, Guid id, SkillEdgeContext context, object @event, CancellationToken ct)
    {
        if (await LoadOwnedAsync(ownerId, id, ct) is null) return OpResult<SkillDto>.NotFound();
        if (await ContextProblemAsync(ownerId, context, ct) is { } problem) return OpResult<SkillDto>.Invalid(problem);
        return await AppendAsync(ownerId, id, @event, ct);
    }

    private async Task<string?> ContextProblemAsync(Guid ownerId, SkillEdgeContext context, CancellationToken ct) => context.Kind switch
    {
        SkillContextKind.InEngagement when context.EngagementId is not Guid eid || !await session.OwnsEngagementAsync(ownerId, eid, ct) => "Context." + Ownership.NotYourEngagement,
        SkillContextKind.InProject when context.ProjectId is not Guid pid || !await session.OwnsProjectAsync(ownerId, pid, ct) => "Context." + Ownership.NotYourProject,
        _ => null,
    };

    private async Task<string?> ParentProblemAsync(Guid ownerId, Guid? skillId, Guid parentId, CancellationToken ct)
    {
        var at = await LoadOwnedAsync(ownerId, parentId, ct);
        if (at is null) return "Parent" + Ownership.NotYourSkill;
        var seen = new HashSet<Guid>();
        while (at is not null && seen.Add(at.Id))
        {
            if (at.Id == skillId) return "A skill can't sit under itself or one of its sub-skills.";
            at = at.ParentSkillId is Guid up ? await LoadOwnedAsync(ownerId, up, ct) : null;
        }

        return null;
    }

    private async Task<Skill?> LoadOwnedAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        var s = await session.LoadAsync<Skill>(id, ct);
        return s is null || s.OwnerPrincipalId != ownerId ? null : s;
    }

    private async Task<List<SkillDeepened>> ActiveDeepeningsAsync(Guid id, CancellationToken ct)
    {
        var active = new List<SkillDeepened>();
        foreach (var e in await session.Events.FetchStreamAsync(id, token: ct))
        {
            if (e.Data is SkillDeepened d) active.Add(d);
            else if (e.Data is SkillDeepeningRetracted && active.Count > 0) active.RemoveAt(active.Count - 1);
        }

        return active;
    }
}
