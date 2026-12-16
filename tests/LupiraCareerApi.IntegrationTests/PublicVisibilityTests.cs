using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Artifacts;
using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

/// <summary>Per-item visibility: engagements, projects, skills, media and artifacts are private until published, and the
/// public surface never reveals a private item, directly or through a link.</summary>
public class PublicVisibilityTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string Owner = "anna@strivo.se";

    [Fact]
    public async Task Items_are_private_until_published()
    {
        var owner = await PublishedOwnerAsync();
        var eng = await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id);
        var project = await CreateProjectAsync(owner);
        var media = await RegisterMediaAsync(owner);
        var artifact = await RegisterArtifactAsync(owner);
        var skill = await RegisterSkillAsync(owner);
        var caller = Factory.ApiClient("svc@lupira.local");

        var before = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);
        Assert.Empty(before!.Engagements);
        Assert.Empty(before.Projects);
        Assert.Empty(before.Experience);
        Assert.Empty(before.Media);
        Assert.Empty(before.Artifacts);
        Assert.Empty(before.Skills);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/engagements/{eng.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/projects/{project.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/media/{media.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/artifacts/{artifact.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/skills/{skill.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/skills/{skill.Id}/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/skills/{skill.Id}/maturity")).StatusCode);

        await PublishItemAsync(owner, "engagements", eng.Id);
        await PublishItemAsync(owner, "projects", project.Id);
        await PublishItemAsync(owner, "media", media.Id);
        await PublishItemAsync(owner, "artifacts", artifact.Id);
        await PublishItemAsync(owner, "skills", skill.Id);

        var after = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);
        Assert.Equal([eng.Id], after!.Engagements.Select(e => e.Id));
        Assert.Equal([project.Id], after.Projects.Select(p => p.Id));
        Assert.Equal(new[] { eng.Id, project.Id }.Order(), after.Experience.Select(x => x.Id).Order());
        Assert.Equal([media.Id], after.Media.Select(m => m.Id));
        Assert.Equal([artifact.Id], after.Artifacts.Select(a => a.Id));
        Assert.Equal([skill.Id], after.Skills.Select(k => k.Id));
        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync($"/public/anna/engagements/{eng.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync($"/public/anna/media/{media.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync($"/public/anna/artifacts/{artifact.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync($"/public/anna/skills/{skill.Id}")).StatusCode);
    }

    [Fact]
    public async Task Skill_publish_and_unpublish_are_reflected_on_the_owner_surface_and_publicly()
    {
        var owner = await PublishedOwnerAsync();
        var skill = await RegisterSkillAsync(owner);
        Assert.False(skill.IsPublished);

        var published = await PublishItemAsync(owner, "skills", skill.Id);
        Assert.True((await published.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.IsPublished);

        var unpublished = await owner.PostAsync($"/skills/{skill.Id}/unpublish", null);
        unpublished.EnsureSuccessStatusCode();
        Assert.False((await unpublished.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.IsPublished);

        var caller = Factory.ApiClient("svc@lupira.local");
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/skills/{skill.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Factory.ApiClient("bob@strivo.se").PostAsync($"/skills/{skill.Id}/publish", null)).StatusCode);
    }

    [Fact]
    public async Task Publish_and_unpublish_are_reflected_on_the_owner_surface_and_publicly()
    {
        var owner = await PublishedOwnerAsync();
        var project = await CreateProjectAsync(owner);
        Assert.False(project.IsPublished);

        var published = await PublishItemAsync(owner, "projects", project.Id);
        Assert.True((await published.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options))!.IsPublished);

        var unpublished = await owner.PostAsync($"/projects/{project.Id}/unpublish", null);
        unpublished.EnsureSuccessStatusCode();
        Assert.False((await unpublished.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options))!.IsPublished);

        var caller = Factory.ApiClient("svc@lupira.local");
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/projects/{project.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_project_under_a_private_engagement_stays_hidden()
    {
        var owner = await PublishedOwnerAsync();
        var eng = await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id);
        var project = await CreateProjectAsync(owner, engagementId: eng.Id);
        await PublishItemAsync(owner, "projects", project.Id);
        var caller = Factory.ApiClient("svc@lupira.local");

        Assert.Empty((await caller.GetFromJsonAsync<List<ProjectDto>>("/public/anna/projects", TestJson.Options))!);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/projects/{project.Id}")).StatusCode);
        Assert.Empty((await caller.GetFromJsonAsync<List<ExperienceItemDto>>("/public/anna/experience", TestJson.Options))!);

        await PublishItemAsync(owner, "engagements", eng.Id);

        Assert.Equal([project.Id], (await caller.GetFromJsonAsync<List<ProjectDto>>("/public/anna/projects", TestJson.Options))!.Select(p => p.Id));
    }

    [Fact]
    public async Task Links_to_private_items_are_stripped()
    {
        var owner = await PublishedOwnerAsync();
        var eng = await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id);
        var shown = await CreateProjectAsync(owner, "Shown");
        var hidden = await CreateProjectAsync(owner, "Hidden");
        await PublishItemAsync(owner, "projects", shown.Id);

        var media = await RegisterMediaAsync(owner);
        foreach (var p in new[] { shown, hidden })
            (await owner.PutAsJsonAsync($"/media/{media.Id}/projects/{p.Id}", new MediaProjectRoleRequest { Role = MediaRole.Gallery }, TestJson.Options)).EnsureSuccessStatusCode();
        await PublishItemAsync(owner, "media", media.Id);

        var artifact = await RegisterArtifactAsync(owner);
        (await owner.PutAsync($"/artifacts/{artifact.Id}/projects/{shown.Id}", null)).EnsureSuccessStatusCode();
        (await owner.PutAsync($"/artifacts/{artifact.Id}/projects/{hidden.Id}", null)).EnsureSuccessStatusCode();
        (await owner.PutAsync($"/artifacts/{artifact.Id}/engagements/{eng.Id}", null)).EnsureSuccessStatusCode();
        await PublishItemAsync(owner, "artifacts", artifact.Id);

        var caller = Factory.ApiClient("svc@lupira.local");
        var portfolio = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);
        Assert.Equal([shown.Id], portfolio!.Media.Single().LinkedProjects.Select(l => l.ProjectId));
        Assert.Equal([shown.Id], portfolio.Artifacts.Single().LinkedProjectIds);
        Assert.Empty(portfolio.Artifacts.Single().LinkedEngagementIds);

        var mediaDetail = await caller.GetFromJsonAsync<MediaDto>($"/public/anna/media/{media.Id}", TestJson.Options);
        Assert.Equal([shown.Id], mediaDetail!.LinkedProjects.Select(l => l.ProjectId));
        var artifactDetail = await caller.GetFromJsonAsync<ArtifactDto>($"/public/anna/artifacts/{artifact.Id}", TestJson.Options);
        Assert.Empty(artifactDetail!.LinkedEngagementIds);
    }

    [Fact]
    public async Task Links_to_private_skills_are_stripped()
    {
        var owner = await PublishedOwnerAsync();
        var parent = await RegisterSkillAsync(owner, "Backend");
        var shown = await RegisterSkillAsync(owner, "C#");
        var hidden = await RegisterSkillAsync(owner, "Cobol");
        (await owner.PatchAsJsonAsync($"/skills/{shown.Id}", new UpdateSkillRequest { ParentSkillId = parent.Id }, TestJson.Options)).EnsureSuccessStatusCode();
        await PublishItemAsync(owner, "skills", shown.Id);

        var eng = await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id);
        var project = await CreateProjectAsync(owner, engagementId: eng.Id);
        var media = await RegisterMediaAsync(owner);
        var artifact = await RegisterArtifactAsync(owner);
        foreach (var skill in new[] { shown, hidden })
        {
            (await owner.PutAsJsonAsync($"/engagements/{eng.Id}/skills/{skill.Id}", new EngagementSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).EnsureSuccessStatusCode();
            (await owner.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).EnsureSuccessStatusCode();
            (await owner.PutAsync($"/media/{media.Id}/skills/{skill.Id}", null)).EnsureSuccessStatusCode();
            (await owner.PutAsJsonAsync($"/artifacts/{artifact.Id}/skills/{skill.Id}", new ArtifactSkillRoleRequest { Role = ArtifactRole.Evidence }, TestJson.Options)).EnsureSuccessStatusCode();
        }
        await PublishItemAsync(owner, "engagements", eng.Id);
        await PublishItemAsync(owner, "projects", project.Id);
        await PublishItemAsync(owner, "media", media.Id);
        await PublishItemAsync(owner, "artifacts", artifact.Id);
        var caller = Factory.ApiClient("svc@lupira.local");

        var portfolio = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);
        Assert.Equal([shown.Id], portfolio!.Skills.Select(k => k.Id));
        Assert.Null(portfolio.Skills.Single().ParentSkillId);
        Assert.Equal([shown.Id], portfolio.Engagements.Single().Skills.Select(l => l.SkillId));
        Assert.Equal([shown.Id], portfolio.Projects.Single().Skills.Select(l => l.SkillId));
        Assert.All(portfolio.Experience, x => Assert.Equal([shown.Id], x.SkillIds));
        Assert.Equal([shown.Id], portfolio.Media.Single().LinkedSkillIds);
        Assert.Equal([shown.Id], portfolio.Artifacts.Single().LinkedSkills.Select(l => l.SkillId));

        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<List<EngagementDto>>("/public/anna/engagements", TestJson.Options))!.Single().Skills.Select(l => l.SkillId));
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<EngagementDto>($"/public/anna/engagements/{eng.Id}", TestJson.Options))!.Skills.Select(l => l.SkillId));
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<List<ProjectDto>>("/public/anna/projects", TestJson.Options))!.Single().Skills.Select(l => l.SkillId));
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<ProjectDto>($"/public/anna/projects/{project.Id}", TestJson.Options))!.Skills.Select(l => l.SkillId));
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<ProjectDto>($"/public/anna/projects/by-slug/{project.Slug}", TestJson.Options))!.Skills.Select(l => l.SkillId));
        Assert.All((await caller.GetFromJsonAsync<List<ExperienceItemDto>>("/public/anna/experience", TestJson.Options))!, x => Assert.Equal([shown.Id], x.SkillIds));
        Assert.Null((await caller.GetFromJsonAsync<List<SkillDto>>("/public/anna/skills", TestJson.Options))!.Single().ParentSkillId);
        Assert.Null((await caller.GetFromJsonAsync<SkillDto>($"/public/anna/skills/{shown.Id}", TestJson.Options))!.ParentSkillId);
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<List<MediaDto>>("/public/anna/media", TestJson.Options))!.Single().LinkedSkillIds);
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<MediaDto>($"/public/anna/media/{media.Id}", TestJson.Options))!.LinkedSkillIds);
        Assert.Equal([shown.Id], (await caller.GetFromJsonAsync<ArtifactDto>($"/public/anna/artifacts/{artifact.Id}", TestJson.Options))!.LinkedSkills.Select(l => l.SkillId));

        Assert.Equal(2, (await owner.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Skills.Count);
        Assert.Equal(parent.Id, (await owner.GetFromJsonAsync<SkillDto>($"/skills/{shown.Id}", TestJson.Options))!.ParentSkillId);
    }

    [Fact]
    public async Task Skill_timeline_omits_occasions_in_private_items()
    {
        var owner = await PublishedOwnerAsync();
        var skill = await RegisterSkillAsync(owner, "Kafka");
        await PublishItemAsync(owner, "skills", skill.Id);
        var hidden = await CreateProjectAsync(owner, "Hidden");
        await DeepenAsync(owner, skill.Id, SkillEdgeContext.InProject(hidden.Id), Maturity.Working, Maturity.Fluent, new DateOnly(2021, 1, 1));
        await DeepenAsync(owner, skill.Id, SkillEdgeContext.External("self-study"), Maturity.Fluent, Maturity.Expert, new DateOnly(2022, 1, 1));
        var caller = Factory.ApiClient("svc@lupira.local");

        var timeline = await caller.GetFromJsonAsync<SkillTimelineDto>($"/public/anna/skills/{skill.Id}/timeline", TestJson.Options);
        Assert.Equal([SkillContextKind.External], timeline!.Entries.Select(e => e.ContextKind));

        await PublishItemAsync(owner, "projects", hidden.Id);

        timeline = await caller.GetFromJsonAsync<SkillTimelineDto>($"/public/anna/skills/{skill.Id}/timeline", TestJson.Options);
        Assert.Equal(2, timeline!.Entries.Count);
    }

    [Fact]
    public async Task Only_the_owner_can_publish()
    {
        var owner = await PublishedOwnerAsync();
        var project = await CreateProjectAsync(owner);

        var resp = await Factory.ApiClient("bob@strivo.se").PostAsync($"/projects/{project.Id}/publish", null);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Set_published_tool_publishes_and_unpublishes_each_kind()
    {
        var owner = await PublishedOwnerAsync();
        var ids = new Dictionary<string, Guid>
        {
            ["Engagement"] = (await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id)).Id,
            ["Project"] = (await CreateProjectAsync(owner)).Id,
            ["Media"] = (await RegisterMediaAsync(owner)).Id,
            ["Artifact"] = (await RegisterArtifactAsync(owner)).Id,
            ["Skill"] = (await RegisterSkillAsync(owner)).Id,
        };
        await using var mcp = await ConnectMcpAsync(Owner);

        foreach (var (kind, id) in ids)
        {
            var result = await mcp.CallToolAsync("set_published", new Dictionary<string, object?> { ["kind"] = kind, ["id"] = id, ["published"] = true });
            Assert.NotEqual(true, result.IsError);
        }

        var portfolio = await Factory.ApiClient("svc@lupira.local").GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);
        Assert.Single(portfolio!.Engagements);
        Assert.Single(portfolio.Projects);
        Assert.Single(portfolio.Media);
        Assert.Single(portfolio.Artifacts);
        Assert.Single(portfolio.Skills);

        var unpublish = await mcp.CallToolAsync("set_published", new Dictionary<string, object?> { ["kind"] = "Project", ["id"] = ids["Project"], ["published"] = false });
        Assert.NotEqual(true, unpublish.IsError);
        var project = await owner.GetFromJsonAsync<ProjectDto>($"/projects/{ids["Project"]}", TestJson.Options);
        Assert.False(project!.IsPublished);
    }

    private async Task<HttpClient> PublishedOwnerAsync()
    {
        var owner = Factory.ApiClient(Owner);
        (await owner.PutAsJsonAsync("/profile", new UpdateProfileRequest { FullName = "Anna Dev", PublicHandle = "anna", IsPublished = true }, TestJson.Options)).EnsureSuccessStatusCode();
        return owner;
    }

    private static async Task DeepenAsync(HttpClient api, Guid skillId, SkillEdgeContext context, Maturity from, Maturity to, DateOnly on)
    {
        var req = new DeepenSkillRequest { OccurredOn = on, FromMaturity = from, ToMaturity = to, Note = null, Context = context, Evidence = null, Location = null };
        (await api.PostAsJsonAsync($"/skills/{skillId}/deepenings", req, TestJson.Options)).EnsureSuccessStatusCode();
    }
}
