using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Projects.Events;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;
using Xunit;

namespace LupiraCareerApi.UnitTests;

public class ProjectTests
{
    private static (Project p, Guid id) Started()
    {
        var p = new Project();
        var id = Guid.NewGuid();
        p.Apply(new ProjectStarted(id, Guid.NewGuid(), ProjectKind.Professional, "Rebuild", "desc", null, "https://x", new DateOnly(2021, 3, 1)));
        return (p, id);
    }

    [Fact]
    public void Started_defaults_to_active()
    {
        var (p, _) = Started();
        Assert.Equal("Rebuild", p.Title);
        Assert.Equal(ProjectStatus.Active, p.Status);
        Assert.Equal(new DateOnly(2021, 3, 1), p.Start);
    }

    [Fact]
    public void Shipped_sets_status_end_and_outcome()
    {
        var (p, id) = Started();
        p.Apply(new ProjectShipped(id, new DateOnly(2021, 9, 1), "launched"));
        Assert.Equal(ProjectStatus.Shipped, p.Status);
        Assert.Equal(new DateOnly(2021, 9, 1), p.End);
        Assert.Equal("launched", p.Outcome);
    }

    [Fact]
    public void Narrated_sets_the_narrative()
    {
        var (p, id) = Started();
        p.Apply(new ProjectNarrated(id, "## Problem\nslow"));
        Assert.Equal("## Problem\nslow", p.Narrative);
    }

    [Fact]
    public void Engagement_attach_and_detach()
    {
        var (p, id) = Started();
        var eng = Guid.NewGuid();
        p.Apply(new ProjectAttachedToEngagement(id, eng));
        Assert.Equal(eng, p.EngagementId);
        p.Apply(new ProjectDetachedFromEngagement(id));
        Assert.Null(p.EngagementId);
    }

    [Fact]
    public void Starts_private_and_follows_publish_and_unpublish()
    {
        var (p, id) = Started();
        Assert.False(p.IsPublished);
        p.Apply(new ProjectPublished(id));
        Assert.True(p.IsPublished);
        p.Apply(new ProjectUnpublished(id));
        Assert.False(p.IsPublished);
    }

    [Fact]
    public void Starts_standard_and_follows_prominence_set()
    {
        var (p, id) = Started();
        Assert.Equal(Prominence.Standard, p.Prominence);
        p.Apply(new ProjectProminenceSet(id, Prominence.Featured));
        Assert.Equal(Prominence.Featured, p.Prominence);
    }

    [Fact]
    public void StartCorrected_and_Reclassified_revise_start_and_kind()
    {
        var (p, id) = Started();
        p.Apply(new ProjectStartCorrected(id, new DateOnly(2020, 8, 10)));
        p.Apply(new ProjectReclassified(id, ProjectKind.Personal));
        Assert.Equal(new DateOnly(2020, 8, 10), p.Start);
        Assert.Equal(ProjectKind.Personal, p.Kind);
    }

    [Fact]
    public void Shelved_sets_status_end_and_reason()
    {
        var (p, id) = Started();
        p.Apply(new ProjectShelved(id, new DateOnly(2024, 7, 8), "wound down"));
        Assert.Equal(ProjectStatus.Shelved, p.Status);
        Assert.Equal(new DateOnly(2024, 7, 8), p.End);
        Assert.Equal("wound down", p.Outcome);
    }

    [Fact]
    public void Reopened_returns_to_active_and_clears_end_and_outcome()
    {
        var (p, id) = Started();
        p.Apply(new ProjectShipped(id, new DateOnly(2025, 8, 1), "done"));
        p.Apply(new ProjectReopened(id));
        Assert.Equal(ProjectStatus.Active, p.Status);
        Assert.Null(p.End);
        Assert.Null(p.Outcome);
    }

    [Fact]
    public void Slug_follows_the_slug_events()
    {
        var (p, id) = Started();
        p.Apply(new ProjectSlugSet(id, "rebuild"));
        Assert.Equal("rebuild", p.Slug);
        p.Apply(new ProjectRenamed(id, "Something else"));
        Assert.Equal("rebuild", p.Slug);
    }

    [Theory]
    [InlineData("Test Bench Automation", "test-bench-automation")]
    [InlineData("Rätt & Snabbt — Provbänk 2.0!", "ratt-snabbt-provbank-2-0")]
    [InlineData("  ---  ", "project")]
    public void Slug_is_derived_from_a_title(string title, string slug) =>
        Assert.Equal(slug, ProjectSlug.From(title));

