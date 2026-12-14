using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectProminenceSet(Guid ProjectId, Prominence Prominence);
