using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectSkillLinkRequest
{
    public required Intensity Intensity { get; set; }

    /// <summary>Estimated hours the skill was exercised on the project; never more than the project's own hours.</summary>
    public int? Hours { get; set; }

    public DateOnly? On { get; set; }
}
