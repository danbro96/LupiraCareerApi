using System.Net.Http.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol.Client;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpProfileToolsTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    private const string User = "anna@strivo.se";

    [Fact]
    public async Task Update_profile_changes_only_the_given_fields_and_keeps_publication()
    {
        var api = Factory.ApiClient(User);
        (await api.PutAsJsonAsync("/profile", new UpdateProfileRequest { FullName = "Anna Dev", Tagline = "Old", Bio = "Bio", PublicHandle = "anna", IsPublished = true }, TestJson.Options)).EnsureSuccessStatusCode();

        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync("update_profile", new Dictionary<string, object?>
        {
            ["request"] = new Dictionary<string, object?> { ["tagline"] = "New", ["location"] = "Torsby" },
        });

        Assert.NotEqual(true, result.IsError);
        var got = await api.GetFromJsonAsync<ProfileDto>("/profile", TestJson.Options);
        Assert.Equal("New", got!.Tagline);
        Assert.Equal("Torsby", got.Location);
        Assert.Equal("Anna Dev", got.FullName);
        Assert.Equal("Bio", got.Bio);
        Assert.Equal("anna", got.PublicHandle);
        Assert.True(got.IsPublished);
    }

    [Fact]
    public async Task Update_profile_clears_a_field_given_as_empty()
    {
        var api = Factory.ApiClient(User);
        (await api.PutAsJsonAsync("/profile", new UpdateProfileRequest { FullName = "Anna Dev", Bio = "Bio" }, TestJson.Options)).EnsureSuccessStatusCode();

        await using var mcp = await ConnectMcpAsync(User);
        var result = await mcp.CallToolAsync("update_profile", new Dictionary<string, object?>
        {
            ["request"] = new Dictionary<string, object?> { ["bio"] = string.Empty },
        });

        Assert.NotEqual(true, result.IsError);
        Assert.Null((await api.GetFromJsonAsync<ProfileDto>("/profile", TestJson.Options))!.Bio);
    }
}
