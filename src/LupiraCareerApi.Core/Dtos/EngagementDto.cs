using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Dtos;

public sealed class EngagementDto
{
    public required Guid Id { get; set; }

    public required EngagementKind Kind { get; set; }

    public required Guid OrganizationId { get; set; }

    public required string? OrganizationName { get; set; }

    public required DateOnly Start { get; set; }

    public required DateOnly? End { get; set; }

    public required Location? Location { get; set; }

    public required string? Summary { get; set; }

    public required bool IsPublished { get; set; }

    public required Prominence Prominence { get; set; }

    public required string? CurrentTitle { get; set; }

    public required IReadOnlyList<TitleEpochDto> Titles { get; set; }

    public required IReadOnlyList<EngagementSkillLinkDto> Skills { get; set; }
}
