using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Domain.Engagements.Events;

public sealed record EngagementProminenceSet(Guid EngagementId, Prominence Prominence);
