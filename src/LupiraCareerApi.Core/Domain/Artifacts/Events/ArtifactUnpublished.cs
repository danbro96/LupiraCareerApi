namespace LupiraCareerApi.Core.Domain.Artifacts.Events;

public sealed record ArtifactUnpublished(Guid ArtifactId, DateTimeOffset OccurredAt);
