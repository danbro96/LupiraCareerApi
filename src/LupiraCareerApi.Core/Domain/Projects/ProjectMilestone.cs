namespace LupiraCareerApi.Core.Domain.Projects;

public sealed class ProjectMilestone
{
    public Guid Id { get; set; }

    public DateOnly On { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Note { get; set; }

    public Guid? MediaId { get; set; }
}
