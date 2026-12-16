using LupiraCareerApi.Core.Domain.Projects;

namespace LupiraCareerApi.Core.Dtos;

public sealed class UpdateProjectRequest
{
    public string? Title { get; set; }

    /// <summary>URL name (lowercase words joined by hyphens). A rename keeps the slug.</summary>
    public string? Slug { get; set; }

    public ProjectKind? Kind { get; set; }

    public DateOnly? Start { get; set; }

    public string? Description { get; set; }

    public string? Url { get; set; }

    /// <summary>Markdown; empty clears it.</summary>
    public string? Narrative { get; set; }

    /// <summary>Estimated hours spent on the project; 0 clears it.</summary>
    public int? Hours { get; set; }

    /// <summary>What the caller did on the project.</summary>
    public ProjectRole? Role { get; set; }

    /// <summary>People who worked on it, the caller included; 0 clears it.</summary>
    public int? TeamSize { get; set; }

    /// <summary>Who the project was for.</summary>
    public ProjectAudience? Audience { get; set; }

    /// <summary>Measured results, replacing the current list; an empty list clears it.</summary>
    public IReadOnlyList<ImpactFigureRequest>? Impact { get; set; }
}
