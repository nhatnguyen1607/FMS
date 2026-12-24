using Fms.Faculties.Data;
using Fms.Faculties.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Faculties;

public static class FacultiesModule
{
    public static void AddFaculties(this IServiceCollection services)
    {
        services.AddSingleton<FacultyStore>();
        services.AddSingleton<DepartmentStore>();
    }

    public static void MapFaculties(this IEndpointRouteBuilder routes)
    {
        routes.MapFacultyAdministration();
        routes.MapDepartmentAdministration();
    }

    public static Task<Guid> EnsureSampleDepartmentAsync(IServiceProvider services, Guid facultyId) =>
        services.GetRequiredService<DepartmentStore>().EnsureSampleDepartmentAsync(facultyId);
}
