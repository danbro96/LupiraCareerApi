namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectNarrated(Guid ProjectId, string? Narrative);
