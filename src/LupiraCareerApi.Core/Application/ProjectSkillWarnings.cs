using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;

namespace LupiraCareerApi.Core.Application;

internal static class ProjectSkillWarnings
{
    public static List<ProjectSkillWarningDto> For(IReadOnlyList<ProjectSkillEntryRequest> entries, IReadOnlyDictionary<Guid, Skill> skills, int? projectHours)
    {
        var linked = entries.Select(e => e.SkillId).ToHashSet();
        var warnings = new List<ProjectSkillWarningDto>();
        foreach (var e in entries)
        {
            foreach (var ancestor in AncestorsOf(e.SkillId, skills).Where(linked.Contains))
                warnings.Add(Warning(ProjectSkillWarningKind.ParentAndChildLinked, ancestor, e.SkillId,
                    $"{skills[ancestor].Name} is covered by its child {skills[e.SkillId].Name}; link only the most specific skill."));
        }

        foreach (var e in entries)
        {
            var name = skills[e.SkillId].Name;
            if (e.Intensity == Intensity.Core && e.Hours is int hours && projectHours is int total && hours * 3 < total)
                warnings.Add(Warning(ProjectSkillWarningKind.CoreUnderThirdOfProjectHours, e.SkillId, null,
                    $"{name} is Core with {hours} of {total} hours, under a third of the project."));
            if (e.Intensity != Intensity.Touched && e.Hours is null)
                warnings.Add(Warning(ProjectSkillWarningKind.HoursMissing, e.SkillId, null, $"{name} is {e.Intensity} but has no hours."));
        }

        return warnings;
    }

    private static IEnumerable<Guid> AncestorsOf(Guid skillId, IReadOnlyDictionary<Guid, Skill> skills)
    {
        var seen = new HashSet<Guid> { skillId };
        for (var parent = skills[skillId].ParentSkillId; parent is Guid id && skills.ContainsKey(id) && seen.Add(id); parent = skills[id].ParentSkillId)
            yield return id;
    }

    private static ProjectSkillWarningDto Warning(ProjectSkillWarningKind kind, Guid skillId, Guid? related, string message) =>
        new() { Kind = kind, SkillId = skillId, RelatedSkillId = related, Message = message };
}
