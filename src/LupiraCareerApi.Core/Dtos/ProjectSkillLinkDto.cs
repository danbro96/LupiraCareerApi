using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectSkillLinkDto
{
    public required Guid SkillId { get; set; }

    public required Intensity Intensity { get; set; }

    public required int? Hours { get; set; }
}
