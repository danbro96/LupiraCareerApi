using LupiraCareerApi.Core.Domain.Projects;

namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectSkillWarningDto
{
    public required ProjectSkillWarningKind Kind { get; set; }

    public required Guid SkillId { get; set; }

    /// <summary>The linked child when a parent is linked next to it.</summary>
    public required Guid? RelatedSkillId { get; set; }

    public required string Message { get; set; }
}
