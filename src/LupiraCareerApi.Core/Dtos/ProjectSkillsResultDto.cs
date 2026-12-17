namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectSkillsResultDto
{
    public required ProjectDto Project { get; set; }

    public required IReadOnlyList<ProjectSkillWarningDto> Warnings { get; set; }

    public required bool Saved { get; set; }
}
