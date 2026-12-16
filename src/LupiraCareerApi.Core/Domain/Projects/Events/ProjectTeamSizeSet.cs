namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectTeamSizeSet(Guid ProjectId, int? TeamSize);
