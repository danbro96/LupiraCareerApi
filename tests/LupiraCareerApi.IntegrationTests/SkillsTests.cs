using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class SkillsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Register_with_blank_name_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var resp = await api.PostAsJsonAsync("/skills", new RegisterSkillRequest { Name = "  ", Category = SkillCategory.Language, Aliases = null, ParentSkillId = null }, TestJson.Options);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Patch_renames_recategorizes_and_reparents()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var parent = await RegisterSkillAsync(api, ".NET");
        var skill = await RegisterSkillAsync(api, "C#");

        var resp = await api.PatchAsJsonAsync($"/skills/{skill.Id}", new UpdateSkillRequest { Name = "C Sharp", Category = SkillCategory.Framework, ParentSkillId = parent.Id }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var updated = await resp.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options);
        Assert.Equal("C Sharp", updated!.Name);
        Assert.Equal(SkillCategory.Framework, updated.Category);
        Assert.Equal(parent.Id, updated.ParentSkillId);
    }

    [Fact]
    public async Task Aliases_are_deduplicated()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/aliases", new AddAliasRequest { Alias = "csharp" }, TestJson.Options);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/aliases", new AddAliasRequest { Alias = "csharp" }, TestJson.Options);
        var resp = await api.PostAsJsonAsync($"/skills/{skill.Id}/aliases", new AddAliasRequest { Alias = "c-sharp" }, TestJson.Options);
        var dto = await resp.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options);
        Assert.Equal(2, dto!.Aliases.Count);
    }

    [Fact]
    public async Task Retire_flags_the_skill()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api);
        var dto = await (await api.PostAsync($"/skills/{skill.Id}/retire", null)).Content.ReadFromJsonAsync<SkillDto>(TestJson.Options);
        Assert.True(dto!.Retired);
    }

    [Fact]
    public async Task Edge_events_drive_the_timeline_and_maturity()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api, "Kafka");
        var ctx = SkillEdgeContext.External("self-study");

        await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2019, 1, 1), InitialMaturity = Maturity.Working, Context = ctx, Evidence = null, Location = null }, TestJson.Options);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/applications", new ApplySkillRequest { OccurredOn = new DateOnly(2020, 1, 1), Intensity = Intensity.Core, Context = ctx, Evidence = null, Location = null }, TestJson.Options);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/deepenings", new DeepenSkillRequest { OccurredOn = new DateOnly(2021, 1, 1), FromMaturity = Maturity.Working, ToMaturity = Maturity.Expert, Note = "led a migration", Context = ctx, Evidence = null, Location = null }, TestJson.Options);

        var timeline = await api.GetFromJsonAsync<SkillTimeline>($"/skills/{skill.Id}/timeline", TestJson.Options);
        Assert.Equal(3, timeline!.Entries.Count);
        Assert.Contains(timeline.Entries, e => e.Kind == "Learned");
        Assert.Contains(timeline.Entries, e => e.Kind == "Applied");
        Assert.Contains(timeline.Entries, e => e.Kind == "Deepened");

        // Maturity tracks Learned + Deepened only — an application does not move it.
        var maturity = await api.GetFromJsonAsync<SkillMaturity>($"/skills/{skill.Id}/maturity", TestJson.Options);
        Assert.Equal(Maturity.Expert, maturity!.Current);
        Assert.Equal(2, maturity.Trajectory.Count);
    }

    [Fact]
    public async Task Revising_the_learning_replaces_it_in_the_timeline_and_maturity()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api, "Linux");
        await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2018, 8, 1), InitialMaturity = Maturity.Fluent, Context = SkillEdgeContext.External("home lab"), Evidence = null, Location = null }, TestJson.Options);

        var resp = await api.PutAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2022, 2, 22), InitialMaturity = Maturity.Aware, Context = SkillEdgeContext.External("TrueNAS SCALE"), Evidence = null, Location = null }, TestJson.Options);

        resp.EnsureSuccessStatusCode();
        var revised = await resp.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options);
        Assert.Equal(new DateOnly(2022, 2, 22), revised!.FirstLearnedOn);
        Assert.Equal(Maturity.Aware, revised.CurrentMaturity);

        var timeline = await api.GetFromJsonAsync<SkillTimeline>($"/skills/{skill.Id}/timeline", TestJson.Options);
        var learned = Assert.Single(timeline!.Entries);
        Assert.Equal("Learned", learned.Kind);
        Assert.Equal(new DateOnly(2022, 2, 22), learned.OccurredOn);
        Assert.Equal(Maturity.Aware, learned.Maturity);
        Assert.Equal("TrueNAS SCALE", learned.ContextLabel);

        var maturity = await api.GetFromJsonAsync<SkillMaturity>($"/skills/{skill.Id}/maturity", TestJson.Options);
        Assert.Equal(Maturity.Aware, maturity!.Current);
        var point = Assert.Single(maturity.Trajectory);
        Assert.Equal(new DateOnly(2022, 2, 22), point.OccurredOn);
        Assert.Equal(Maturity.Aware, point.Maturity);
    }

    [Fact]
    public async Task Revising_needs_a_learning_and_no_deepening_yet()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api, "TrueNAS");
        var ctx = SkillEdgeContext.External("home lab");
        var revision = new LearnSkillRequest { OccurredOn = new DateOnly(2018, 8, 1), InitialMaturity = Maturity.Working, Context = ctx, Evidence = null, Location = null };

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/skills/{skill.Id}/learnings", revision, TestJson.Options)).StatusCode);

        await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", revision, TestJson.Options);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/deepenings", new DeepenSkillRequest { OccurredOn = new DateOnly(2025, 11, 10), FromMaturity = Maturity.Working, ToMaturity = Maturity.Fluent, Note = null, Context = ctx, Evidence = null, Location = null }, TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/skills/{skill.Id}/learnings", revision, TestJson.Options)).StatusCode);
    }

    [Fact]
    public async Task Timeline_and_maturity_for_a_missing_skill_are_404()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/skills/{missing}/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/skills/{missing}/maturity")).StatusCode);
    }
}