    [Theory]
    [InlineData("rapadd", true)]
    [InlineData("test-bench-2", true)]
    [InlineData("Test", false)]
    [InlineData("-lead", false)]
    [InlineData("double--dash", false)]
    [InlineData("", false)]
    public void Slug_validity(string slug, bool valid) =>
        Assert.Equal(valid, ProjectSlug.IsValid(slug));

    [Fact]
    public void Skill_attach_carries_intensity_and_hours_and_is_idempotent()
    {
        var (p, id) = Started();
        var skill = Guid.NewGuid();
        p.Apply(new ProjectSkillAttached(id, skill, new DateOnly(2021, 4, 1), Intensity.Core, 120));
        p.Apply(new ProjectSkillAttached(id, skill, null, Intensity.Touched, null));
        var link = Assert.Single(p.Skills);
        Assert.Equal(skill, link.SkillId);
        Assert.Equal(Intensity.Core, link.Intensity);
        Assert.Equal(120, link.Hours);
        Assert.Equal(new DateOnly(2021, 4, 1), link.AttachedOn);
    }

    [Fact]
    public void Skill_link_revision_replaces_intensity_and_hours()
    {
        var (p, id) = Started();
        var skill = Guid.NewGuid();
        p.Apply(new ProjectSkillAttached(id, skill, null, Intensity.Touched, null));
        p.Apply(new ProjectSkillLinkRevised(id, skill, Intensity.Regular, 40));
        var link = Assert.Single(p.Skills);
        Assert.Equal(Intensity.Regular, link.Intensity);
        Assert.Equal(40, link.Hours);
    }

    [Fact]
    public void Skill_detach_removes_the_link()
    {
        var (p, id) = Started();
        var skill = Guid.NewGuid();
        p.Apply(new ProjectSkillAttached(id, skill, null, Intensity.Regular, null));
        p.Apply(new ProjectSkillDetached(id, skill));
        Assert.Empty(p.Skills);
    }

    [Fact]
    public void Hours_set_and_cleared()
    {
        var (p, id) = Started();
        p.Apply(new ProjectHoursSet(id, 300));
        Assert.Equal(300, p.Hours);
        p.Apply(new ProjectHoursSet(id, null));
        Assert.Null(p.Hours);
    }

    [Fact]
    public void Milestones_are_kept_in_date_order_and_can_be_revised_and_removed()
    {
        var (p, id) = Started();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        p.Apply(new ProjectMilestoneRecorded(id, second, new DateOnly(2021, 8, 1), "Launch", "Went live", null));
        p.Apply(new ProjectMilestoneRecorded(id, first, new DateOnly(2021, 4, 1), "Prototype", null, null));

        Assert.Equal([first, second], p.Milestones.Select(m => m.Id));

        var media = Guid.NewGuid();
        p.Apply(new ProjectMilestoneRevised(id, first, new DateOnly(2021, 9, 1), "Prototype demo", "Shown to the team", media));

        Assert.Equal([second, first], p.Milestones.Select(m => m.Id));
        var revised = p.Milestones.Last();
        Assert.Equal((new DateOnly(2021, 9, 1), "Prototype demo", "Shown to the team", media), (revised.On, revised.Title, revised.Note, revised.MediaId));

        p.Apply(new ProjectMilestoneRemoved(id, second));

        Assert.Equal([first], p.Milestones.Select(m => m.Id));
    }

    [Fact]
    public void Role_team_audience_and_impact_are_set_and_cleared()
    {
        var (p, id) = Started();
        p.Apply(new ProjectRoleSet(id, ProjectRole.Lead));
        p.Apply(new ProjectTeamSizeSet(id, 4));
        p.Apply(new ProjectAudienceSet(id, ProjectAudience.Customers));
        p.Apply(new ProjectImpactSet(id, [new ImpactFigure { Label = "Revenue", Value = "1.89 MSEK" }]));

        Assert.Equal((ProjectRole.Lead, 4, ProjectAudience.Customers), (p.Role, p.TeamSize, p.Audience));
        var figure = Assert.Single(p.Impact);
        Assert.Equal(("Revenue", "1.89 MSEK"), (figure.Label, figure.Value));

        p.Apply(new ProjectTeamSizeSet(id, null));
        p.Apply(new ProjectImpactSet(id, []));

        Assert.Null(p.TeamSize);
        Assert.Empty(p.Impact);
    }
}
