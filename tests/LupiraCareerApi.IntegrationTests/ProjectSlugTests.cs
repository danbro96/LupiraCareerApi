using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class ProjectSlugTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Slug_is_derived_from_the_title_and_made_unique_per_owner()
    {
        var api = Factory.ApiClient("anna@strivo.se");

        var first = await CreateProjectAsync(api, "Test Bench Automation");
        var second = await CreateProjectAsync(api, "Test Bench Automation");
        var otherOwner = await CreateProjectAsync(Factory.ApiClient("bob@strivo.se"), "Test Bench Automation");

        Assert.Equal("test-bench-automation", first.Slug);
        Assert.Equal("test-bench-automation-2", second.Slug);
        Assert.Equal("test-bench-automation", otherOwner.Slug);
    }

    [Fact]
    public async Task Explicit_slug_is_validated_and_must_be_free()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var created = await CreateAsync(api, "rapadd");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal("rapadd", (await created.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options))!.Slug);

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(api, "rapadd")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(api, "Not A Slug")).StatusCode);
    }

    [Fact]
    public async Task Patch_changes_the_slug_and_a_rename_keeps_it()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api, "Rebuild");
        var other = await CreateProjectAsync(api, "Other");

        var renamed = await PatchAsync(api, project.Id, new UpdateProjectRequest { Title = "Rebuild v2" });
        Assert.Equal("rebuild", (await renamed.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options))!.Slug);

        var reslugged = await PatchAsync(api, project.Id, new UpdateProjectRequest { Slug = "platform-rebuild" });
        Assert.Equal("platform-rebuild", (await reslugged.Content.ReadFromJsonAsync<ProjectDto>(TestJson.Options))!.Slug);

        Assert.Equal(HttpStatusCode.OK, (await PatchAsync(api, project.Id, new UpdateProjectRequest { Slug = "platform-rebuild" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PatchAsync(api, other.Id, new UpdateProjectRequest { Slug = "platform-rebuild" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PatchAsync(api, other.Id, new UpdateProjectRequest { Slug = "-bad" })).StatusCode);
    }

    [Fact]
    public async Task Public_lookup_by_slug_serves_only_public_projects()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        (await owner.PutAsJsonAsync("/profile", new UpdateProfileRequest { FullName = "Anna Dev", PublicHandle = "anna", IsPublished = true }, TestJson.Options)).EnsureSuccessStatusCode();
        var project = await CreateProjectAsync(owner, "Rebuild");
        var caller = Factory.ApiClient("svc@lupira.local");

        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync("/public/anna/projects/by-slug/rebuild")).StatusCode);

        await PublishItemAsync(owner, "projects", project.Id);

        var got = await caller.GetFromJsonAsync<ProjectDto>("/public/anna/projects/by-slug/rebuild", TestJson.Options);
        Assert.Equal(project.Id, got!.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await caller.GetAsync("/public/anna/projects/by-slug/missing")).StatusCode);
    }

    private static Task<HttpResponseMessage> CreateAsync(HttpClient api, string slug) =>
        api.PostAsJsonAsync("/projects", new CreateProjectRequest { Kind = ProjectKind.Professional, Title = "RapAdd MFG", Slug = slug }, TestJson.Options);

    private static Task<HttpResponseMessage> PatchAsync(HttpClient api, Guid id, UpdateProjectRequest body) =>
        api.PatchAsJsonAsync($"/projects/{id}", body, TestJson.Options);
}
