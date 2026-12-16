using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Domain.Engagements.Events;

public sealed record EngagementSkillLinkRevised(Guid EngagementId, Guid SkillId, Intensity Intensity);
