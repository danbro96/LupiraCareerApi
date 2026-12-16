namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectMilestoneRemoved(Guid ProjectId, Guid MilestoneId);
