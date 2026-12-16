namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectMilestoneRecorded(Guid ProjectId, Guid MilestoneId, DateOnly On, string Title, string? Note, Guid? MediaId);
