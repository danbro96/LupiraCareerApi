namespace LupiraCareerApi.Core.Domain.Artifacts.Events;

public sealed record ArtifactPublished(Guid ArtifactId, DateTimeOffset OccurredAt);
