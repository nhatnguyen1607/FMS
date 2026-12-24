using Fms.Lecturers.Data;
using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Lecturers.Endpoints;

internal static class ProfileChangeEndpoints
{
    internal static void MapProfileChanges(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/lecturers/{userId:guid}").RequireAuthorization();

        api.MapPut("/titles", async (Guid userId, TitlesInput input, HttpContext http, LecturerDirectory lecturers,
            ProfileStore store, CancellationToken ct) =>
        {
            if (await FindRefusalAsync(http, lecturers, userId, access => access.CanEditTitles, ct) is { } refusal) return refusal;
            if (!input.TryRead(out var titles, out var error)) return Error(400, error);
            await store.ChangeTitlesAsync(userId, titles, GetActor(http), ct);
            return Results.NoContent();
        });

        api.MapPut("/research", async (Guid userId, ResearchInput input, HttpContext http, LecturerDirectory lecturers,
            ProfileStore store, CancellationToken ct) =>
        {
            if (await FindRefusalAsync(http, lecturers, userId, access => access.CanEdit, ct) is { } refusal) return refusal;
            if (!input.TryRead(out var text, out var error)) return Error(400, error);
            await store.ChangeResearchAsync(userId, text, GetActor(http), ct);
            return Results.NoContent();
        });

        api.MapPost("/qualifications", async (Guid userId, QualificationInput input, HttpContext http, LecturerDirectory lecturers,
            ProfileStore store, CancellationToken ct) =>
        {
            if (await FindRefusalAsync(http, lecturers, userId, access => access.CanEdit, ct) is { } refusal) return refusal;
            return await SaveQualificationAsync(input,
                async content => await store.AddQualificationAsync(userId, content, GetActor(http), ct));
        });

        api.MapPut("/qualifications/{id:guid}", async (Guid userId, Guid id, QualificationInput input, HttpContext http,
            LecturerDirectory lecturers, ProfileStore store, CancellationToken ct) =>
        {
            if (await FindRefusalAsync(http, lecturers, userId, access => access.CanEdit, ct) is { } refusal) return refusal;
            return await SaveQualificationAsync(input,
                content => store.ChangeQualificationAsync(userId, id, content, GetActor(http), ct));
        });

        api.MapDelete("/qualifications/{id:guid}", async (Guid userId, Guid id, HttpContext http, LecturerDirectory lecturers,
            ProfileStore store, CancellationToken ct) =>
        {
            if (await FindRefusalAsync(http, lecturers, userId, access => access.CanEdit, ct) is { } refusal) return refusal;
            return await store.DeleteQualificationAsync(userId, id, GetActor(http), ct) ? Results.NoContent() : MissingQualification();
        });
    }

    /// <summary>Returns null when the caller may make the change.</summary>
    private static async Task<IResult?> FindRefusalAsync(HttpContext http, LecturerDirectory lecturers, Guid userId,
        Func<LecturerAccess, bool> allows, CancellationToken ct)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        if (await lecturers.FindAccessAsync(userId, http.Features.Get<ICurrentUser>()!, ct) is not { } access)
            return LecturerDirectoryEndpoints.MissingLecturer();
        return allows(access) ? null : Forbidden();
    }

    private static async Task<IResult> SaveQualificationAsync(QualificationInput input,
        Func<QualificationContent, Task<Qualification?>> save)
    {
        if (!input.TryRead(out var content, out var error)) return Error(400, error);
        try
        {
            return await save(content) is { } qualification ? Results.Ok(qualification) : MissingQualification();
        }
        catch (PostgresException ex) when (ex.ConstraintName == ProfileStore.DuplicateQualification)
        {
            return Error(409, "Văn bằng, chứng chỉ này đã có trong hồ sơ.");
        }
    }

    private static IResult MissingQualification() => Error(404, "Không tìm thấy văn bằng, chứng chỉ.");
}
