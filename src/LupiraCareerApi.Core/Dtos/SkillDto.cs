using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Dtos;

public sealed class SkillDto
{
    public required Guid Id { get; set; }

    public required string Name { get; set; }

    public required SkillCategory Category { get; set; }

    public required IReadOnlyList<string> Aliases { get; set; }

    public required Guid? ParentSkillId { get; set; }

    public required bool Retired { get; set; }

    public required bool IsPublished { get; set; }

    public required Prominence Prominence { get; set; }

    public required DateOnly? FirstLearnedOn { get; set; }

    public required Maturity CurrentMaturity { get; set; }
}
