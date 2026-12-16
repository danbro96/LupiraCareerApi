using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectSkillAttached(Guid ProjectId, Guid SkillId, DateOnly? AttachedOn, Intensity Intensity, int? Hours);
