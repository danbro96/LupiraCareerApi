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
    public async Task A_skill_can_be_registered_and_recategorized_as_a_spoken_language()
    {
        var api = Factory.ApiClient("anna@strivo.se");

        var registered = await api.PostAsJsonAsync("/skills", new RegisterSkillRequest { Name = "Swedish", Category = SkillCategory.SpokenLanguage, Aliases = null, ParentSkillId = null }, TestJson.Options);
        registered.EnsureSuccessStatusCode();
        Assert.Equal(SkillCategory.SpokenLanguage, (await registered.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.Category);

        var other = await RegisterSkillAsync(api, "English");
        var patched = await api.PatchAsJsonAsync($"/skills/{other.Id}", new UpdateSkillRequest { Category = SkillCategory.SpokenLanguage }, TestJson.Options);
        patched.EnsureSuccessStatusCode();
        Assert.Equal(SkillCategory.SpokenLanguage, (await patched.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.Category);
    }

    [Fact]
    public async Task A_parent_skill_must_be_yours_and_not_the_skill_or_its_sub_skill()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var othersSkill = await RegisterSkillAsync(Factory.ApiClient("bob@strivo.se"), ".NET");
        foreach (var parentId in new[] { Guid.NewGuid(), othersSkill.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync("/skills", new RegisterSkillRequest { Name = "C#", Category = SkillCategory.Language, Aliases = null, ParentSkillId = parentId }, TestJson.Options)).StatusCode);

        var root = await RegisterSkillAsync(api, "Software Development");
        var child = await RegisterSkillAsync(api, "C#");
        var grandchild = await RegisterSkillAsync(api, "ASP.NET Core");
        (await api.PatchAsJsonAsync($"/skills/{child.Id}", new UpdateSkillRequest { ParentSkillId = root.Id }, TestJson.Options)).EnsureSuccessStatusCode();
        (await api.PatchAsJsonAsync($"/skills/{grandchild.Id}", new UpdateSkillRequest { ParentSkillId = child.Id }, TestJson.Options)).EnsureSuccessStatusCode();

        foreach (var parentId in new[] { Guid.NewGuid(), othersSkill.Id, root.Id, grandchild.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PatchAsJsonAsync($"/skills/{root.Id}", new UpdateSkillRequest { ParentSkillId = parentId }, TestJson.Options)).StatusCode);
        Assert.Null((await api.GetFromJsonAsync<SkillDto>($"/skills/{root.Id}", TestJson.Options))!.ParentSkillId);
        Assert.Equal(2, (await api.GetFromJsonAsync<List<SkillDto>>("/skills", TestJson.Options))!.Count(s => s.ParentSkillId is not null));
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
    public async Task Retracting_the_latest_deepening_removes_it_and_reopens_the_learning()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api, "UML");
        var ctx = SkillEdgeContext.External("work");
        await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2016, 8, 15), InitialMaturity = Maturity.Working, Context = ctx, Evidence = null, Location = null }, TestJson.Options);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/deepenings", new DeepenSkillRequest { OccurredOn = new DateOnly(2020, 1, 1), FromMaturity = Maturity.Working, ToMaturity = Maturity.Fluent, Note = "first", Context = ctx, Evidence = null, Location = null }, TestJson.Options);
        await api.PostAsJsonAsync($"/skills/{skill.Id}/deepenings", new DeepenSkillRequest { OccurredOn = new DateOnly(2022, 10, 20), FromMaturity = Maturity.Fluent, ToMaturity = Maturity.Expert, Note = "second", Context = ctx, Evidence = null, Location = null }, TestJson.Options);

        var resp = await api.DeleteAsync($"/skills/{skill.Id}/deepenings/latest");

        resp.EnsureSuccessStatusCode();
        Assert.Equal(Maturity.Fluent, (await resp.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.CurrentMaturity);
        var timeline = await api.GetFromJsonAsync<SkillTimeline>($"/skills/{skill.Id}/timeline", TestJson.Options);
        Assert.Equal(["Learned", "Deepened"], timeline!.Entries.Select(x => x.Kind));
        Assert.Equal(new DateOnly(2020, 1, 1), timeline.Entries[1].OccurredOn);
        var maturity = await api.GetFromJsonAsync<SkillMaturity>($"/skills/{skill.Id}/maturity", TestJson.Options);
        Assert.Equal(Maturity.Fluent, maturity!.Current);
        Assert.Equal(["Learned", "first"], maturity.Trajectory.Select(p => p.Reason));

        (await api.DeleteAsync($"/skills/{skill.Id}/deepenings/latest")).EnsureSuccessStatusCode();
        var revise = await api.PutAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2022, 6, 10), InitialMaturity = Maturity.Working, Context = ctx, Evidence = null, Location = null }, TestJson.Options);
        revise.EnsureSuccessStatusCode();
        Assert.Equal(new DateOnly(2022, 6, 10), (await revise.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.FirstLearnedOn);
    }

    [Fact]
    public async Task Retracting_needs_a_deepening()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api, "Astah");
        await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2022, 6, 10), InitialMaturity = Maturity.Working, Context = SkillEdgeContext.External("work"), Evidence = null, Location = null }, TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, (await api.DeleteAsync($"/skills/{skill.Id}/deepenings/latest")).StatusCode);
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
    public async Task Edges_in_a_project_or_engagement_that_is_not_yours_are_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var bob = Factory.ApiClient("bob@strivo.se");
        var skill = await RegisterSkillAsync(api, "Kafka");
        var day = new DateOnly(2020, 1, 1);
        SkillEdgeContext[] contexts =
        [
            SkillEdgeContext.InProject(Guid.NewGuid()),
            SkillEdgeContext.InProject((await CreateProjectAsync(bob)).Id),
            SkillEdgeContext.InEngagement(Guid.NewGuid()),
            SkillEdgeContext.InEngagement((await CreateEngagementAsync(bob, (await CreateOrganizationAsync(bob)).Id)).Id),
        ];

        foreach (var ctx in contexts)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = day, InitialMaturity = Maturity.Working, Context = ctx, Evidence = null, Location = null }, TestJson.Options)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync($"/skills/{skill.Id}/applications", new ApplySkillRequest { OccurredOn = day, Intensity = Intensity.Core, Context = ctx, Evidence = null, Location = null }, TestJson.Options)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync($"/skills/{skill.Id}/deepenings", new DeepenSkillRequest { OccurredOn = day, FromMaturity = Maturity.Working, ToMaturity = Maturity.Fluent, Note = null, Context = ctx, Evidence = null, Location = null }, TestJson.Options)).StatusCode);
        }

        (await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = day, InitialMaturity = Maturity.Working, Context = SkillEdgeContext.External("self-study"), Evidence = null, Location = null }, TestJson.Options)).EnsureSuccessStatusCode();
        foreach (var ctx in contexts)
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = day, InitialMaturity = Maturity.Working, Context = ctx, Evidence = null, Location = null }, TestJson.Options)).StatusCode);

        var learned = Assert.Single((await api.GetFromJsonAsync<SkillTimeline>($"/skills/{skill.Id}/timeline", TestJson.Options))!.Entries);
        Assert.Equal("self-study", learned.ContextLabel);
    }

    [Fact]
    public async Task Timeline_and_maturity_for_a_missing_skill_are_404()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/skills/{missing}/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/skills/{missing}/maturity")).StatusCode);
    }

    [Fact]
    public async Task Prominence_starts_standard_and_put_round_trips()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(api);
        Assert.Equal(Prominence.Standard, skill.Prominence);

        var resp = await api.PutAsJsonAsync($"/skills/{skill.Id}/prominence", new SetProminenceRequest { Prominence = Prominence.Featured }, TestJson.Options);
        resp.EnsureSuccessStatusCode();

        Assert.Equal(Prominence.Featured, (await resp.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!.Prominence);
        Assert.Equal(Prominence.Featured, (await api.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options))!.Prominence);
    }

    [Fact]
    public async Task Prominence_of_another_users_skill_is_404()
    {
        var anna = Factory.ApiClient("anna@strivo.se");
        var skill = await RegisterSkillAsync(anna);

        var resp = await Factory.ApiClient("bob@strivo.se").PutAsJsonAsync($"/skills/{skill.Id}/prominence", new SetProminenceRequest { Prominence = Prominence.Unlisted }, TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal(Prominence.Standard, (await anna.GetFromJsonAsync<SkillDto>($"/skills/{skill.Id}", TestJson.Options))!.Prominence);
    }
}
