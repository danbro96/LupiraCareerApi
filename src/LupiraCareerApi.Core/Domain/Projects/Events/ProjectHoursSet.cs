namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectHoursSet(Guid ProjectId, int? Hours);
