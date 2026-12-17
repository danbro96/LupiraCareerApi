using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Handlers;

namespace LupiraCareerApi.Endpoints;

public static class ProjectsEndpoints
{
    public static IEndpointRouteBuilder MapProjects(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/projects").RequireAuthorization("ApiPolicy").WithTags("Projects");

        g.MapGet(string.Empty, (ProjectsHandler h, Guid? engagementId, CancellationToken ct) => h.ListAsync(engagementId, ct))
            .WithName("ListProjects");
        g.MapPost(string.Empty, (ProjectsHandler h, CreateProjectRequest body, CancellationToken ct) => h.CreateAsync(body, ct))
            .WithName("CreateProject");
        g.MapGet("{id:guid}", (ProjectsHandler h, Guid id, CancellationToken ct) => h.GetAsync(id, ct))
            .WithName("GetProject");
        g.MapPatch("{id:guid}", (ProjectsHandler h, Guid id, UpdateProjectRequest body, CancellationToken ct) => h.UpdateAsync(id, body, ct))
            .WithName("UpdateProject");

        g.MapPost("{id:guid}/ship", (ProjectsHandler h, Guid id, ShipProjectRequest body, CancellationToken ct) => h.ShipAsync(id, body, ct))
            .WithName("ShipProject");
        g.MapPost("{id:guid}/shelve", (ProjectsHandler h, Guid id, ShelveProjectRequest body, CancellationToken ct) => h.ShelveAsync(id, body, ct))
            .WithName("ShelveProject");
        g.MapPost("{id:guid}/archive", (ProjectsHandler h, Guid id, CancellationToken ct) => h.ArchiveAsync(id, ct))
            .WithName("ArchiveProject");
        g.MapPost("{id:guid}/reopen", (ProjectsHandler h, Guid id, CancellationToken ct) => h.ReopenAsync(id, ct))
            .WithName("ReopenProject");

        g.MapPost("{id:guid}/publish", (ProjectsHandler h, Guid id, CancellationToken ct) => h.SetPublishedAsync(id, true, ct))
            .WithName("PublishProject");
        g.MapPost("{id:guid}/unpublish", (ProjectsHandler h, Guid id, CancellationToken ct) => h.SetPublishedAsync(id, false, ct))
            .WithName("UnpublishProject");
        g.MapPut("{id:guid}/prominence", (ProjectsHandler h, Guid id, SetProminenceRequest body, CancellationToken ct) => h.SetProminenceAsync(id, body, ct))
            .WithName("SetProjectProminence");

        g.MapPut("{id:guid}/engagement", (ProjectsHandler h, Guid id, AttachEngagementRequest body, CancellationToken ct) => h.AttachEngagementAsync(id, body, ct))
            .WithName("AttachProjectEngagement");
        g.MapDelete("{id:guid}/engagement", (ProjectsHandler h, Guid id, CancellationToken ct) => h.DetachEngagementAsync(id, ct))
            .WithName("DetachProjectEngagement");

        g.MapPut("{id:guid}/skills", (ProjectsHandler h, Guid id, SetProjectSkillsRequest body, CancellationToken ct) => h.SetSkillsAsync(id, body, ct))
            .WithName("SetProjectSkills");
        g.MapPut("{id:guid}/skills/{skillId:guid}", (ProjectsHandler h, Guid id, Guid skillId, ProjectSkillLinkRequest body, CancellationToken ct) => h.AttachSkillAsync(id, skillId, body, ct))
            .WithName("AttachProjectSkill");
        g.MapDelete("{id:guid}/skills/{skillId:guid}", (ProjectsHandler h, Guid id, Guid skillId, CancellationToken ct) => h.DetachSkillAsync(id, skillId, ct))
            .WithName("DetachProjectSkill");

        g.MapPost("{id:guid}/milestones", (ProjectsHandler h, Guid id, ProjectMilestoneRequest body, CancellationToken ct) => h.RecordMilestoneAsync(id, body, ct))
            .WithName("RecordProjectMilestone");
        g.MapPut("{id:guid}/milestones/{milestoneId:guid}", (ProjectsHandler h, Guid id, Guid milestoneId, ProjectMilestoneRequest body, CancellationToken ct) => h.ReviseMilestoneAsync(id, milestoneId, body, ct))
            .WithName("ReviseProjectMilestone");
        g.MapDelete("{id:guid}/milestones/{milestoneId:guid}", (ProjectsHandler h, Guid id, Guid milestoneId, CancellationToken ct) => h.RemoveMilestoneAsync(id, milestoneId, ct))
            .WithName("RemoveProjectMilestone");

        g.MapGet("{id:guid}/artifacts", (ProjectsHandler h, Guid id, CancellationToken ct) => h.ArtifactsAsync(id, ct))
            .WithName("ListProjectArtifacts");
        g.MapGet("{id:guid}/media", (ProjectsHandler h, Guid id, CancellationToken ct) => h.MediaAsync(id, ct))
            .WithName("ListProjectMedia");

        return app;
    }
}
