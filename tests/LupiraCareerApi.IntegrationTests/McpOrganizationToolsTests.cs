using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpOrganizationToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Update_organization_renames_and_sets_the_url()
    {
        var api = Factory.ApiClient(User);
        var org = await CreateOrganizationAsync(api, "Firefly");

        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync("update_organization", new Dictionary<string, object?>
        {
            ["organizationId"] = org.Id,
            ["request"] = new Dictionary<string, object?> { ["name"] = "Firefly AB", ["url"] = "https://www.firefly.se" },
        });

        Assert.NotEqual(true, result.IsError);
        var got = (await api.GetFromJsonAsync<List<OrganizationDto>>("/organizations", TestJson.Options))!.Single();
        Assert.Equal("Firefly AB", got.Name);
        Assert.Equal("https://www.firefly.se", got.Url);
    }
}
