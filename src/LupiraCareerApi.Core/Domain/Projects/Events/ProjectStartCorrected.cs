namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectStartCorrected(Guid ProjectId, DateOnly NewStartDate);
