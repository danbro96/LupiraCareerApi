using LupiraCareerApi.Core.Domain.Skills.Events;
using Marten.Events.Aggregation;

namespace LupiraCareerApi.Core.Domain.Skills;

public sealed partial class SkillMaturityProjection : SingleStreamProjection<SkillMaturity, Guid>
{
    public SkillMaturity Create(SkillRegistered e) => new()
    {
        Id = e.SkillId,
        OwnerPrincipalId = e.OwnerPrincipalId,
        Current = Maturity.Aware,
        Trajectory = new(),
    };

    public void Apply(SkillLearned e, SkillMaturity m)
    {
        m.Current = e.InitialMaturity;
        m.Trajectory.Add(new()
        {
            OccurredOn = e.OccurredOn,
            Maturity = e.InitialMaturity,
            Reason = "Learned",
        });
    }

    public void Apply(SkillLearningRevised e, SkillMaturity m)
    {
        m.Current = e.InitialMaturity;
        var point = new SkillMaturityPoint { OccurredOn = e.OccurredOn, Maturity = e.InitialMaturity, Reason = "Learned" };
        var i = m.Trajectory.FindIndex(p => p.Reason == "Learned");
        if (i < 0) m.Trajectory.Insert(0, point);
        else m.Trajectory[i] = point;
    }

    public void Apply(SkillDeepened e, SkillMaturity m)
    {
        m.Current = e.ToMaturity;
        m.Trajectory.Add(new()
        {
            OccurredOn = e.OccurredOn,
            Maturity = e.ToMaturity,
            Reason = e.Note,
        });
    }

    public void Apply(SkillDeepeningRetracted e, SkillMaturity m)
    {
        m.Current = e.FromMaturity;
        var i = m.Trajectory.FindLastIndex(p => p.OccurredOn == e.DeepenedOn && p.Maturity == e.ToMaturity);
        if (i >= 0) m.Trajectory.RemoveAt(i);
    }
}
