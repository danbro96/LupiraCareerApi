namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectAudienceSet(Guid ProjectId, ProjectAudience Audience);
