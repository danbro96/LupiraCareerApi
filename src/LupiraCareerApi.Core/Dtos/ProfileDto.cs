namespace LupiraCareerApi.Core.Dtos;

public sealed class ProfileDto
{
    public required Guid OwnerPrincipalId { get; set; }

    public required string FullName { get; set; }

    public required string? Tagline { get; set; }

    public required string? Bio { get; set; }

    public required string? Location { get; set; }

    public required string? Email { get; set; }

    public required string? Phone { get; set; }

    public required string? GithubUrl { get; set; }

    public required string? LinkedInUrl { get; set; }

    public required string? WebsiteUrl { get; set; }

    public required string? PublicHandle { get; set; }

    public required bool IsPublished { get; set; }

    public static ProfileDto Empty(Guid ownerId) => new()
    {
        OwnerPrincipalId = ownerId,
        FullName = string.Empty,
        Tagline = null,
        Bio = null,
        Location = null,
        Email = null,
        Phone = null,
        GithubUrl = null,
        LinkedInUrl = null,
        WebsiteUrl = null,
        PublicHandle = null,
        IsPublished = false,
    };
}
