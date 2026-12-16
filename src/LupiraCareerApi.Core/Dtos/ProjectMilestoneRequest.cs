namespace LupiraCareerApi.Core.Dtos;

public sealed class ProjectMilestoneRequest
{
    /// <summary>The day it happened; not before the project's start.</summary>
    public required DateOnly On { get; set; }

    public required string Title { get; set; }

    public string? Note { get; set; }

    /// <summary>One of the caller's media already linked to this project.</summary>
    public Guid? MediaId { get; set; }
}
