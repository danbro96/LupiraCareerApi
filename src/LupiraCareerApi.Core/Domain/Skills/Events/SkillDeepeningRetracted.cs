namespace LupiraCareerApi.Core.Domain.Skills.Events;

public sealed record SkillDeepeningRetracted(
    Guid SkillId,
    DateOnly DeepenedOn,
    Maturity FromMaturity,
    Maturity ToMaturity);
