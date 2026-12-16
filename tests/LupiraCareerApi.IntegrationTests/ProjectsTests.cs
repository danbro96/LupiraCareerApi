using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Core.Domain.Skills;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class ProjectsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Create_with_non_owned_engagement_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var resp = await api.PostAsJsonAsync("/projects",
            new CreateProjectRequest { Kind = ProjectKind.Professional, Title = "X", Description = null, EngagementId = Guid.NewGuid(), Url = null, Start = null }, TestJson.Options);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Create_get_and_patch()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api, "Rebuild");

        var got = await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options);
        Assert.Equal("Rebuild", got!.Title);
        Assert.Equal(ProjectStatus.Active, got.Status);

        var resp = await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Title = "Rebuilt", Description = "new desc", Url = "https://x" }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var updated = await resp.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal("Rebuilt", updated!.Title);
        Assert.Equal("new desc", updated.Description);
        Assert.Equal("https://x", updated.Url);
    }

    [Fact]
    public async Task Narrative_is_written_on_create_kept_by_other_patches_and_cleared_by_empty()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var resp = await api.PostAsJsonAsync("/projects",
            new CreateProjectRequest { Kind = ProjectKind.Personal, Title = "Lupira", Narrative = "## Problem\nToo many apps." }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var created = await resp.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal("## Problem\nToo many apps.", created!.Narrative);

        var retitled = await (await api.PatchAsJsonAsync($"/projects/{created.Id}", new UpdateProjectRequest { Title = "Lupira platform" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal("## Problem\nToo many apps.", retitled!.Narrative);

        var rewritten = await (await api.PatchAsJsonAsync($"/projects/{created.Id}", new UpdateProjectRequest { Narrative = "## Outcome" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal("## Outcome", rewritten!.Narrative);

        var cleared = await (await api.PatchAsJsonAsync($"/projects/{created.Id}", new UpdateProjectRequest { Narrative = "" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Null(cleared!.Narrative);
    }

    [Fact]
    public async Task Ship_shelve_and_archive_transition_status()
    {
        var api = Factory.ApiClient("anna@strivo.se");

        var shipped = await (await api.PostAsJsonAsync($"/projects/{(await CreateProjectAsync(api)).Id}/ship", new ShipProjectRequest { ShippedOn = new DateOnly(2021, 9, 1), Outcome = "launched" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(ProjectStatus.Shipped, shipped!.Status);
        Assert.Equal(new DateOnly(2021, 9, 1), shipped.End);
        Assert.Equal("launched", shipped.Outcome);

        var shelved = await (await api.PostAsJsonAsync($"/projects/{(await CreateProjectAsync(api)).Id}/shelve", new ShelveProjectRequest { ShelvedOn = new DateOnly(2024, 7, 8), Reason = "on hold" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(ProjectStatus.Shelved, shelved!.Status);
        Assert.Equal(new DateOnly(2024, 7, 8), shelved.End);
        Assert.Equal("on hold", shelved.Outcome);

        var archived = await (await api.PostAsync($"/projects/{(await CreateProjectAsync(api)).Id}/archive", null)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(ProjectStatus.Archived, archived!.Status);
    }

    [Fact]
    public async Task Reopen_returns_a_shipped_project_to_active()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        (await api.PostAsJsonAsync($"/projects/{project.Id}/ship", new ShipProjectRequest { ShippedOn = new DateOnly(2021, 9, 1), Outcome = "launched" }, TestJson.Options)).EnsureSuccessStatusCode();

        var reopened = await (await api.PostAsync($"/projects/{project.Id}/reopen", null)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(ProjectStatus.Active, reopened!.Status);
        Assert.Null(reopened.End);
        Assert.Null(reopened.Outcome);
    }

    [Fact]
    public async Task Engagement_attach_and_detach()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);
        var project = await CreateProjectAsync(api);

        var attached = await (await api.PutAsJsonAsync($"/projects/{project.Id}/engagement", new AttachEngagementRequest { EngagementId = eng.Id }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(eng.Id, attached!.EngagementId);

        var detached = await (await api.DeleteAsync($"/projects/{project.Id}/engagement")).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Null(detached!.EngagementId);
    }

    [Fact]
    public async Task Skill_attach_and_detach()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);

        var attached = await (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Core, Hours = 80 }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        var link = Assert.Single(attached!.Skills);
        Assert.Equal((skill.Id, Intensity.Core, 80), (link.SkillId, link.Intensity, link.Hours));
        var detached = await (await api.DeleteAsync($"/projects/{project.Id}/skills/{skill.Id}")).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Empty(detached!.Skills);
    }

    [Fact]
    public async Task Attaching_a_linked_skill_again_revises_the_link()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);
        (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Touched, Hours = 5 }, TestJson.Options)).EnsureSuccessStatusCode();

        var revised = await (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);

        var link = Assert.Single(revised!.Skills);
        Assert.Equal((Intensity.Regular, (int?)null), (link.Intensity, link.Hours));
    }

    [Fact]
    public async Task Link_hours_must_be_positive_and_within_the_project_hours()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);
        (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Hours = 100 }, TestJson.Options)).EnsureSuccessStatusCode();

        foreach (var hours in new[] { 0, -3, 101 })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Core, Hours = hours }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Core, Hours = 100 }, TestJson.Options)).StatusCode);
    }

    [Fact]
    public async Task Project_hours_cannot_drop_below_a_link_and_zero_clears_them()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);
        (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Hours = 100 }, TestJson.Options)).EnsureSuccessStatusCode();
        (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Core, Hours = 60 }, TestJson.Options)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Hours = 59 }, TestJson.Options)).StatusCode);
        Assert.Equal(100, (await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Hours);

        var cleared = await (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Hours = 0 }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Null(cleared!.Hours);
    }

    [Fact]
    public async Task Attaching_a_skill_that_is_not_yours_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var othersSkill = await RegisterSkillAsync(Factory.ApiClient("bob@strivo.se"));

        foreach (var skillId in new[] { Guid.NewGuid(), othersSkill.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skillId}", new ProjectSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).StatusCode);
        Assert.Empty((await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Skills);
    }

    [Fact]
    public async Task List_filtered_by_engagement()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);
        var underEng = await CreateProjectAsync(api, "Under", eng.Id);
        await CreateProjectAsync(api, "Standalone");

        var filtered = await api.GetFromJsonAsync<List<ProjectDto>>($"/projects?engagementId={eng.Id}", TestJson.Options);
        Assert.Single(filtered!);
        Assert.Equal(underEng.Id, filtered![0].Id);
    }

    [Fact]
    public async Task Reverse_lookups_return_linked_artifacts_and_media()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);

        var artifact = await RegisterArtifactAsync(api);
        (await api.PutAsync($"/artifacts/{artifact.Id}/projects/{project.Id}", null)).EnsureSuccessStatusCode();

        var media = await RegisterMediaAsync(api);
        (await api.PutAsJsonAsync($"/media/{media.Id}/projects/{project.Id}", new MediaProjectRoleRequest { Role = MediaRole.Hero }, TestJson.Options)).EnsureSuccessStatusCode();

        var artifacts = await api.GetFromJsonAsync<List<ArtifactDto>>($"/projects/{project.Id}/artifacts", TestJson.Options);
        Assert.Contains(artifacts!, a => a.Id == artifact.Id);

        var mediaList = await api.GetFromJsonAsync<List<MediaDto>>($"/projects/{project.Id}/media", TestJson.Options);
        Assert.Contains(mediaList!, m => m.Id == media.Id);
    }

    [Fact]
    public async Task Operations_on_a_missing_project_are_404()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/projects/{missing}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PatchAsJsonAsync($"/projects/{missing}", new UpdateProjectRequest { Title = "x", Description = null, Url = null }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PostAsync($"/projects/{missing}/archive", null)).StatusCode);
    }

    [Fact]
    public async Task Patch_corrects_start_and_kind_and_the_experience_timeline()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);

        var resp = await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Start = new DateOnly(2020, 8, 10), Kind = ProjectKind.Personal }, TestJson.Options);
        resp.EnsureSuccessStatusCode();

        var updated = await resp.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(new DateOnly(2020, 8, 10), updated!.Start);
        Assert.Equal(ProjectKind.Personal, updated.Kind);
        Assert.Equal("desc", updated.Description);
        var experience = await api.GetFromJsonAsync<List<ExperienceItemDto>>("/experience", TestJson.Options);
        Assert.Equal(new DateOnly(2020, 8, 10), experience!.Single(x => x.Id == project.Id).OccurredOn);
    }

    [Fact]
    public async Task Experience_timeline_follows_rename_and_shelve_date()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api, "Old title");

        (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Title = "New title" }, TestJson.Options)).EnsureSuccessStatusCode();
        (await api.PostAsJsonAsync($"/projects/{project.Id}/shelve", new ShelveProjectRequest { ShelvedOn = new DateOnly(2024, 7, 8), Reason = null }, TestJson.Options)).EnsureSuccessStatusCode();

        var row = (await api.GetFromJsonAsync<List<ExperienceItemDto>>("/experience", TestJson.Options))!.Single(x => x.Id == project.Id);
        Assert.Equal("New title", row.Title);
        Assert.Equal(new DateOnly(2024, 7, 8), row.EndDate);
    }

    [Fact]
    public async Task Prominence_starts_standard_and_put_round_trips()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        Assert.Equal(Prominence.Standard, project.Prominence);

        var resp = await api.PutAsJsonAsync($"/projects/{project.Id}/prominence", new SetProminenceRequest { Prominence = Prominence.Featured }, TestJson.Options);
        resp.EnsureSuccessStatusCode();

        Assert.Equal(Prominence.Featured, (await resp.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options))!.Prominence);
        Assert.Contains("\"prominence\":\"Featured\"", await api.GetStringAsync($"/projects/{project.Id}"));
        Assert.Equal(Prominence.Featured, (await api.GetFromJsonAsync<List<ProjectDto>>("/projects", TestJson.Options))!.Single().Prominence);
    }

    [Fact]
    public async Task Prominence_of_another_users_project_is_404()
    {
        var anna = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(anna);

        var resp = await Factory.ApiClient("bob@strivo.se").PutAsJsonAsync($"/projects/{project.Id}/prominence", new SetProminenceRequest { Prominence = Prominence.Featured }, TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal(Prominence.Standard, (await anna.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Prominence);
    }

    [Fact]
    public async Task Milestones_are_recorded_revised_and_removed_in_date_order()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var media = await RegisterMediaAsync(api);
        (await api.PutAsJsonAsync($"/media/{media.Id}/projects/{project.Id}", new MediaProjectRoleRequest { Role = MediaRole.Gallery }, TestJson.Options)).EnsureSuccessStatusCode();

        await api.PostAsJsonAsync($"/projects/{project.Id}/milestones", new ProjectMilestoneRequest { On = new DateOnly(2021, 8, 1), Title = " Launch ", Note = " ", MediaId = media.Id }, TestJson.Options);
        var recorded = await (await api.PostAsJsonAsync($"/projects/{project.Id}/milestones", new ProjectMilestoneRequest { On = new DateOnly(2021, 3, 1), Title = "Prototype" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);

        Assert.Equal(["Prototype", "Launch"], recorded!.Milestones.Select(m => m.Title));
        var launch = recorded.Milestones.Last();
        Assert.Equal((null, media.Id), (launch.Note, launch.MediaId));

        var prototype = recorded.Milestones.First();
        var revised = await (await api.PutAsJsonAsync($"/projects/{project.Id}/milestones/{prototype.Id}", new ProjectMilestoneRequest { On = new DateOnly(2021, 9, 1), Title = "Prototype demo", Note = "Shown" }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(["Launch", "Prototype demo"], revised!.Milestones.Select(m => m.Title));

        var removed = await (await api.DeleteAsync($"/projects/{project.Id}/milestones/{launch.Id}")).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);
        Assert.Equal(["Prototype demo"], removed!.Milestones.Select(m => m.Title));
    }

    [Fact]
    public async Task Milestone_rules_reject_a_blank_title_a_date_before_the_start_and_media_not_linked_to_the_project()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var unlinked = await RegisterMediaAsync(api);
        var url = $"/projects/{project.Id}/milestones";

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync(url, new ProjectMilestoneRequest { On = new DateOnly(2021, 3, 1), Title = " " }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync(url, new ProjectMilestoneRequest { On = new DateOnly(2020, 12, 31), Title = "Early" }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync(url, new ProjectMilestoneRequest { On = new DateOnly(2021, 3, 1), Title = "Photo", MediaId = unlinked.Id }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PutAsJsonAsync($"{url}/{Guid.NewGuid()}", new ProjectMilestoneRequest { On = new DateOnly(2021, 3, 1), Title = "Ghost" }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.DeleteAsync($"{url}/{Guid.NewGuid()}")).StatusCode);
        Assert.Empty((await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Milestones);
    }

    [Fact]
    public async Task Milestones_of_another_owners_project_are_not_found()
    {
        var project = await CreateProjectAsync(Factory.ApiClient("anna@strivo.se"));
        var other = Factory.ApiClient("bob@x.test");

        var resp = await other.PostAsJsonAsync($"/projects/{project.Id}/milestones", new ProjectMilestoneRequest { On = new DateOnly(2021, 3, 1), Title = "Mine now" }, TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Role_team_audience_and_impact_are_set_replaced_and_cleared()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);

        var set = await (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest
        {
            Role = ProjectRole.Lead,
            TeamSize = 4,
            Audience = ProjectAudience.Customers,
            Impact = [new ImpactFigureRequest { Label = " Revenue ", Value = "1.89 MSEK" }, new ImpactFigureRequest { Label = "Orders", Value = "40 per week" }],
        }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);

        Assert.Equal((ProjectRole.Lead, 4, ProjectAudience.Customers), (set!.Role, set.TeamSize, set.Audience));
        Assert.Equal([("Revenue", "1.89 MSEK"), ("Orders", "40 per week")], set.Impact.Select(i => (i.Label, i.Value)));

        var cleared = await (await api.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { TeamSize = 0, Impact = [] }, TestJson.Options)).Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options);

        Assert.Null(cleared!.TeamSize);
        Assert.Empty(cleared.Impact);
        Assert.Equal((ProjectRole.Lead, ProjectAudience.Customers), (cleared.Role, cleared.Audience));
    }

    [Fact]
    public async Task Impact_figures_need_a_label_and_a_value_and_team_size_cannot_be_negative()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var url = $"/projects/{project.Id}";

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PatchAsJsonAsync(url, new UpdateProjectRequest { Impact = [new ImpactFigureRequest { Label = " ", Value = "5" }] }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PatchAsJsonAsync(url, new UpdateProjectRequest { Impact = [new ImpactFigureRequest { Label = "Users", Value = "" }] }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PatchAsJsonAsync(url, new UpdateProjectRequest { TeamSize = -1 }, TestJson.Options)).StatusCode);
    }
}
