using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Engagements;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class EngagementsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Create_requires_an_owned_organization()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var resp = await api.PostAsJsonAsync("/engagements",
            new CreateEngagementRequest { Kind = EngagementKind.Employment, OrganizationId = Guid.NewGuid(), Start = new DateOnly(2020, 1, 1), Location = null, Summary = null }, TestJson.Options);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Create_and_get_resolves_organization_name()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api, "Strivo AB");
        var eng = await CreateEngagementAsync(api, org.Id);

        var got = await api.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options);
        Assert.Equal("Strivo AB", got!.OrganizationName);
        Assert.Equal(org.Id, got.OrganizationId);
    }

    [Fact]
    public async Task List_is_newest_first_by_start()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        await CreateEngagementAsync(api, org.Id, new DateOnly(2018, 1, 1));
        await CreateEngagementAsync(api, org.Id, new DateOnly(2022, 1, 1));

        var list = await api.GetFromJsonAsync<List<EngagementDto>>("/engagements", TestJson.Options);
        Assert.Equal(new DateOnly(2022, 1, 1), list![0].Start);
        Assert.Equal(new DateOnly(2018, 1, 1), list[1].Start);
    }

    [Fact]
    public async Task Patch_revises_summary_kind_location_and_end()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);

        var resp = await api.PatchAsJsonAsync($"/engagements/{eng.Id}",
            new UpdateEngagementRequest { Summary = "Lead role", Kind = EngagementKind.Volunteer, Location = new Location(LocationKind.Office, "Stockholm", "SE"), End = new DateOnly(2023, 1, 1), EndReason = "moved on" }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var updated = await resp.Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        Assert.Equal("Lead role", updated!.Summary);
        Assert.Equal(EngagementKind.Volunteer, updated.Kind);
        Assert.Equal("Stockholm", updated.Location?.City);
        Assert.Equal(new DateOnly(2023, 1, 1), updated.End);
    }

    [Fact]
    public async Task Titles_assume_then_patch_revise_and_retire()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);

        await api.PostAsJsonAsync($"/engagements/{eng.Id}/titles", new AssumeTitleRequest { Text = "Developer", EffectiveFrom = new DateOnly(2020, 1, 1) }, TestJson.Options);
        var afterSecond = await (await api.PostAsJsonAsync($"/engagements/{eng.Id}/titles", new AssumeTitleRequest { Text = "Senior Developer", EffectiveFrom = new DateOnly(2022, 1, 1) }, TestJson.Options)).Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        Assert.Equal("Senior Developer", afterSecond!.CurrentTitle);

        var seniorId = afterSecond.Titles.Single(t => t.Text == "Senior Developer").TitleId;
        var resp = await api.PatchAsJsonAsync($"/engagements/{eng.Id}/titles/{seniorId}", new UpdateTitleRequest { Text = "Staff Engineer", RetiredOn = new DateOnly(2024, 1, 1) }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var patched = await resp.Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        var staff = patched!.Titles.Single(t => t.TitleId == seniorId);
        Assert.Equal("Staff Engineer", staff.Text);
        Assert.Equal(new DateOnly(2024, 1, 1), staff.To);
    }

    [Fact]
    public async Task Title_patch_moves_the_start()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);

        await api.PostAsJsonAsync($"/engagements/{eng.Id}/titles", new AssumeTitleRequest { Text = "Intern", EffectiveFrom = new DateOnly(2020, 1, 1) }, TestJson.Options);
        var afterSecond = await (await api.PostAsJsonAsync($"/engagements/{eng.Id}/titles", new AssumeTitleRequest { Text = "Developer", EffectiveFrom = new DateOnly(2022, 6, 1) }, TestJson.Options)).Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        var developerId = afterSecond!.Titles.Single(t => t.Text == "Developer").TitleId;

        var resp = await api.PatchAsJsonAsync($"/engagements/{eng.Id}/titles/{developerId}", new UpdateTitleRequest { From = new DateOnly(2022, 3, 1) }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var patched = await resp.Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        Assert.Equal(new DateOnly(2022, 3, 1), patched!.Titles.Single(t => t.TitleId == developerId).From);
    }

    [Fact]
    public async Task Skill_attach_then_detach()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var org = await CreateOrganizationAsync(api);
        var eng = await CreateEngagementAsync(api, org.Id);
        var skill = await RegisterSkillAsync(api, "Kafka");

        var attached = await (await api.PutAsJsonAsync($"/engagements/{eng.Id}/skills/{skill.Id}", new EngagementSkillLinkRequest { Intensity = Intensity.Core }, TestJson.Options)).Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        var link = Assert.Single(attached!.Skills);
        Assert.Equal((skill.Id, Intensity.Core), (link.SkillId, link.Intensity));

        var revised = await (await api.PutAsJsonAsync($"/engagements/{eng.Id}/skills/{skill.Id}", new EngagementSkillLinkRequest { Intensity = Intensity.Touched }, TestJson.Options)).Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        Assert.Equal(Intensity.Touched, Assert.Single(revised!.Skills).Intensity);

        var detached = await (await api.DeleteAsync($"/engagements/{eng.Id}/skills/{skill.Id}")).Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options);
        Assert.Empty(detached!.Skills);
    }

    [Fact]
    public async Task Attaching_a_skill_that_is_not_yours_is_rejected()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var othersSkill = await RegisterSkillAsync(Factory.ApiClient("bob@strivo.se"));

        foreach (var skillId in new[] { Guid.NewGuid(), othersSkill.Id })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync($"/engagements/{eng.Id}/skills/{skillId}", new EngagementSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).StatusCode);
        Assert.Empty((await api.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options))!.Skills);
    }

    [Fact]
    public async Task Operations_on_a_missing_engagement_are_404()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/engagements/{missing}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PatchAsJsonAsync($"/engagements/{missing}", new UpdateEngagementRequest { Summary = "x", Kind = null, Location = null, End = null, EndReason = null }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PostAsJsonAsync($"/engagements/{missing}/titles", new AssumeTitleRequest { Text = "Dev", EffectiveFrom = new DateOnly(2020, 1, 1) }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PutAsJsonAsync($"/engagements/{missing}/skills/{Guid.NewGuid()}", new EngagementSkillLinkRequest { Intensity = Intensity.Regular }, TestJson.Options)).StatusCode);
    }

    [Fact]
    public async Task Patch_corrects_the_start_date_and_the_experience_timeline()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id, new DateOnly(2016, 3, 1));

        var resp = await api.PatchAsJsonAsync($"/engagements/{eng.Id}", new UpdateEngagementRequest { Start = new DateOnly(2016, 2, 15) }, TestJson.Options);
        resp.EnsureSuccessStatusCode();

        Assert.Equal(new DateOnly(2016, 2, 15), (await resp.Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options))!.Start);
        var experience = await api.GetFromJsonAsync<List<ExperienceItemDto>>("/experience", TestJson.Options);
        Assert.Equal(new DateOnly(2016, 2, 15), experience!.Single(x => x.Id == eng.Id).OccurredOn);
    }

    [Fact]
    public async Task Delete_discards_the_engagement_from_every_read()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);

        var resp = await api.DeleteAsync($"/engagements/{eng.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/engagements/{eng.Id}")).StatusCode);
        Assert.Empty((await api.GetFromJsonAsync<List<EngagementDto>>("/engagements", TestJson.Options))!);
        Assert.Empty((await api.GetFromJsonAsync<ResumeDto>("/resume", TestJson.Options))!.Engagements);
        Assert.Empty((await api.GetFromJsonAsync<List<ExperienceItemDto>>("/experience", TestJson.Options))!);
    }

    [Fact]
    public async Task Delete_is_refused_while_a_project_is_filed_under_it()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        await CreateProjectAsync(api, engagementId: eng.Id);

        var resp = await api.DeleteAsync($"/engagements/{eng.Id}");

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Delete_is_allowed_when_skill_edges_reference_it()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        var skill = await RegisterSkillAsync(api);
        (await api.PostAsJsonAsync($"/skills/{skill.Id}/learnings", new LearnSkillRequest { OccurredOn = new DateOnly(2020, 6, 1), InitialMaturity = Maturity.Working, Context = SkillEdgeContext.InEngagement(eng.Id), Evidence = null, Location = null }, TestJson.Options)).EnsureSuccessStatusCode();

        var resp = await api.DeleteAsync($"/engagements/{eng.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
    }

    [Fact]
    public async Task Delete_of_another_users_engagement_is_404()
    {
        var anna = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(anna, (await CreateOrganizationAsync(anna)).Id);

        var resp = await Factory.ApiClient("bob@x.test").DeleteAsync($"/engagements/{eng.Id}");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Prominence_starts_standard_and_put_round_trips()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(api, (await CreateOrganizationAsync(api)).Id);
        Assert.Equal(Prominence.Standard, eng.Prominence);

        var resp = await api.PutAsJsonAsync($"/engagements/{eng.Id}/prominence", new SetProminenceRequest { Prominence = Prominence.Unlisted }, TestJson.Options);
        resp.EnsureSuccessStatusCode();

        Assert.Equal(Prominence.Unlisted, (await resp.Content.ReadFromJsonAsync<EngagementDto>(TestJson.Options))!.Prominence);
        Assert.Equal(Prominence.Unlisted, (await api.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options))!.Prominence);
    }

    [Fact]
    public async Task Prominence_of_another_users_engagement_is_404()
    {
        var anna = Factory.ApiClient("anna@strivo.se");
        var eng = await CreateEngagementAsync(anna, (await CreateOrganizationAsync(anna)).Id);

        var resp = await Factory.ApiClient("bob@x.test").PutAsJsonAsync($"/engagements/{eng.Id}/prominence", new SetProminenceRequest { Prominence = Prominence.Featured }, TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal(Prominence.Standard, (await anna.GetFromJsonAsync<EngagementDto>($"/engagements/{eng.Id}", TestJson.Options))!.Prominence);
    }
}
