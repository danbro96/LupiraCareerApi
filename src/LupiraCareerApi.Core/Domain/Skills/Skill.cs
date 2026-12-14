using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills.Events;

namespace LupiraCareerApi.Core.Domain.Skills;

/// <summary>A competence with a maturity that evolves through dated edge events (learned/applied/deepened/…).
/// Event-sourced; one stream per skill, owned by a single <see cref="OwnerPrincipalId"/>.</summary>
public class Skill
{
    public Guid Id { get; set; }

    public int Version { get; set; }

    public Guid OwnerPrincipalId { get; set; }

    public string Name { get; set; } = string.Empty;

    public SkillCategory Category { get; set; }

    public List<string> Aliases { get; set; } = new();

    public Guid? ParentSkillId { get; set; }

    public bool Retired { get; set; }

    public bool IsPublished { get; set; }

    public Prominence Prominence { get; set; }

    public DateOnly? FirstLearnedOn { get; set; }

    public Maturity CurrentMaturity { get; set; } = Maturity.Aware;

    public void Apply(SkillRegistered e)
    {
        Id = e.SkillId;
        OwnerPrincipalId = e.OwnerPrincipalId;
        Name = e.Name;
        Category = e.Category;
        Aliases = e.Aliases?.ToList() ?? new();
        ParentSkillId = e.ParentSkillId;
    }

    public void Apply(SkillRenamed e) => Name = e.NewName;

    public void Apply(SkillCategoryChanged e) => Category = e.NewCategory;

    public void Apply(SkillAliasAdded e)
    {
        if (!Aliases.Contains(e.Alias))
            Aliases.Add(e.Alias);
    }

    public void Apply(SkillReparented e) => ParentSkillId = e.NewParentSkillId;

    public void Apply(SkillRetired _) => Retired = true;

    public void Apply(SkillPublished _) => IsPublished = true;

    public void Apply(SkillUnpublished _) => IsPublished = false;

    public void Apply(SkillProminenceSet e) => Prominence = e.Prominence;

    public void Apply(SkillLearned e)
    {
        FirstLearnedOn ??= e.OccurredOn;
        CurrentMaturity = e.InitialMaturity;
    }

    public void Apply(SkillLearningRevised e)
    {
        FirstLearnedOn = e.OccurredOn;
        CurrentMaturity = e.InitialMaturity;
    }

    public void Apply(SkillDeepened e) => CurrentMaturity = e.ToMaturity;

    public void Apply(SkillDeepeningRetracted e) => CurrentMaturity = e.FromMaturity;
}
