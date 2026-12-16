using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Dtos;

public sealed class EngagementSkillLinkDto
{
    public required Guid SkillId { get; set; }

    public required Intensity Intensity { get; set; }
}
