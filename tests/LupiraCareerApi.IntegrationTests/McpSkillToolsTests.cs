using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpSkillToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Learn_then_deepen_sets_first_learned_and_moves_maturity()
    {
        var api = Factory.ApiClient(User);
        var skill = await RegisterSkillAsync(api, "SolidWorks");
        var context = new Dictionary<string, object?> { ["kind"] = "External", ["externalLabel"] = "Nacka Gymnasium" };

        await CallAsync("learn_skill", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["occurredOn"] = "2013-09-01", ["initialMaturity"] = "Working", ["context"] = context },
        });
        await CallAsync("deepen_skill", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["occurredOn"] = "2018-06-04", ["fromMaturity"] = "Working", ["toMaturity"] = "Expert", ["context"] = context },
        });

        var got = await api.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options);
        Assert.Equal(new DateOnly(2013, 9, 1), got!.FirstLearnedOn);
        Assert.Equal(Maturity.Expert, got.CurrentMaturity);
    }

    [Fact]
    public async Task Revise_skill_learning_corrects_the_first_learned_date()
    {
        var api = Factory.ApiClient(User);
        var skill = await RegisterSkillAsync(api, "Linux");
        var context = new Dictionary<string, object?> { ["kind"] = "External", ["externalLabel"] = "home lab" };

        await CallAsync("learn_skill", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["occurredOn"] = "2018-08-01", ["initialMaturity"] = "Fluent", ["context"] = context },
        });
        await CallAsync("revise_skill_learning", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["occurredOn"] = "2022-02-22", ["initialMaturity"] = "Aware", ["context"] = context },
        });

        var got = await api.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options);
        Assert.Equal(new DateOnly(2022, 2, 22), got!.FirstLearnedOn);
        Assert.Equal(Maturity.Aware, got.CurrentMaturity);
    }

    [Fact]
    public async Task Retract_skill_deepening_undoes_the_latest_step()
    {
        var api = Factory.ApiClient(User);
        var skill = await RegisterSkillAsync(api, "UML");
        var context = new Dictionary<string, object?> { ["kind"] = "External", ["externalLabel"] = "work" };

        await CallAsync("learn_skill", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["occurredOn"] = "2016-08-15", ["initialMaturity"] = "Working", ["context"] = context },
        });
        await CallAsync("deepen_skill", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["occurredOn"] = "2022-10-20", ["fromMaturity"] = "Working", ["toMaturity"] = "Fluent", ["context"] = context },
        });
        await CallAsync("retract_skill_deepening", new() { ["skillId"] = skill.Id });

        var got = await api.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options);
        Assert.Equal(Maturity.Working, got!.CurrentMaturity);
    }

    [Fact]
    public async Task Update_alias_and_retire_a_skill()
    {
        var api = Factory.ApiClient(User);
        var parent = await RegisterSkillAsync(api, "C#");
        var skill = await RegisterSkillAsync(api, "asp.net");

        await CallAsync("update_skill", new()
        {
            ["skillId"] = skill.Id,
            ["request"] = new Dictionary<string, object?> { ["name"] = "ASP.NET Core", ["category"] = "Framework", ["parentSkillId"] = parent.Id },
        });
        await CallAsync("add_skill_alias", new() { ["skillId"] = skill.Id, ["alias"] = "ASP.NET" });
        await CallAsync("retire_skill", new() { ["skillId"] = skill.Id });

        var got = await api.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options);
        Assert.Equal("ASP.NET Core", got!.Name);
        Assert.Equal(SkillCategory.Framework, got.Category);
        Assert.Equal(parent.Id, got.ParentSkillId);
        Assert.Contains("ASP.NET", got.Aliases);
        Assert.True(got.Retired);
    }

    private async Task CallAsync(string tool, Dictionary<string, object?> args)
    {
        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync(tool, args);
        Assert.NotEqual(true, result.IsError);
    }
}
