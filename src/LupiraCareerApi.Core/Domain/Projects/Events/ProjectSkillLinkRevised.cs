using LupiraCareerApi.Core.Domain.Skills;

namespace LupiraCareerApi.Core.Domain.Projects.Events;

public sealed record ProjectSkillLinkRevised(Guid ProjectId, Guid SkillId, Intensity Intensity, int? Hours);
