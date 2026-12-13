using LupiraCareerApi.Core.Dtos;
using LupiraCareerApi.Handlers;

namespace LupiraCareerApi.Endpoints;

public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfile(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/profile").RequireAuthorization("ApiPolicy").WithTags("Profile");

        g.MapGet(string.Empty, (ProfileHandler h, CancellationToken ct) => h.GetAsync(ct))
            .WithSummary("The caller's profile (an empty shell if none exists yet).")
            .WithName("GetProfile");

        g.MapPut(string.Empty, (ProfileHandler h, UpdateProfileRequest body, CancellationToken ct) => h.UpsertAsync(body, ct))
            .WithSummary("Create or replace the caller's profile.")
            .WithName("UpsertProfile");

        g.MapPatch(string.Empty, (ProfileHandler h, ReviseProfileRequest body, CancellationToken ct) => h.ReviseAsync(body, ct))
            .WithSummary("Change only the given profile fields; an empty value clears one. Publication is unchanged.")
            .WithName("ReviseProfile");

        return app;
    }
}
