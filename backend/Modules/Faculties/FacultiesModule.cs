using Fms.Faculties.Data;
using Fms.Faculties.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Faculties;

public static class FacultiesModule
{
    public static void AddFaculties(this IServiceCollection services) => services.AddSingleton<FacultyStore>();

    public static void MapFaculties(this IEndpointRouteBuilder routes) => routes.MapFacultyAdministration();

    public static Task<Guid> EnsureSampleDepartmentAsync(IServiceProvider services, Guid facultyId) =>
        services.GetRequiredService<FacultyStore>().EnsureSampleDepartmentAsync(facultyId);
}
