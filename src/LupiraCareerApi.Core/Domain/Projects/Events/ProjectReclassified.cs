namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectReclassified(Guid ProjectId, ProjectKind NewKind);
