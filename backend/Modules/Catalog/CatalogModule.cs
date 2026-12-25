using Fms.Catalog.Data;
using Fms.Catalog.Endpoints;
using Fms.Catalog.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Catalog;

public static class CatalogModule
{
    public static void AddCatalog(this IServiceCollection services)
    {
        services.AddSingleton<ISemesterSource, ConfiguredSemesters>();
        services.AddSingleton<SemesterStore>();
        services.AddSingleton<CourseStore>();
    }

    public static Task ReceiveSemestersAsync(IServiceProvider services) =>
        services.GetRequiredService<SemesterStore>().ReceiveAsync(CancellationToken.None);

    public static void MapCatalog(this IEndpointRouteBuilder routes)
    {
        routes.MapSemesters();
        routes.MapCourses();
    }
}
