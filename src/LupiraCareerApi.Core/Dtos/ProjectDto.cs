using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectDto
{
    public required Guid Id { get; set; }

    public required ProjectKind Kind { get; set; }

    public required string Title { get; set; }

    public required string Slug { get; set; }

    public required string? Description { get; set; }

    public required string? Narrative { get; set; }

    public required string? Url { get; set; }

    public required Guid? EngagementId { get; set; }

    public required DateOnly? Start { get; set; }

    public required DateOnly? End { get; set; }

    public required string? Outcome { get; set; }

    public required ProjectStatus Status { get; set; }

    public required bool IsPublished { get; set; }

    public required Prominence Prominence { get; set; }

    public required int? Hours { get; set; }

    public required ProjectRole? Role { get; set; }

    public required int? TeamSize { get; set; }

    public required ProjectAudience? Audience { get; set; }

    public required IReadOnlyList<ProjectImpactDto> Impact { get; set; }

    public required IReadOnlyList<ProjectSkillLinkDto> Skills { get; set; }

    public required IReadOnlyList<ProjectMilestoneDto> Milestones { get; set; }
}
