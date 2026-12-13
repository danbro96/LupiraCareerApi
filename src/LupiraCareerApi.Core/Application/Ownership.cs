using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using Marten;

namespace LupiraCareerApi.Core.Application;

internal static class Ownership
{
    public const string NotYourSkill = "SkillId must reference one of your skills.";
    public const string NotYourProject = "ProjectId must reference one of your projects.";
    public const string NotYourEngagement = "EngagementId must reference one of your engagements.";

    public static async Task<bool> OwnsSkillAsync(this IQuerySession session, Guid ownerId, Guid skillId, CancellationToken ct) =>
        await session.LoadAsync<Skill>(skillId, ct) is { } s && s.OwnerPrincipalId == ownerId;

    public static async Task<bool> OwnsProjectAsync(this IQuerySession session, Guid ownerId, Guid projectId, CancellationToken ct) =>
        await session.LoadAsync<Project>(projectId, ct) is { } p && p.OwnerPrincipalId == ownerId;

    public static async Task<bool> OwnsEngagementAsync(this IQuerySession session, Guid ownerId, Guid engagementId, CancellationToken ct) =>
        await session.LoadAsync<Engagement>(engagementId, ct) is { } e && e.OwnerPrincipalId == ownerId;
}
