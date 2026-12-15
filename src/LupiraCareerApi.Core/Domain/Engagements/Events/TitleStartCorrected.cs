namespace LupiraCareerApi.Core.Domain.Engagements.Events;

public sealed record TitleStartCorrected(Guid EngagementId, Guid TitleId, DateOnly NewFrom);
