using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lupira.Testing.Postgres;
using LupiraCareerApi.Core.Dtos;
using Microsoft.AspNetCore.Hosting;
using ModelContextProtocol.Protocol;
using Xunit;

namespace LupiraCareerApi.IntegrationTests;

/// <summary>Blob bytes never pass through the API: uploads and reads are presigned against the object store's
/// public endpoint, and each owner's blobs live under their own key prefix.</summary>
public class MediaStorageTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Upload_hands_out_a_presigned_put_under_the_callers_prefix()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var me = await GetMyIdAsync(api);

        var resp = await api.PostAsJsonAsync("/media/uploads", new MediaUploadRequest { ContentType = "image/png", FileName = "Hero Shot.PNG" }, TestJson.Options);
        resp.EnsureSuccessStatusCode();
        var upload = (await resp.Content.ReadFromJsonAsync<MediaUploadDto>(TestJson.Options))!;

        Assert.StartsWith($"media/{me}/", upload.BlobRef);
        Assert.EndsWith(".png", upload.BlobRef);
        AssertPresigned(upload.UploadUrl, upload.BlobRef);
        Assert.True(upload.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Upload_requires_a_content_type()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var resp = await api.PostAsJsonAsync("/media/uploads", new MediaUploadRequest { ContentType = " " }, TestJson.Options);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Register_rejects_a_blob_outside_the_callers_prefix()
    {
        var api = Factory.ApiClient("anna@strivo.se");
        var bob = await GetMyIdAsync(Factory.ApiClient("bob@strivo.se"));

        var resp = await api.PostAsJsonAsync("/media", new RegisterMediaRequest { BlobRef = $"media/{bob}/x.png", MimeType = "image/png", AltText = "x" }, TestJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Media_carries_a_presigned_read_url_for_the_owner_and_publicly()
    {
        var owner = Factory.ApiClient("anna@strivo.se");
        (await owner.PutAsJsonAsync("/profile", new UpdateProfileRequest { FullName = "Anna Dev", PublicHandle = "anna", IsPublished = true }, TestJson.Options)).EnsureSuccessStatusCode();
        var media = await RegisterMediaAsync(owner);
        await PublishItemAsync(owner, "media", media.Id);

        AssertPresigned(media.Url, media.BlobRef);
        var got = await Factory.ApiClient("svc@lupira.local").GetFromJsonAsync<MediaDto>($"/public/anna/media/{media.Id}", TestJson.Options);
        AssertPresigned(got!.Url, media.BlobRef);
    }

    [Fact]
    public async Task Mcp_tools_upload_register_and_link_media()
    {
        const string user = "anna@strivo.se";
        var api = Factory.ApiClient(user);
        var project = await CreateProjectAsync(api);
        await using var mcp = await ConnectMcpAsync(user);

        var upload = await mcp.CallToolAsync("request_media_upload", new Dictionary<string, object?> { ["contentType"] = "image/jpeg", ["fileName"] = "bench.jpg" });
        Assert.NotEqual(true, upload.IsError);
        var blobRef = Json(upload).GetProperty("blobRef").GetString()!;

        var registered = await mcp.CallToolAsync("register_media", new Dictionary<string, object?>
        {
            ["request"] = new Dictionary<string, object?> { ["blobRef"] = blobRef, ["mimeType"] = "image/jpeg", ["altText"] = "Test bench" },
        });
        Assert.NotEqual(true, registered.IsError);
        var mediaId = Json(registered).GetProperty("id").GetGuid();

        var linked = await mcp.CallToolAsync("link_media", new Dictionary<string, object?>
        {
            ["mediaId"] = mediaId, ["targetKind"] = "Project", ["targetId"] = project.Id, ["role"] = "Hero",
        });
        Assert.NotEqual(true, linked.IsError);

        var list = await mcp.CallToolAsync("list_media", new Dictionary<string, object?>());
        Assert.NotEqual(true, list.IsError);
        var onProject = await api.GetFromJsonAsync<List<MediaDto>>($"/projects/{project.Id}/media", TestJson.Options);
        Assert.Equal(blobRef, Assert.Single(onProject!).BlobRef);
    }

    [Fact]
    public void Startup_outside_development_requires_storage_keys()
    {
        using var app = Factory.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("Auth:Oidc:Authority", "https://auth.test/application/o/lupira-career/");
            b.UseSetting("Auth:Oidc:Audience", "lupira-career");
            b.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "http://otel.test:4318");
            b.UseSetting("ObjectStorage:AccessKey", string.Empty);
        });

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("ObjectStorage:AccessKey", ex.ToString());
    }

    private static JsonElement Json(CallToolResult result) => result.StructuredContent!.Value;

    private static void AssertPresigned(string url, string blobRef)
    {
        var uri = new Uri(url);
        Assert.Equal(CareerApiTestFactory.ObjectStoreHost, uri.Host);
        Assert.Equal($"/{CareerApiTestFactory.MediaBucket}/{blobRef}", uri.AbsolutePath);
        Assert.Contains("X-Amz-Signature=", uri.Query);
    }
}
