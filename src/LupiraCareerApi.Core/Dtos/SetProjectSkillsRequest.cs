namespace LupiraCareerApi.Core.Dtos;

public sealed class SetProjectSkillsRequest
{
    /// <summary>The project's whole skill list; skills left out are removed.</summary>
    public required IReadOnlyList<ProjectSkillEntryRequest> Skills { get; set; }

    /// <summary>Return the result and warnings without saving.</summary>
    public bool DryRun { get; set; }
}
