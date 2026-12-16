using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Domain.Projects;

public sealed class ProjectSkillLink
{
    public Guid SkillId { get; set; }

    public Intensity Intensity { get; set; }

    public int? Hours { get; set; }

    public DateOnly? AttachedOn { get; set; }
}
