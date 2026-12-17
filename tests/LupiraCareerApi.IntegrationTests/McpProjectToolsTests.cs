using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using LupiraCareerApi.Core.Domain.Skills;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpProjectToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Update_project_writes_the_narrative()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);

        var got = await CallAsync(api, project.Id, "update_project", new()
        {
            ["projectId"] = project.Id,
            ["request"] = new Dictionary<string, object?> { ["narrative"] = "## Outcome\nShipped." },
        });

        Assert.Equal("## Outcome\nShipped.", got.Narrative);
    }

    [Fact]
    public async Task Update_project_sets_role_team_audience_and_impact()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);

        var got = await CallAsync(api, project.Id, "update_project", new()
        {
            ["projectId"] = project.Id,
            ["request"] = new Dictionary<string, object?>
            {
                ["role"] = "Solo",
                ["teamSize"] = 1,
                ["audience"] = "Personal",
                ["impact"] = new[] { new Dictionary<string, object?> { ["label"] = "Users", ["value"] = "3" } },
            },
        });

        Assert.Equal((ProjectRole.Solo, 1, ProjectAudience.Personal), (got.Role, got.TeamSize, got.Audience));
        Assert.Equal([("Users", "3")], got.Impact.Select(x => (x.Label, x.Value)));
    }

    [Fact]
    public async Task Ship_project_sets_status_end_and_outcome()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);

        var got = await CallAsync(api, project.Id, "ship_project", new()
        {
            ["projectId"] = project.Id,
            ["request"] = new Dictionary<string, object?> { ["shippedOn"] = "2022-03-31", ["outcome"] = "Bench automated" },
        });

        Assert.Equal(ProjectStatus.Shipped, got.Status);
        Assert.Equal(new DateOnly(2022, 3, 31), got.End);
        Assert.Equal("Bench automated", got.Outcome);
    }

    [Fact]
    public async Task Shelve_project_records_the_date_and_reason()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);

        var got = await CallAsync(api, project.Id, "shelve_project", new()
        {
            ["projectId"] = project.Id,
            ["request"] = new Dictionary<string, object?> { ["shelvedOn"] = "2024-07-08", ["reason"] = "Company wound down" },
        });

        Assert.Equal(ProjectStatus.Shelved, got.Status);
        Assert.Equal(new DateOnly(2024, 7, 8), got.End);
        Assert.Equal("Company wound down", got.Outcome);
    }

    [Fact]
    public async Task Archive_project_sets_archived()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);

        var got = await CallAsync(api, project.Id, "archive_project", new() { ["projectId"] = project.Id });

        Assert.Equal(ProjectStatus.Archived, got.Status);
    }

    [Fact]
    public async Task Reopen_project_returns_it_to_active()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);
        (await api.PostAsJsonAsync($"/projects/{project.Id}/ship", new ShipProjectRequest { ShippedOn = new DateOnly(2022, 3, 31) }, TestJson.Options)).EnsureSuccessStatusCode();

        var got = await CallAsync(api, project.Id, "reopen_project", new() { ["projectId"] = project.Id });

        Assert.Equal(ProjectStatus.Active, got.Status);
        Assert.Null(got.End);
    }

    [Fact]
    public async Task Set_project_engagement_files_and_unfiles_the_project()
    {
        var api = Factory.ApiClient(User);
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);
        var project = await CreateProjectAsync(api);

        var filed = await CallAsync(api, project.Id, "set_project_engagement", new()
        {
            ["projectId"] = project.Id,
            ["engagementId"] = eng.Id,
        });
        Assert.Equal(eng.Id, filed.EngagementId);

        var unfiled = await CallAsync(api, project.Id, "set_project_engagement", new()
        {
            ["projectId"] = project.Id,
            ["engagementId"] = null,
        });
        Assert.Null(unfiled.EngagementId);
    }

    [Fact]
    public async Task Set_project_engagement_rejects_an_engagement_the_caller_does_not_own()
    {
        var project = await CreateProjectAsync(Factory.ApiClient(User));
        var other = Factory.ApiClient("bob@x.test");
        var foreignEng = await CreateEngagementAsync(other, (await CreateOrganizationAsync(other)).Id);

        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync("set_project_engagement", new Dictionary<string, object?>
        {
            ["projectId"] = project.Id,
            ["engagementId"] = foreignEng.Id,
        });

        Assert.True(result.IsError);
    }

    [Fact]
    public async Task Attach_and_detach_project_skill()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);

        var attached = await CallAsync(api, project.Id, "attach_project_skill", new()
        {
            ["projectId"] = project.Id,
            ["skillId"] = skill.Id,
            ["intensity"] = "Core",
            ["hours"] = 40,
            ["on"] = "2021-06-01",
        });
        var link = Assert.Single(attached.Skills);
        Assert.Equal((skill.Id, Intensity.Core, 40), (link.SkillId, link.Intensity, link.Hours));

        var detached = await CallAsync(api, project.Id, "detach_project_skill", new()
        {
            ["projectId"] = project.Id,
            ["skillId"] = skill.Id,
        });
        Assert.Empty(detached.Skills);
    }

    [Fact]
    public async Task Record_revise_and_remove_project_milestone()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);

        var recorded = await CallAsync(api, project.Id, "record_project_milestone", new()
        {
            ["projectId"] = project.Id,
            ["on"] = "2021-06-01",
            ["title"] = "Launch",
            ["note"] = "Went live",
        });
        var milestone = Assert.Single(recorded.Milestones);
        Assert.Equal((new DateOnly(2021, 6, 1), "Launch", "Went live"), (milestone.On, milestone.Title, milestone.Note));

        var revised = await CallAsync(api, project.Id, "revise_project_milestone", new()
        {
            ["projectId"] = project.Id,
            ["milestoneId"] = milestone.Id,
            ["on"] = "2021-06-02",
            ["title"] = "Public launch",
        });
        var changed = Assert.Single(revised.Milestones);
        Assert.Equal((new DateOnly(2021, 6, 2), "Public launch", null), (changed.On, changed.Title, changed.Note));

        var removed = await CallAsync(api, project.Id, "remove_project_milestone", new()
        {
            ["projectId"] = project.Id,
            ["milestoneId"] = milestone.Id,
        });
        Assert.Empty(removed.Milestones);
    }

    [Fact]
    public async Task Set_project_skills_replaces_the_link_set()
    {
        var api = Factory.ApiClient(User);
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);

        var got = await CallAsync(api, project.Id, "set_project_skills", new()
        {
            ["projectId"] = project.Id,
            ["request"] = new Dictionary<string, object?>
            {
                ["skills"] = new[] { new Dictionary<string, object?> { ["skillId"] = skill.Id, ["intensity"] = "Core", ["hours"] = 20 } },
            },
        });

        var link = Assert.Single(got.Skills);
        Assert.Equal((skill.Id, Intensity.Core, 20), (link.SkillId, link.Intensity, link.Hours));
    }

    private async Task<ProjectDto> CallAsync(HttpClient api, Guid projectId, string tool, Dictionary<string, object?> args)
    {
        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync(tool, args);
        Assert.NotEqual(true, result.IsError);
        return (await api.GetFromJsonAsync<ProjectDto>($"/projects/{projectId}", TestJson.Options))!;
    }
}
