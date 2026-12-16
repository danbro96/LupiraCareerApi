namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectMilestoneDto
{
    public required Guid Id { get; set; }

    public required DateOnly On { get; set; }

    public required string Title { get; set; }

    public required string? Note { get; set; }

    public required Guid? MediaId { get; set; }
}
