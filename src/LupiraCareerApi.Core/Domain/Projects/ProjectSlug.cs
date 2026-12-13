using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LupiraCareerApi.Core.Domain.Projects;

/// <summary>A project's URL name: lowercase ASCII words joined by single hyphens, unique per owner.</summary>
public static partial class ProjectSlug
{
    public const int MaxLength = 80;

    // Derived slugs stop short of MaxLength so a "-2" suffix still validates.
    private const int DerivedMaxLength = 60;

    public static bool IsValid(string slug) => slug.Length <= MaxLength && Pattern().IsMatch(slug);

    public static string From(string title)
    {
        var sb = new StringBuilder();
        foreach (var c in title.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9')) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }

        var slug = sb.ToString().Trim('-');
        if (slug.Length > DerivedMaxLength) slug = slug[..DerivedMaxLength].TrimEnd('-');
        return slug.Length == 0 ? "project" : slug;
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Pattern();
}
