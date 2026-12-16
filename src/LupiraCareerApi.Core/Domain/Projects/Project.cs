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

    public int? Hours { get; set; }

    public ProjectRole? Role { get; set; }

    public int? TeamSize { get; set; }

    public ProjectAudience? Audience { get; set; }

    public List<ImpactFigure> Impact { get; set; } = new();

    public List<ProjectSkillLink> Skills { get; set; } = new();

    public List<ProjectMilestone> Milestones { get; set; } = new();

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
        if (Skills.All(l => l.SkillId != e.SkillId))
            Skills.Add(new ProjectSkillLink { SkillId = e.SkillId, Intensity = e.Intensity, Hours = e.Hours, AttachedOn = e.AttachedOn });
    }

    public void Apply(ProjectSkillLinkRevised e)
    {
        var link = Skills.FirstOrDefault(l => l.SkillId == e.SkillId);
        if (link is null) return;
        link.Intensity = e.Intensity;
        link.Hours = e.Hours;
    }

    public void Apply(ProjectSkillDetached e) => Skills.RemoveAll(l => l.SkillId == e.SkillId);

    public void Apply(ProjectHoursSet e) => Hours = e.Hours;

    public void Apply(ProjectRoleSet e) => Role = e.Role;

    public void Apply(ProjectTeamSizeSet e) => TeamSize = e.TeamSize;

    public void Apply(ProjectAudienceSet e) => Audience = e.Audience;

    public void Apply(ProjectImpactSet e) => Impact = [.. e.Figures];

    public void Apply(ProjectMilestoneRecorded e)
    {
        Milestones.Add(new ProjectMilestone { Id = e.MilestoneId, On = e.On, Title = e.Title, Note = e.Note, MediaId = e.MediaId });
        SortMilestones();
    }

    public void Apply(ProjectMilestoneRevised e)
    {
        var m = Milestones.FirstOrDefault(x => x.Id == e.MilestoneId);
        if (m is null) return;
        m.On = e.On;
        m.Title = e.Title;
        m.Note = e.Note;
        m.MediaId = e.MediaId;
        SortMilestones();
    }

    public void Apply(ProjectMilestoneRemoved e) => Milestones.RemoveAll(m => m.Id == e.MilestoneId);

    public void Apply(ProjectPublished _) => IsPublished = true;

    public void Apply(ProjectUnpublished _) => IsPublished = false;

    public void Apply(ProjectProminenceSet e) => Prominence = e.Prominence;

    private void SortMilestones() => Milestones = [.. Milestones.OrderBy(m => m.On)];
}
