namespace LupiraCareerApi.Core.Dtos;

/// <summary>Partial profile edit: null keeps a field, empty clears it. Publication is not changed here.</summary>
public sealed class ReviseProfileRequest
{
    public string? FullName { get; set; }

    public string? Tagline { get; set; }

    public string? Bio { get; set; }

    public string? Location { get; set; }

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? GithubUrl { get; set; }

    public string? LinkedInUrl { get; set; }

    public string? WebsiteUrl { get; set; }
}
