namespace LupiraCareerApi.Core.Dtos;

public sealed class MediaDto
{
    public required Guid Id { get; set; }

    public required string BlobRef { get; set; }

    /// <summary>Presigned read URL, valid for at least 12 hours.</summary>
    public required string Url { get; set; }

    public required string MimeType { get; set; }

    public required int? Width { get; set; }

    public required int? Height { get; set; }

    public required string AltText { get; set; }

    public required string? Caption { get; set; }

    public required bool Archived { get; set; }

    public required bool IsPublished { get; set; }

    public required IReadOnlyList<ProjectLinkDto> LinkedProjects { get; set; }

    public required IReadOnlyList<Guid> LinkedSkillIds { get; set; }
}
