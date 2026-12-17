using System.Net;
using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Domain.Projects;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class ProjectSkillSetTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private HttpClient Api => Factory.ApiClient("anna@strivo.se");

    [Fact]
    public async Task Setting_the_skills_links_new_ones_revises_changed_ones_and_removes_the_rest()
    {
        var api = Api;
        var project = await CreateProjectAsync(api);
        var kept = await RegisterSkillAsync(api, "C#");
        var revised = await RegisterSkillAsync(api, "SQL");
        var dropped = await RegisterSkillAsync(api, "Java");
        var added = await RegisterSkillAsync(api, "React");
        await LinkAsync(api, project.Id, kept.Id, Intensity.Regular);
        await LinkAsync(api, project.Id, revised.Id, Intensity.Touched);
        await LinkAsync(api, project.Id, dropped.Id, Intensity.Touched);

        var result = await SetAsync(api, project.Id, new SetProjectSkillsRequest
        {
            Skills =
            [
                Entry(kept.Id, Intensity.Regular),
                Entry(revised.Id, Intensity.Core),
                Entry(added.Id, Intensity.Touched),
            ],
        });

        Assert.True(result.Saved);
        var stored = (await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!;
        Assert.Equal(
            [(kept.Id, Intensity.Regular), (revised.Id, Intensity.Core), (added.Id, Intensity.Touched)],
            stored.Skills.Select(l => (l.SkillId, l.Intensity)).OrderBy(x => x.Item1 == kept.Id ? 0 : x.Item1 == revised.Id ? 1 : 2));
    }

    [Fact]
    public async Task A_dry_run_returns_the_result_without_saving()
    {
        var api = Api;
        var project = await CreateProjectAsync(api);
        var skill = await RegisterSkillAsync(api);

        var result = await SetAsync(api, project.Id, new SetProjectSkillsRequest { Skills = [Entry(skill.Id, Intensity.Touched)], DryRun = true });

        Assert.False(result.Saved);
        Assert.Equal([skill.Id], result.Project.Skills.Select(l => l.SkillId));
        Assert.Empty((await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Skills);
    }

    [Fact]
    public async Task Warns_about_a_parent_next_to_its_child_a_small_core_link_and_missing_hours()
    {
        var api = Api;
        var project = await CreateProjectAsync(api);
        await SetHoursAsync(api, project.Id, 80);
        var cad = await RegisterSkillAsync(api, "CAD");
        var inventor = await RegisterChildAsync(api, "Autodesk Inventor", cad.Id);
        var printing = await RegisterSkillAsync(api, "3D printing");
        var klipper = await RegisterChildAsync(api, "Klipper", printing.Id);
        var arduino = await RegisterSkillAsync(api, "Arduino");

        var result = await SetAsync(api, project.Id, new SetProjectSkillsRequest
        {
            Skills =
            [
                Entry(cad.Id, Intensity.Touched),
                Entry(inventor.Id, Intensity.Core, 40),
                Entry(klipper.Id, Intensity.Core, 8),
                Entry(arduino.Id, Intensity.Regular),
            ],
            DryRun = true,
        });

        Assert.Equal(
            [
                (ProjectSkillWarningKind.ParentAndChildLinked, cad.Id, (Guid?)inventor.Id),
                (ProjectSkillWarningKind.CoreUnderThirdOfProjectHours, klipper.Id, null),
                (ProjectSkillWarningKind.HoursMissing, arduino.Id, null),
            ],
            result.Warnings.Select(w => (w.Kind, w.SkillId, w.RelatedSkillId)));
        Assert.Contains("CAD", result.Warnings[0].Message);
        Assert.Contains("Autodesk Inventor", result.Warnings[0].Message);
    }

    [Fact]
    public async Task Warns_about_a_grandparent_next_to_its_grandchild()
    {
        var api = Api;
        var project = await CreateProjectAsync(api);
        var hardware = await RegisterSkillAsync(api, "Hardware Development");
        var cad = await RegisterChildAsync(api, "CAD", hardware.Id);
        var inventor = await RegisterChildAsync(api, "Autodesk Inventor", cad.Id);

        var result = await SetAsync(api, project.Id, new SetProjectSkillsRequest
        {
            Skills = [Entry(hardware.Id, Intensity.Touched), Entry(inventor.Id, Intensity.Touched)],
            DryRun = true,
        });

        var warning = Assert.Single(result.Warnings);
        Assert.Equal((ProjectSkillWarningKind.ParentAndChildLinked, hardware.Id, (Guid?)inventor.Id), (warning.Kind, warning.SkillId, warning.RelatedSkillId));
    }

    [Fact]
    public async Task Rejects_a_repeated_skill_a_foreign_skill_and_hours_beyond_the_project()
    {
        var api = Api;
        var project = await CreateProjectAsync(api);
        await SetHoursAsync(api, project.Id, 50);
        var skill = await RegisterSkillAsync(api);
        var foreign = await RegisterSkillAsync(Factory.ApiClient("bob@x.test"));
        var url = $"/projects/{project.Id}/skills";

        Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync(url, new SetProjectSkillsRequest { Skills = [Entry(skill.Id, Intensity.Core), Entry(skill.Id, Intensity.Touched)] }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync(url, new SetProjectSkillsRequest { Skills = [Entry(foreign.Id, Intensity.Core)] }, TestJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PutAsJsonAsync(url, new SetProjectSkillsRequest { Skills = [Entry(skill.Id, Intensity.Core, 51)] }, TestJson.Options)).StatusCode);
        Assert.Empty((await api.GetFromJsonAsync<ProjectDto>($"/projects/{project.Id}", TestJson.Options))!.Skills);
    }

    [Fact]
    public async Task Another_owners_project_is_not_found()
    {
        var project = await CreateProjectAsync(Api);

        var resp = await Factory.ApiClient("bob@x.test").PutAsJsonAsync($"/projects/{project.Id}/skills", new SetProjectSkillsRequest { Skills = [] }, TestJson.Options);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    private static ProjectSkillEntryRequest Entry(Guid skillId, Intensity intensity, int? hours = null) =>
        new() { SkillId = skillId, Intensity = intensity, Hours = hours };

    private static async Task<ProjectSkillsResultDto> SetAsync(HttpClient api, Guid projectId, SetProjectSkillsRequest request)
    {
        var resp = await api.PutAsJsonAsync($"/projects/{projectId}/skills", request, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ProjectSkillsResultDto>(TestJson.Options))!;
    }

    private static async Task LinkAsync(HttpClient api, Guid projectId, Guid skillId, Intensity intensity) =>
        (await api.PutAsJsonAsync($"/projects/{projectId}/skills/{skillId}", new ProjectSkillLinkRequest { Intensity = intensity }, TestJson.Options)).EnsureSuccessStatusCode();

    private static async Task SetHoursAsync(HttpClient api, Guid projectId, int hours) =>
        (await api.PatchAsJsonAsync($"/projects/{projectId}", new UpdateProjectRequest { Hours = hours }, TestJson.Options)).EnsureSuccessStatusCode();

    private static async Task<SkillDto> RegisterChildAsync(HttpClient api, string name, Guid parentId)
    {
        var resp = await api.PostAsJsonAsync("/skills", new RegisterSkillRequest { Name = name, Category = SkillCategory.Tool, ParentSkillId = parentId }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<SkillDto>(TestJson.Options))!;
    }
}
