namespace LupiraCareerApi.Core.Domain.Media.Events;

public sealed record MediaPublished(Guid MediaId, DateTimeOffset OccurredAt);
