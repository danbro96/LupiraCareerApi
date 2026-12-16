using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Dtos;

public sealed class EngagementSkillLinkRequest
{
    public required Intensity Intensity { get; set; }

    public DateOnly? On { get; set; }
}
