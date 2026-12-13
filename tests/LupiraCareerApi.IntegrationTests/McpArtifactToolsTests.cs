using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Artifacts;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpArtifactToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Register_link_list_and_unlink_an_artifact()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var skill = await RegisterSkillAsync(api);
        await using var mcp = await ConnectMcpAsync(User);

        var registered = await mcp.CallToolAsync("register_artifact", new Dictionary<string, object?>
        {
            ["request"] = new Dictionary<string, object?> { ["kind"] = "Repo", ["url"] = "https://github.com/x/site", ["title"] = "Site" },
        });
        Assert.NotEqual(true, registered.IsError);
        var artifactId = (await api.GetFromJsonAsync<List<ArtifactDto>>("/artifacts", TestJson.Options))!.Single().Id;

        foreach (var (kind, target) in new[] { ("Project", project.Id), ("Engagement", eng.Id), ("Skill", skill.Id) })
        {
            var linked = await mcp.CallToolAsync("link_artifact", new Dictionary<string, object?>
            {
                ["artifactId"] = artifactId,
                ["targetKind"] = kind,
                ["targetId"] = target,
                ["role"] = "Output",
            });
            Assert.NotEqual(true, linked.IsError);
        }

        var listed = await mcp.CallToolAsync("list_artifacts", new Dictionary<string, object?>());
        Assert.NotEqual(true, listed.IsError);

        var unlinked = await mcp.CallToolAsync("unlink_artifact", new Dictionary<string, object?>
        {
            ["artifactId"] = artifactId,
            ["targetKind"] = "Project",
            ["targetId"] = project.Id,
        });
        Assert.NotEqual(true, unlinked.IsError);

        var got = await api.GetFromJsonAsync<ArtifactDto>($"/artifacts/{artifactId}", TestJson.Options);
        Assert.Empty(got!.LinkedProjectIds);
        Assert.Equal([eng.Id], got.LinkedEngagementIds);
        Assert.Equal(ArtifactRole.Output, got.LinkedSkills.Single(s => s.SkillId == skill.Id).Role);
    }

    [Fact]
    public async Task Linking_to_a_skill_requires_a_role()
    {
        var api = Factory.ApiClient(User);
        var artifact = await RegisterArtifactAsync(api);
        var skill = await RegisterSkillAsync(api);
        await using var mcp = await ConnectMcpAsync(User);

        var result = await mcp.CallToolAsync("link_artifact", new Dictionary<string, object?>
        {
            ["artifactId"] = artifact.Id,
            ["targetKind"] = "Skill",
            ["targetId"] = skill.Id,
        });

        Assert.True(result.IsError);
    }
}
