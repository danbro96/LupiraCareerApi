using LupiraCareerApi.Core.Domain.Artifacts;
using LupiraCareerApi.Core.Domain.Artifacts.Events;
using Xunit;

namespace LupiraCareerApi.UnitTests;

public class ArtifactTests
{
    [Fact]
    public void Starts_private_and_follows_publish_and_unpublish()
    {
        var a = new Artifact();
        var id = Guid.NewGuid();
        a.Apply(new ArtifactRegistered(id, Guid.NewGuid(), ArtifactKind.Repo, "https://github.com/x/y", "Repo", null, null, DateTimeOffset.UtcNow));
        Assert.False(a.IsPublished);
        a.Apply(new ArtifactPublished(id, DateTimeOffset.UtcNow));
        Assert.True(a.IsPublished);
        a.Apply(new ArtifactUnpublished(id, DateTimeOffset.UtcNow));
        Assert.False(a.IsPublished);
    }
}
