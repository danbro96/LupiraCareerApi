using Lupira.Hosting.Problems;
using Lupira.Identity.Marten.AspNetCore;
using LupiraCareerApi.Core.Application;
using LupiraCareerApi.Core.Dtos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LupiraCareerApi.Handlers;

public sealed class ProjectsHandler(CurrentUser user, ProjectService projects, ArtifactService artifacts, MediaService media)
{
    public async Task<Results<Ok<List<ProjectDto>>, ProblemHttpResult, UnauthorizedHttpResult>> ListAsync(Guid? engagementId, CancellationToken ct) =>
        OpResultMap.OkProblem(await projects.ListAsync((await user.GetAsync(ct)).Id, engagementId, ct));

    public async Task<Results<Ok<ProjectDto>, ProblemHttpResult, UnauthorizedHttpResult>> CreateAsync(CreateProjectRequest body, CancellationToken ct) =>
        OpResultMap.OkProblem(await projects.CreateAsync((await user.GetAsync(ct)).Id, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> GetAsync(Guid id, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.GetAsync((await user.GetAsync(ct)).Id, id, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> UpdateAsync(Guid id, UpdateProjectRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.UpdateAsync((await user.GetAsync(ct)).Id, id, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> ShipAsync(Guid id, ShipProjectRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.ShipAsync((await user.GetAsync(ct)).Id, id, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> ShelveAsync(Guid id, ShelveProjectRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.ShelveAsync((await user.GetAsync(ct)).Id, id, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> ArchiveAsync(Guid id, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.ArchiveAsync((await user.GetAsync(ct)).Id, id, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> ReopenAsync(Guid id, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.ReopenAsync((await user.GetAsync(ct)).Id, id, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> AttachEngagementAsync(Guid id, AttachEngagementRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.AttachToEngagementAsync((await user.GetAsync(ct)).Id, id, body.EngagementId, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> DetachEngagementAsync(Guid id, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.DetachFromEngagementAsync((await user.GetAsync(ct)).Id, id, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> AttachSkillAsync(Guid id, Guid skillId, ProjectSkillLinkRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.AttachSkillAsync((await user.GetAsync(ct)).Id, id, skillId, body, ct));

    public async Task<Results<Ok<ProjectSkillsResultDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> SetSkillsAsync(Guid id, SetProjectSkillsRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.SetSkillsAsync((await user.GetAsync(ct)).Id, id, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> DetachSkillAsync(Guid id, Guid skillId, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.DetachSkillAsync((await user.GetAsync(ct)).Id, id, skillId, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> RecordMilestoneAsync(Guid id, ProjectMilestoneRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.RecordMilestoneAsync((await user.GetAsync(ct)).Id, id, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> ReviseMilestoneAsync(Guid id, Guid milestoneId, ProjectMilestoneRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.ReviseMilestoneAsync((await user.GetAsync(ct)).Id, id, milestoneId, body, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> RemoveMilestoneAsync(Guid id, Guid milestoneId, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.RemoveMilestoneAsync((await user.GetAsync(ct)).Id, id, milestoneId, ct));

    public async Task<Results<Ok<List<ArtifactDto>>, ProblemHttpResult, UnauthorizedHttpResult>> ArtifactsAsync(Guid id, CancellationToken ct) =>
        OpResultMap.OkProblem(await artifacts.ForProjectAsync((await user.GetAsync(ct)).Id, id, ct));

    public async Task<Results<Ok<List<MediaDto>>, ProblemHttpResult, UnauthorizedHttpResult>> MediaAsync(Guid id, CancellationToken ct) =>
        OpResultMap.OkProblem(await media.ForProjectAsync((await user.GetAsync(ct)).Id, id, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> SetPublishedAsync(Guid id, bool published, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.SetPublishedAsync((await user.GetAsync(ct)).Id, id, published, ct));

    public async Task<Results<Ok<ProjectDto>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> SetProminenceAsync(Guid id, SetProminenceRequest body, CancellationToken ct) =>
        OpResultMap.OkNotFoundProblem(await projects.SetProminenceAsync((await user.GetAsync(ct)).Id, id, body.Prominence, ct));
}
