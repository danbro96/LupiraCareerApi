using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Handlers;

namespace LupiraCareerApi.Endpoints;

public static class EngagementsEndpoints
{
    public static IEndpointRouteBuilder MapEngagements(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/engagements").RequireAuthorization("ApiPolicy").WithTags("Engagements");

        g.MapGet(string.Empty, (EngagementsHandler h, CancellationToken ct) => h.ListAsync(ct))
            .WithName("ListEngagements");
        g.MapPost(string.Empty, (EngagementsHandler h, CreateEngagementRequest body, CancellationToken ct) => h.CreateAsync(body, ct))
            .WithName("CreateEngagement");
        g.MapGet("{id:guid}", (EngagementsHandler h, Guid id, CancellationToken ct) => h.GetAsync(id, ct))
            .WithName("GetEngagement");
        g.MapPatch("{id:guid}", (EngagementsHandler h, Guid id, UpdateEngagementRequest body, CancellationToken ct) => h.UpdateAsync(id, body, ct))
            .WithName("UpdateEngagement");
        g.MapDelete("{id:guid}", (EngagementsHandler h, Guid id, CancellationToken ct) => h.DiscardAsync(id, ct))
            .WithName("DiscardEngagement");

        g.MapPost("{id:guid}/publish", (EngagementsHandler h, Guid id, CancellationToken ct) => h.SetPublishedAsync(id, true, ct))
            .WithName("PublishEngagement");
        g.MapPost("{id:guid}/unpublish", (EngagementsHandler h, Guid id, CancellationToken ct) => h.SetPublishedAsync(id, false, ct))
            .WithName("UnpublishEngagement");
        g.MapPut("{id:guid}/prominence", (EngagementsHandler h, Guid id, SetProminenceRequest body, CancellationToken ct) => h.SetProminenceAsync(id, body, ct))
            .WithName("SetEngagementProminence");

        g.MapPost("{id:guid}/titles", (EngagementsHandler h, Guid id, AssumeTitleRequest body, CancellationToken ct) => h.AssumeTitleAsync(id, body, ct))
            .WithName("AssumeEngagementTitle");
        g.MapPatch("{id:guid}/titles/{titleId:guid}", (EngagementsHandler h, Guid id, Guid titleId, UpdateTitleRequest body, CancellationToken ct) => h.UpdateTitleAsync(id, titleId, body, ct))
            .WithName("UpdateEngagementTitle");

        g.MapPut("{id:guid}/skills/{skillId:guid}", (EngagementsHandler h, Guid id, Guid skillId, EngagementSkillLinkRequest body, CancellationToken ct) => h.AttachSkillAsync(id, skillId, body, ct))
            .WithName("AttachEngagementSkill");
        g.MapDelete("{id:guid}/skills/{skillId:guid}", (EngagementsHandler h, Guid id, Guid skillId, CancellationToken ct) => h.DetachSkillAsync(id, skillId, ct))
            .WithName("DetachEngagementSkill");

        return app;
    }
}
