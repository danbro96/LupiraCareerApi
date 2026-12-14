using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpPortfolioToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Set_prominence_sets_an_engagement_project_or_skill()
    {
        var api = Factory.ApiClient(User);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);
        await using var mcp = await ConnectMcpAsync(User);

        foreach (var (kind, id, prominence) in new[] { ("Engagement", eng.Id, "Unlisted"), ("Project", project.Id, "Featured"), ("Skill", skill.Id, "Featured") })
        {
            var result = await mcp.CallToolAsync("set_prominence", new Dictionary<string, object?> { ["kind"] = kind, ["id"] = id, ["prominence"] = prominence });
            Assert.NotEqual(true, result.IsError);
            var got = result.StructuredContent!.Value;
            Assert.Equal(kind, got.GetProperty("kind").GetString());
            Assert.Equal(id, got.GetProperty("id").GetGuid());
            Assert.Equal(prominence, got.GetProperty("prominence").GetString());
        }

        Assert.Equal(Prominence.Unlisted, (await api.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options))!.Prominence);
        Assert.Equal(Prominence.Featured, (await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Prominence);
        Assert.Equal(Prominence.Featured, (await api.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options))!.Prominence);
    }

    [Fact]
    public async Task Set_prominence_rejects_media_and_artifacts()
    {
        var api = Factory.ApiClient(User);
        var media = await RegisterMediaAsync(api);
        var artifact = await RegisterArtifactAsync(api);
        await using var mcp = await ConnectMcpAsync(User);

        foreach (var (kind, id) in new[] { ("Media", media.Id), ("Artifact", artifact.Id) })
        {
            var result = await mcp.CallToolAsync("set_prominence", new Dictionary<string, object?> { ["kind"] = kind, ["id"] = id, ["prominence"] = "Featured" });
            Assert.True(result.IsError);
            Assert.Contains("engagements, projects and skills", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        }
    }

    [Fact]
    public async Task Set_prominence_on_another_users_project_is_an_error()
    {
        var project = await CreateProjectAsync(Factory.ApiClient("bob@x.test"));
        await using var mcp = await ConnectMcpAsync(User);

        var result = await mcp.CallToolAsync("set_prominence", new Dictionary<string, object?> { ["kind"] = "Project", ["id"] = project.Id, ["prominence"] = "Featured" });

        Assert.True(result.IsError);
    }
}
