using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Experiences;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using Marten;

namespace LupiraCareerApi.Core.Data;

/// <summary>Deploy step (`--rebuild-projections`): recomputes the event-derived documents after their shape changes.</summary>
public static class ProjectionRebuild
{
    public static async Task RunAsync(IDocumentStore store, CancellationToken ct = default)
    {
        using var daemon = await store.BuildProjectionDaemonAsync();
        await daemon.RebuildProjectionAsync<Project>(ct);
        await daemon.RebuildProjectionAsync<Engagement>(ct);
        await daemon.RebuildProjectionAsync<SkillTimeline>(ct);
        await daemon.RebuildProjectionAsync<SkillMaturity>(ct);
        await daemon.RebuildProjectionAsync<ExperienceRow>(ct);
    }
}
