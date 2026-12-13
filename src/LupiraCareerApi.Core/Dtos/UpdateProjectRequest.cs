using LupiraCareerApi.Core.Domain.Projects;

namespace LupiraCareerApi.Core.Dtos;

public sealed class UpdateProjectRequest
{
    public string? Title { get; set; }

    public ProjectKind? Kind { get; set; }

    public DateOnly? Start { get; set; }

    public string? Description { get; set; }

    public string? Url { get; set; }

    /// <summary>Markdown; empty clears it.</summary>
    public string? Narrative { get; set; }
}
