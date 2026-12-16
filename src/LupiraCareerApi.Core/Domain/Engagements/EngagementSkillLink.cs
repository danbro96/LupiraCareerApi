using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Domain.Engagements;

public sealed class EngagementSkillLink
{
    public Guid SkillId { get; set; }

    public Intensity Intensity { get; set; }

    public DateOnly? AttachedOn { get; set; }
}
