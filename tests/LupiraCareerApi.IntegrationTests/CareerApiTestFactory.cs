using Lupira.Testing.Postgres;
using Marten;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace LupiraCareerApi.IntegrationTests;

public sealed class CareerApiTestFactory : LupiraApiFactory<Program>
{
    public const string ObjectStoreHost = "s3.test";
    public const string MediaBucket = "lupira-career";

    public IDocumentStore Store => Services.GetRequiredService<IDocumentStore>();

    protected override string AuthentikSlug => "lupira-career";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ObjectStorage:PublicEndpoint", $"https://{ObjectStoreHost}");
        builder.UseSetting("ObjectStorage:Bucket", MediaBucket);
        builder.UseSetting("ObjectStorage:AccessKey", "test-access-key");
        builder.UseSetting("ObjectStorage:SecretKey", "test-secret-key");
    }

    protected override Task ApplySchemaAsync() => Store.Storage.ApplyAllConfiguredChangesToDatabaseAsync();

    protected override Task ResetDataAsync() => Store.Advanced.ResetAllData();
}
