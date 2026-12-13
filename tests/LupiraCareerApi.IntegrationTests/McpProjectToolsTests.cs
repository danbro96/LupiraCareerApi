using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpProjectToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Update_project_writes_the_narrative()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var project = await CreateProjectAsync(api);

        var http = Factory.ApiClient("anna@strivo.se");
        await using var mcp = await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http, ownsHttpClient: true));
        var result = await mcp.CallToolAsync("update_project", new Dictionary<string, object?>
        {
            ["projectId"] = project.Id,
            ["request"] = new Dictionary<string, object?> { ["narrative"] = "## Outcome\nShipped." },
        });

        Assert.NotEqual(true, result.IsError);
        var got = await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options);
        Assert.Equal("## Outcome\nShipped.", got!.Narrative);
    }
}
