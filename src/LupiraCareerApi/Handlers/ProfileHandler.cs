using Lupira.Hosting.Problems;
using Lupira.Identity.Marten.AspNetCore;
using LupiraCareerApi.Core.Application;
using LupiraCareerApi.Core.Dtos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LupiraCareerApi.Handlers;

public sealed class ProfileHandler(CurrentUser user, ProfileService profiles)
{
    public async Task<Results<Ok<ProfileDto>, ProblemHttpResult, UnauthorizedHttpResult>> GetAsync(CancellationToken ct) =>
        OpResultMap.OkProblem(await profiles.GetAsync((await user.GetAsync(ct)).Id, ct));

    public async Task<Results<Ok<ProfileDto>, ProblemHttpResult, UnauthorizedHttpResult>> UpsertAsync(UpdateProfileRequest body, CancellationToken ct) =>
        OpResultMap.OkProblem(await profiles.UpsertAsync((await user.GetAsync(ct)).Id, body, ct));

    public async Task<Results<Ok<ProfileDto>, ProblemHttpResult, UnauthorizedHttpResult>> ReviseAsync(ReviseProfileRequest body, CancellationToken ct) =>
        OpResultMap.OkProblem(await profiles.ReviseAsync((await user.GetAsync(ct)).Id, body, ct));
}
