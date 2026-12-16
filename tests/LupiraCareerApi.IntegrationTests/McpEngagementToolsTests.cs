using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using LupiraCareerApi.Core.Domain.Skills;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpEngagementToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Update_engagement_ends_it_and_revises_the_summary()
    {
        var api = Factory.ApiClient(User);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);

        var got = await CallAsync(api, eng.Id, "update_engagement", new()
        {
            ["engagementId"] = eng.Id,
            ["request"] = new Dictionary<string, object?> { ["summary"] = "Test equipment", ["end"] = "2022-03-31", ["endReason"] = "Contract ended" },
        });

        Assert.Equal("Test equipment", got.Summary);
        Assert.Equal(new DateOnly(2022, 3, 31), got.End);
    }

    [Fact]
    public async Task Assume_title_closes_the_open_title_and_update_title_revises_it()
    {
        var api = Factory.ApiClient(User);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id, new DateOnly(2016, 2, 15));

        await CallAsync(api, eng.Id, "assume_title", new()
        {
            ["engagementId"] = eng.Id,
            ["request"] = new Dictionary<string, object?> { ["text"] = "Intern", ["effectiveFrom"] = "2016-02-15" },
        });
        var promoted = await CallAsync(api, eng.Id, "assume_title", new()
        {
            ["engagementId"] = eng.Id,
            ["request"] = new Dictionary<string, object?> { ["text"] = "Design Engineer", ["effectiveFrom"] = "2017-08-16" },
        });
        Assert.Equal("Design Engineer", promoted.CurrentTitle);
        Assert.Equal(new DateOnly(2017, 8, 16), promoted.Titles.Single(t => t.Text == "Intern").To);

        var internId = promoted.Titles.Single(t => t.Text == "Intern").TitleId;
        var revised = await CallAsync(api, eng.Id, "update_title", new()
        {
            ["engagementId"] = eng.Id,
            ["titleId"] = internId,
            ["request"] = new Dictionary<string, object?> { ["text"] = "Tekniksprånget intern" },
        });
        Assert.Equal("Tekniksprånget intern", revised.Titles.Single(t => t.TitleId == internId).Text);
    }

    [Fact]
    public async Task Attach_and_detach_engagement_skill()
    {
        var api = Factory.ApiClient(User);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var skill = await RegisterSkillAsync(api);

        var attached = await CallAsync(api, eng.Id, "attach_engagement_skill", new()
        {
            ["engagementId"] = eng.Id,
            ["skillId"] = skill.Id,
            ["intensity"] = "Core",
        });
        Assert.Equal(Intensity.Core, Assert.Single(attached.Skills, l => l.SkillId == skill.Id).Intensity);

        var detached = await CallAsync(api, eng.Id, "detach_engagement_skill", new()
        {
            ["engagementId"] = eng.Id,
            ["skillId"] = skill.Id,
        });
        Assert.Empty(detached.Skills);
    }

    [Fact]
    public async Task Discard_engagement_removes_it()
    {
        var api = Factory.ApiClient(User);
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);

        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync("discard_engagement", new Dictionary<string, object?> { ["engagementId"] = eng.Id });

        Assert.NotEqual(true, result.IsError);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await api.GetAsync($"/engagements/{eng.Id}")).StatusCode);
    }

    private async Task<EngagementDto> CallAsync(HttpClient api, Guid engagementId, string tool, Dictionary<string, object?> args)
    {
        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync(tool, args);
        Assert.NotEqual(true, result.IsError);
        return (await api.GetFromJsonAsync<EngagementDto>($"/engagements/{engagementId}", TestJson.Options))!;
    }
}
