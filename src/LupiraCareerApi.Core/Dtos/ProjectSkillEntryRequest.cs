using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectSkillEntryRequest
{
    public required Guid SkillId { get; set; }

    public required Intensity Intensity { get; set; }

    /// <summary>Estimated hours the skill was exercised on the project; never more than the project's own hours.</summary>
    public int? Hours { get; set; }
}
