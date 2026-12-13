namespace LupiraCareerApi.Core.Domain.Media.Events;

public sealed record MediaUnpublished(Guid MediaId, DateTimeOffset OccurredAt);
