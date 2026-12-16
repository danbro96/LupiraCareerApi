using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Data;
using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using Marten;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class ProjectionRebuildTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Rebuild_restores_project_and_engagement_snapshots_from_events()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var project = await CreateProjectAsync(api);
        (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Core, Hours = 12 }, TestJson.Options)).EnsureSuccessStatusCode();
        (await api.PutAsJsonAsync($"/engagements/{eng.Id}/skills/{skill.Id}", new EngagementSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).EnsureSuccessStatusCode();
        await Store.Advanced.Clean.DeleteDocumentsByTypeAsync(typeof(Project));
        await Store.Advanced.Clean.DeleteDocumentsByTypeAsync(typeof(Engagement));
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/projects/{project.Id}")).StatusCode);

        await ProjectionRebuild.RunAsync(Store);

        var link = Assert.Single((await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Skills);
        Assert.Equal((skill.Id, Intensity.Core, 12), (link.SkillId, link.Intensity, link.Hours));
        Assert.Equal(Intensity.Regular, Assert.Single((await api.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options))!.Skills).Intensity);
    }

    [Fact]
    public async Task Rebuild_reads_stored_attach_events_without_intensity_as_touched()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var project = await CreateProjectAsync(api);
        (await api.PutAsJsonAsync($"/projects/{project.Id}/skills/{skill.Id}", new ProjectSkillLinkRequest { Intensity = Intensity.Core }, TestJson.Options)).EnsureSuccessStatusCode();
        (await api.PutAsJsonAsync($"/engagements/{eng.Id}/skills/{skill.Id}", new EngagementSkillLinkRequest { Intensity = Intensity.Core }, TestJson.Options)).EnsureSuccessStatusCode();
        await using (var conn = Store.Storage.Database.CreateConnection())
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"update {Store.Options.DatabaseSchemaName}.mt_events set data = data - 'Intensity' where type in ('project_skill_attached', 'engagement_skill_attached')";
            await cmd.ExecuteNonQueryAsync();
        }

        await ProjectionRebuild.RunAsync(Store);

        Assert.Equal(Intensity.Touched, Assert.Single((await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Skills).Intensity);
        Assert.Equal(Intensity.Touched, Assert.Single((await api.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options))!.Skills).Intensity);
    }
}
