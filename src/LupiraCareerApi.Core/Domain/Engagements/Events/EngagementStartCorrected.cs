namespace LupiraCareerApi.Core.Domain.Engagements.Events;

public sealed record EngagementStartCorrected(Guid EngagementId, DateOnly NewStartDate);
