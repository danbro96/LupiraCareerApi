using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Artifacts;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class ArtifactsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Register_with_blank_url_or_title_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync("/artifacts", new RegisterArtifactRequest { Kind = ArtifactKind.Repo, Url = "  ", Title = "Title", Description = null, ProducedOn = null }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync("/artifacts", new RegisterArtifactRequest { Kind = ArtifactKind.Repo, Url = "https://x", Title = "  ", Description = null, ProducedOn = null }, TestJson.Options)).StatusCode);
    }

    [Fact]
    public async Task Register_get_list_and_patch()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var artifact = await RegisterArtifactAsync(api, "https://github.com/x/y", "Repo");

        var got = await api.GetFromJsonAsync<ArtifactDto>($"/artifacts/{artifact.Id}", TestJson.Options);
        Assert.Equal("Repo", got!.Title);

        var list = await api.GetFromJsonAsync<List<ArtifactDto>>("/artifacts", TestJson.Options);
        Assert.Contains(list!, a => a.Id == artifact.Id);

        var resp = await api.PatchAsJsonAsync($"/artifacts/{artifact.Id}", new UpdateArtifactRequest { Url = "https://github.com/x/z", Title = "Renamed", Description = "desc" }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var updated = await resp.Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.Equal("Renamed", updated!.Title);
        Assert.Equal("https://github.com/x/z", updated.Url);
        Assert.Equal("desc", updated.Description);
    }

    [Fact]
    public async Task Link_and_unlink_a_project()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);
        var artifact = await RegisterArtifactAsync(api);

        var linked = await (await api.PutAsync($"/artifacts/{artifact.Id}/projects/{project.Id}", null)).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.Contains(project.Id, linked!.LinkedProjectIds);

        var unlinked = await (await api.DeleteAsync($"/artifacts/{artifact.Id}/projects/{project.Id}")).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.DoesNotContain(project.Id, unlinked!.LinkedProjectIds);
    }

    [Fact]
    public async Task Link_and_unlink_a_skill_with_role()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api);
        var artifact = await RegisterArtifactAsync(api);

        var linked = await (await api.PutAsJsonAsync($"/artifacts/{artifact.Id}/skills/{skill.Id}", new ArtifactSkillRoleRequest { Role = ArtifactRole.Output }, TestJson.Options)).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.Contains(linked!.LinkedSkills, l => l.SkillId == skill.Id && l.Role == ArtifactRole.Output);

        var unlinked = await (await api.DeleteAsync($"/artifacts/{artifact.Id}/skills/{skill.Id}")).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.DoesNotContain(unlinked!.LinkedSkills, l => l.SkillId == skill.Id);
    }

    [Fact]
    public async Task Linking_a_skill_that_is_not_yours_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var artifact = await RegisterArtifactAsync(api);
        var othersSkill = await RegisterSkillAsync(Factory.ApiClient("bob@strivo.se"));

        foreach (var skillId in new[] { Guid.NewGuid(), othersSkill.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/artifacts/{artifact.Id}/skills/{skillId}", new ArtifactSkillRoleRequest { Role = ArtifactRole.Output }, TestJson.Options)).StatusCode);
        Assert.Empty((await api.GetFromJsonAsync<ArtifactDto>($"/artifacts/{artifact.Id}", TestJson.Options))!.LinkedSkills);
    }

    [Fact]
    public async Task Linking_a_project_or_engagement_that_is_not_yours_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var bob = Factory.ApiClient("bob@strivo.se");
        var artifact = await RegisterArtifactAsync(api);
        var othersProject = await CreateProjectAsync(bob);
        var othersEngagement = await CreateEngagementAsync(bob, (await CreateOrganizationAsync(bob)).Id);

        foreach (var projectId in new[] { Guid.NewGuid(), othersProject.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsync($"/artifacts/{artifact.Id}/projects/{projectId}", null)).StatusCode);
        foreach (var engagementId in new[] { Guid.NewGuid(), othersEngagement.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsync($"/artifacts/{artifact.Id}/engagements/{engagementId}", null)).StatusCode);

        var got = await api.GetFromJsonAsync<ArtifactDto>($"/artifacts/{artifact.Id}", TestJson.Options);
        Assert.Empty(got!.LinkedProjectIds);
        Assert.Empty(got.LinkedEngagementIds);
    }

    [Fact]
    public async Task Link_and_unlink_an_engagement()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);
        var artifact = await RegisterArtifactAsync(api);

        var linked = await (await api.PutAsync($"/artifacts/{artifact.Id}/engagements/{eng.Id}", null)).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.Contains(eng.Id, linked!.LinkedEngagementIds);

        var unlinked = await (await api.DeleteAsync($"/artifacts/{artifact.Id}/engagements/{eng.Id}")).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.DoesNotContain(eng.Id, unlinked!.LinkedEngagementIds);
    }

    [Fact]
    public async Task Delete_archives_the_artifact()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var artifact = await RegisterArtifactAsync(api);
        var archived = await (await api.DeleteAsync($"/artifacts/{artifact.Id}")).Content.ReadFromJsonAsync<ArtifactDto>(TestJson.Options);
        Assert.True(archived!.Archived);
        var got = await api.GetFromJsonAsync<ArtifactDto>($"/artifacts/{artifact.Id}", TestJson.Options);
        Assert.True(got!.Archived);
    }

    [Fact]
    public async Task Operations_on_a_missing_artifact_are_404()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/artifacts/{missing}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PutAsync($"/artifacts/{missing}/projects/{Guid.NewGuid()}", null)).StatusCode);
    }
}
