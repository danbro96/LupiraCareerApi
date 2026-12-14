using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Projects.Events;
using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Domain.Projects;

/// <summary>A piece of work — optionally under an <see cref="Engagement"/> — with a lifecycle and applied skills.
/// Event-sourced; one stream per project, owned by a single <see cref="OwnerPrincipalId"/>.</summary>
public class Project
{
    public Guid Id { get; set; }

    public int Version { get; set; }

    public Guid OwnerPrincipalId { get; set; }

    public ProjectKind Kind { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Narrative { get; set; }

    public string? Url { get; set; }

    public Guid? EngagementId { get; set; }

    public DateOnly? Start { get; set; }

    public DateOnly? End { get; set; }

    public string? Outcome { get; set; }

    public ProjectStatus Status { get; set; } = ProjectStatus.Active;

    public bool IsPublished { get; set; }

    public Prominence Prominence { get; set; }

    public List<Guid> SkillIds { get; set; } = new();

    public void Apply(ProjectStarted e)
    {
        Id = e.ProjectId;
        OwnerPrincipalId = e.OwnerPrincipalId;
        Kind = e.Kind;
        Title = e.Title;
        Description = e.Description;
        EngagementId = e.EngagementId;
        Url = e.Url;
        Start = e.StartDate;
    }

    public void Apply(ProjectRenamed e) => Title = e.NewTitle;

    public void Apply(ProjectSlugSet e) => Slug = e.Slug;

    public void Apply(ProjectReclassified e) => Kind = e.NewKind;

    public void Apply(ProjectStartCorrected e) => Start = e.NewStartDate;

    public void Apply(ProjectDescribed e) => Description = e.Description;

    public void Apply(ProjectNarrated e) => Narrative = e.Narrative;

    public void Apply(ProjectUrlSet e) => Url = e.Url;

    public void Apply(ProjectAttachedToEngagement e) => EngagementId = e.EngagementId;

    public void Apply(ProjectDetachedFromEngagement _) => EngagementId = null;

    public void Apply(ProjectShipped e)
    {
        End = e.ShippedOn;
        Outcome = e.Outcome;
        Status = ProjectStatus.Shipped;
    }

    public void Apply(ProjectShelved e)
    {
        End = e.ShelvedOn;
        Outcome = e.Reason;
        Status = ProjectStatus.Shelved;
    }

    public void Apply(ProjectArchived _) => Status = ProjectStatus.Archived;

    public void Apply(ProjectReopened _)
    {
        End = null;
        Outcome = null;
        Status = ProjectStatus.Active;
    }

    public void Apply(ProjectSkillAttached e)
    {
        if (!SkillIds.Contains(e.SkillId))
            SkillIds.Add(e.SkillId);
    }

    public void Apply(ProjectSkillDetached e) => SkillIds.Remove(e.SkillId);

    public void Apply(ProjectPublished _) => IsPublished = true;

    public void Apply(ProjectUnpublished _) => IsPublished = false;

    public void Apply(ProjectProminenceSet e) => Prominence = e.Prominence;
}
