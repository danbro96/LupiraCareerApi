using LupiraCareerApi.Core.Domain.Projects;

namespace LupiraCareerApi.Core.Dtos;

public sealed class CreateProjectRequest
{
    public required ProjectKind Kind { get; set; }

    public required string Title { get; set; }

    /// <summary>URL name (lowercase words joined by hyphens); derived from the title when omitted.</summary>
    public string? Slug { get; set; }

    public string? Description { get; set; }

    public string? Narrative { get; set; }

    public Guid? EngagementId { get; set; }

    public string? Url { get; set; }

    public DateOnly? Start { get; set; }
}
