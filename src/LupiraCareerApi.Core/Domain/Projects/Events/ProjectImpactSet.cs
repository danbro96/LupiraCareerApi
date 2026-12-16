namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectImpactSet(Guid ProjectId, IReadOnlyList<ImpactFigure> Figures);
