using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Media.Events;
using Xunit;

namespace LupiraCareerApi.UnitTests;

public class MediaAssetTests
{
    [Fact]
    public void Starts_private_and_follows_publish_and_unpublish()
    {
        var m = new MediaAsset();
        var id = Guid.NewGuid();
        m.Apply(new MediaRegistered(id, Guid.NewGuid(), "career/hero.png", "image/png", 1200, 630, "Hero", null, DateTimeOffset.UtcNow));
        Assert.False(m.IsPublished);
        m.Apply(new MediaPublished(id, DateTimeOffset.UtcNow));
        Assert.True(m.IsPublished);
        m.Apply(new MediaUnpublished(id, DateTimeOffset.UtcNow));
        Assert.False(m.IsPublished);
    }
}
