using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Profiles;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

/// <summary>The public, handle-addressed read surface: owner resolved from a published handle (not the caller),
/// goals never exposed, private, archived and retired items filtered, unpublished/unknown handles indistinguishable (404).</summary>
public class PublicPortfolioTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Published_handle_is_served_to_any_authenticated_caller()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await PublishAsync(owner, "anna");
        var org = await CreateOrganizationAsync(owner, "Strivo AB");
        await PublishItemAsync(owner, "engagements", (await CreateEngagementAsync(owner, org.Id)).Id);
        await PublishItemAsync(owner, "projects", (await CreateProjectAsync(owner, "Rebuild")).Id);
        await PublishItemAsync(owner, "skills", (await RegisterSkillAsync(owner, "C#")).Id);

        // A different principal entirely — the public surface is gated, not owner-scoped.
        var caller = Factory.ApiClient("svc@lupira.local");
        var portfolio = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);

        Assert.Equal("Anna Dev", portfolio!.Profile.FullName);
        Assert.Single(portfolio.Engagements);
        Assert.Single(portfolio.Projects);
        Assert.Single(portfolio.Skills);
        Assert.Contains(portfolio.Experience, x => x.Title == "Rebuild");

        var profile = await caller.GetFromJsonAsync<ProfileDto>("/public/anna/profile", TestJson.Options);
        Assert.Equal("Anna Dev", profile!.FullName);
    }

    [Fact]
    public async Task Project_narrative_is_served_publicly()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await PublishAsync(owner, "anna");
        var project = await CreateProjectAsync(owner);
        await PublishItemAsync(owner, "projects", project.Id);
        (await owner.PatchAsJsonAsync($"/projects/{project.Id}", new UpdateProjectRequest { Narrative = "## Approach" }, TestJson.Options)).EnsureSuccessStatusCode();

        var got = await Factory.ApiClient("svc@lupira.local").GetFromJsonAsync<ProjectDto>($"/public/anna/projects/{project.Id}", TestJson.Options);
        Assert.Equal("## Approach", got!.Narrative);
    }

    [Fact]
    public async Task Handle_is_resolved_case_insensitively()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await PublishAsync(owner, "anna");

        var resp = await Factory.ApiClient("svc@lupira.local").GetAsync("/public/ANNA");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task Unknown_handle_is_404()
    {
        var resp = await Factory.ApiClient("svc@lupira.local").GetAsync("/public/nobody");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Unpublished_handle_is_404()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await owner.PutAsJsonAsync("/profile", Profile("anna", published: false), TestJson.Options);

        var resp = await Factory.ApiClient("svc@lupira.local").GetAsync("/public/anna");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Anonymous_request_is_rejected()
    {
        var resp = await Factory.CreateClient().GetAsync("/public/anna");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Archived_projects_and_retired_skills_are_filtered_out()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await PublishAsync(owner, "anna");

        var live = await CreateProjectAsync(owner, "Live");
        var archived = await CreateProjectAsync(owner, "Old");
        await PublishItemAsync(owner, "projects", live.Id);
        await PublishItemAsync(owner, "projects", archived.Id);
        (await owner.PostAsync($"/projects/{archived.Id}/archive", null)).EnsureSuccessStatusCode();

        var liveSkill = await RegisterSkillAsync(owner, "C#");
        var retired = await RegisterSkillAsync(owner, "VB6");
        await PublishItemAsync(owner, "skills", liveSkill.Id);
        await PublishItemAsync(owner, "skills", retired.Id);
        (await owner.PostAsync($"/skills/{retired.Id}/retire", null)).EnsureSuccessStatusCode();

        var caller = Factory.ApiClient("svc@lupira.local");
        var portfolio = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);

        Assert.Equal([live.Id], portfolio!.Projects.Select(p => p.Id));
        Assert.Equal([liveSkill.Id], portfolio.Skills.Select(s => s.Id));
        Assert.DoesNotContain(portfolio.Experience, x => x.Id == archived.Id);

        // Detail routes hide the filtered items too, but still serve the live ones.
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync($"/public/anna/projects/{archived.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync($"/public/anna/projects/{live.Id}")).StatusCode);
    }

    [Fact]
    public async Task Public_reads_carry_prominence()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await PublishAsync(owner, "anna");
        var eng = await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id);
        var project = await CreateProjectAsync(owner, "Rebuild", eng.Id);
        var skill = await RegisterSkillAsync(owner);
        await PublishItemAsync(owner, "engagements", eng.Id);
        await PublishItemAsync(owner, "projects", project.Id);
        await PublishItemAsync(owner, "skills", skill.Id);
        await SetProminenceAsync(owner, "projects", project.Id, Prominence.Featured);
        await SetProminenceAsync(owner, "skills", skill.Id, Prominence.Unlisted);

        var caller = Factory.ApiClient("svc@lupira.local");
        var portfolio = await caller.GetFromJsonAsync<PublicPortfolioDto>("/public/anna", TestJson.Options);
        Assert.Equal(Prominence.Standard, Assert.Single(portfolio!.Engagements).Prominence);
        Assert.Equal(Prominence.Featured, Assert.Single(portfolio.Projects).Prominence);
        Assert.Equal(Prominence.Unlisted, Assert.Single(portfolio.Skills).Prominence);

        Assert.Equal(Prominence.Featured, Assert.Single((await caller.GetFromJsonAsync<List<ProjectDto>>("/public/anna/projects", TestJson.Options))!).Prominence);
        Assert.Contains("\"prominence\":\"Featured\"", await caller.GetStringAsync($"/public/anna/projects/{project.Id}"));
        Assert.Equal(Prominence.Unlisted, Assert.Single((await caller.GetFromJsonAsync<List<SkillDto>>("/public/anna/skills", TestJson.Options))!).Prominence);
        Assert.Equal(Prominence.Unlisted, (await caller.GetFromJsonAsync<SkillDto>($"/public/anna/skills/{skill.Id}", TestJson.Options))!.Prominence);
    }

    [Fact]
    public async Task An_unlisted_engagement_stays_public_with_its_projects()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        await PublishAsync(owner, "anna");
        var eng = await CreateEngagementAsync(owner, (await CreateOrganizationAsync(owner)).Id);
        var project = await CreateProjectAsync(owner, "Rebuild", eng.Id);
        await PublishItemAsync(owner, "engagements", eng.Id);
        await PublishItemAsync(owner, "projects", project.Id);
        await SetProminenceAsync(owner, "engagements", eng.Id, Prominence.Unlisted);

        var caller = Factory.ApiClient("svc@lupira.local");
        Assert.Equal(Prominence.Unlisted, Assert.Single((await caller.GetFromJsonAsync<List<EngagementDto>>("/public/anna/engagements", TestJson.Options))!).Prominence);
        Assert.Equal(Prominence.Unlisted, (await caller.GetFromJsonAsync<EngagementDto>($"/public/anna/engagements/{eng.Id}", TestJson.Options))!.Prominence);
        Assert.Equal(project.Id, Assert.Single((await caller.GetFromJsonAsync<List<ProjectDto>>("/public/anna/projects", TestJson.Options))!).Id);
        Assert.Equal(eng.Id, (await caller.GetFromJsonAsync<ProjectDto>($"/public/anna/projects/{project.Id}", TestJson.Options))!.EngagementId);
        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync($"/public/anna/projects/by-slug/{project.Slug}")).StatusCode);
    }

    [Fact]
    public async Task Publishing_requires_a_handle()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        var resp = await owner.PutAsJsonAsync("/profile",
            new UpdateProfileRequest { FullName = "Anna Dev", PublicHandle = null, IsPublished = true }, TestJson.Options);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task A_handle_cannot_be_taken_by_two_owners()
    {
        await PublishAsync(Factory.ApiClient("anna@strivo.se"), "shared");

        var bob = Factory.ApiClient("bob@strivo.se");
        var resp = await bob.PutAsJsonAsync("/profile", Profile("shared"), TestJson.Options);
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    private static async Task PublishAsync(HttpClient api, string handle)
    {
        var resp = await api.PutAsJsonAsync("/profile", Profile(handle), TestJson.Options);
        resp.EnsureSuccessStatusCode();
    }

    private static async Task SetProminenceAsync(HttpClient api, string collection, Guid id, Prominence prominence) =>
        (await api.PutAsJsonAsync($"/{collection}/{id}/prominence", new SetProminenceRequest { Prominence = prominence }, TestJson.Options)).EnsureSuccessStatusCode();

    private static UpdateProfileRequest Profile(string handle, bool published = true) => new()
    {
        FullName = "Anna Dev",
        Tagline = "Builder",
        PublicHandle = handle,
        IsPublished = published,
    };
}
