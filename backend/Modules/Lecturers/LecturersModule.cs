using Fms.Lecturers.Data;
using Fms.Lecturers.Endpoints;
using Fms.Lecturers.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Lecturers;

public static class LecturersModule
{
    public static void AddLecturers(this IServiceCollection services)
    {
        services.AddSingleton<LecturerDirectory>();
        services.AddSingleton<ProfileStore>();
        services.AddSingleton<ITeachingStandards, TeachingStandards>();
    }

    public static void MapLecturers(this IEndpointRouteBuilder routes)
    {
        routes.MapLecturerDirectory();
        routes.MapProfileChanges();
    }
}
