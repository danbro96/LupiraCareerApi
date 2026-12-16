using LupiraCareerApi.Core.Domain.Artifacts;
using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Goals;
using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Organizations;
using LupiraCareerApi.Core.Domain.Profiles;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;

namespace LupiraCareerApi.Core.Mappers;

/// <summary>Maps event-sourced aggregates + documents to their wire DTOs. Pure, allocation-light projections —
/// the only place the read shape is assembled, so REST and MCP return identical structures.</summary>
public static class CareerMappers
{
    public static EngagementDto ToDto(this Engagement e, string? organizationName = null) => new()
    {
        Id = e.Id,
        Kind = e.Kind,
        OrganizationId = e.OrganizationId,
        OrganizationName = organizationName,
        Start = e.Start,
        End = e.End,
        Location = e.Location,
        Summary = e.Summary,
        IsPublished = e.IsPublished,
        Prominence = e.Prominence,
        CurrentTitle = e.CurrentTitle,
        Titles = [.. e.Titles.Select(t => new TitleEpochDto { TitleId = t.TitleId, Text = t.Text, From = t.From, To = t.To })],
        Skills = [.. e.Skills.Select(l => new EngagementSkillLinkDto { SkillId = l.SkillId, Intensity = l.Intensity })],
    };

    public static ProjectDto ToDto(this Project p) => new()
    {
        Id = p.Id,
        Kind = p.Kind,
        Title = p.Title,
        Slug = p.Slug,
        Description = p.Description,
        Narrative = p.Narrative,
        Url = p.Url,
        EngagementId = p.EngagementId,
        Start = p.Start,
        End = p.End,
        Outcome = p.Outcome,
        Status = p.Status,
        IsPublished = p.IsPublished,
        Prominence = p.Prominence,
        Hours = p.Hours,
        Role = p.Role,
        TeamSize = p.TeamSize,
        Audience = p.Audience,
        Impact = [.. p.Impact.Select(i => new ProjectImpactDto { Label = i.Label, Value = i.Value })],
        Skills = [.. p.Skills.Select(l => new ProjectSkillLinkDto { SkillId = l.SkillId, Intensity = l.Intensity, Hours = l.Hours })],
        Milestones = [.. p.Milestones.Select(m => new ProjectMilestoneDto { Id = m.Id, On = m.On, Title = m.Title, Note = m.Note, MediaId = m.MediaId })],
    };

    public static SkillDto ToDto(this Skill s) => new()
    {
        Id = s.Id,
        Name = s.Name,
        Category = s.Category,
        Aliases = [.. s.Aliases],
        ParentSkillId = s.ParentSkillId,
        Retired = s.Retired,
        IsPublished = s.IsPublished,
        Prominence = s.Prominence,
        FirstLearnedOn = s.FirstLearnedOn,
        CurrentMaturity = s.CurrentMaturity,
    };

    public static GoalDto ToDto(this Goal g) => new()
    {
        Id = g.Id,
        SkillId = g.SkillId,
        TargetMaturity = g.TargetMaturity,
        Deadline = g.Deadline,
        Motivation = g.Motivation,
        Status = g.Status,
        ResolvedAt = g.ResolvedAt,
        ResolutionReason = g.ResolutionReason,
        EvidenceArtifactId = g.EvidenceArtifactId,
        Progress = [.. g.Progress.Select(ToDto)],
    };

    public static ArtifactDto ToDto(this Artifact a) => new()
    {
        Id = a.Id,
        Kind = a.Kind,
        Url = a.Url,
        Title = a.Title,
        Description = a.Description,
        ProducedOn = a.ProducedOn,
        Archived = a.Archived,
        IsPublished = a.IsPublished,
        LinkedProjectIds = [.. a.LinkedProjectIds],
        LinkedEngagementIds = [.. a.LinkedEngagementIds],
        LinkedSkills = [.. a.LinkedSkills.Select(ToDto)],
    };

    public static MediaDto ToDto(this MediaAsset m, Uri url) => new()
    {
        Id = m.Id,
        BlobRef = m.BlobRef,
        Url = url.ToString(),
        MimeType = m.MimeType,
        Width = m.Width,
        Height = m.Height,
        AltText = m.AltText,
        Caption = m.Caption,
        Archived = m.Archived,
        IsPublished = m.IsPublished,
        LinkedProjects = [.. m.LinkedProjects.Select(ToDto)],
        LinkedSkillIds = [.. m.LinkedSkillIds],
    };

    public static OrganizationDto ToDto(this Organization o) => new()
    {
        Id = o.Id,
        Name = o.Name,
        Kind = o.Kind,
        Url = o.Url,
        CalContactGroupRef = o.CalContactGroupRef,
    };

    public static ProfileDto ToDto(this Profile p) => new()
    {
        OwnerPrincipalId = p.OwnerPrincipalId,
        FullName = p.FullName,
        Tagline = p.Tagline,
        Bio = p.Bio,
        Location = p.Location,
        Email = p.Email,
        Phone = p.Phone,
        GithubUrl = p.GithubUrl,
        LinkedInUrl = p.LinkedInUrl,
        WebsiteUrl = p.WebsiteUrl,
        PublicHandle = p.PublicHandle,
        IsPublished = p.IsPublished,
    };

    public static GoalProgressEntryDto ToDto(this GoalProgressEntry e) => new()
    {
        RecordedAt = e.RecordedAt,
        Note = e.Note,
        LinkedEventId = e.LinkedEventId,
    };

    public static ArtifactSkillLinkDto ToDto(this ArtifactSkillLink l) => new()
    {
        SkillId = l.SkillId,
        Role = l.Role,
    };

    public static ProjectLinkDto ToDto(this ProjectLink l) => new()
    {
        ProjectId = l.ProjectId,
        Role = l.Role,
    };

    public static SkillMaturityDto ToDto(this SkillMaturity m) => new()
    {
        Id = m.Id,
        Current = m.Current,
        Trajectory = [.. m.Trajectory.Select(ToDto)],
    };

    public static SkillMaturityPointDto ToDto(this SkillMaturityPoint p) => new()
    {
        OccurredOn = p.OccurredOn,
        Maturity = p.Maturity,
        Reason = p.Reason,
    };

    public static SkillTimelineDto ToDto(this SkillTimeline t) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Entries = [.. t.Entries.Select(ToDto)],
    };

    public static SkillTimelineEntryDto ToDto(this SkillTimelineEntry e) => new()
    {
        Kind = e.Kind,
        OccurredOn = e.OccurredOn,
        ContextKind = e.ContextKind,
        ContextId = e.ContextId,
        ContextLabel = e.ContextLabel,
        Maturity = e.Maturity,
        OtherSkillId = e.OtherSkillId,
        Note = e.Note,
    };
}
