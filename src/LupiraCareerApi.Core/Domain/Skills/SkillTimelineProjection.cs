using LupiraCareerApi.Core.Domain.Skills.Events;
using Marten.Events.Aggregation;

namespace LupiraCareerApi.Core.Domain.Skills;

public sealed partial class SkillTimelineProjection : SingleStreamProjection<SkillTimeline, Guid>
{
    public SkillTimeline Create(SkillRegistered e) => new()
    {
        Id = e.SkillId,
        OwnerPrincipalId = e.OwnerPrincipalId,
        Name = e.Name,
        Entries = new List<SkillTimelineEntry>(),
    };

    public void Apply(SkillRenamed e, SkillTimeline t) => t.Name = e.NewName;

    public void Apply(SkillLearned e, SkillTimeline t) =>
        t.Entries.Add(CreateEntry("Learned", e.OccurredOn, e.Context, maturity: e.InitialMaturity));

    public void Apply(SkillLearningRevised e, SkillTimeline t)
    {
        var entry = CreateEntry("Learned", e.OccurredOn, e.Context, maturity: e.InitialMaturity);
        var i = t.Entries.FindIndex(x => x.Kind == "Learned");
        if (i < 0) t.Entries.Add(entry);
        else t.Entries[i] = entry;
    }

    public void Apply(SkillApplied e, SkillTimeline t) =>
        t.Entries.Add(CreateEntry("Applied", e.OccurredOn, e.Context, intensity: e.Intensity));

    public void Apply(SkillDeepened e, SkillTimeline t) =>
        t.Entries.Add(CreateEntry("Deepened", e.OccurredOn, e.Context, maturity: e.ToMaturity, note: e.Note));

    public void Apply(SkillDeepeningRetracted e, SkillTimeline t)
    {
        var i = t.Entries.FindLastIndex(x => x.Kind == "Deepened" && x.OccurredOn == e.DeepenedOn);
        if (i >= 0) t.Entries.RemoveAt(i);
    }

    public void Apply(SkillTaught e, SkillTimeline t) =>
        t.Entries.Add(CreateEntry("Taught", e.OccurredOn, e.Context, note: e.Audience));

    public void Apply(SkillReferenced e, SkillTimeline t) =>
        t.Entries.Add(CreateEntry("Referenced", e.OccurredOn, e.Context, note: e.Note));

    public void Apply(SkillsCombined e, SkillTimeline t)
    {
        if (!e.IsPrimary) return;
        t.Entries.Add(new SkillTimelineEntry
        {
            Kind = "Combined",
            OccurredOn = e.OccurredOn,
            OtherSkillId = e.OtherSkillId,
            ContextKind = e.Context.Kind,
            ContextId = ContextIdFrom(e.Context),
            ContextLabel = e.Context.ExternalLabel,
        });
    }

    private static SkillTimelineEntry CreateEntry(
        string kind,
        DateOnly occurredOn,
        SkillEdgeContext context,
        Intensity? intensity = null,
        Maturity? maturity = null,
        string? note = null) => new()
        {
            Kind = kind,
            OccurredOn = occurredOn,
            ContextKind = context.Kind,
            ContextId = ContextIdFrom(context),
            ContextLabel = context.ExternalLabel,
            Intensity = intensity,
            Maturity = maturity,
            Note = note,
        };

    private static Guid? ContextIdFrom(SkillEdgeContext ctx) => ctx.Kind switch
    {
        SkillContextKind.InEngagement => ctx.EngagementId,
        SkillContextKind.InProject => ctx.ProjectId,
        _ => null,
    };
}
