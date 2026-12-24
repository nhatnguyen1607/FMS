using Fms.Faculties.Data;
using Fms.Faculties.Endpoints;
using Fms.Faculties.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Faculties;

public static class FacultiesModule
{
    public static void AddFaculties(this IServiceCollection services)
    {
        services.AddSingleton<FacultyStore>();
        services.AddSingleton<IFacultyDirectory>(services => services.GetRequiredService<FacultyStore>());
    }

    public static void MapFaculties(this IEndpointRouteBuilder routes) => routes.MapFacultyAdministration();
}
