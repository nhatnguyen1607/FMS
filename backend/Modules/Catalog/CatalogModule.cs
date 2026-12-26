using Fms.Catalog.Data;
using Fms.Catalog.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Catalog;

public static class CatalogModule
{
    public static void AddCatalog(this IServiceCollection services)
    {
        services.AddSingleton<SemesterStore>();
        services.AddSingleton<IRecordNames, CatalogRecordNames>();
        services.AddSingleton<CourseStore>();
        services.AddSingleton<ProgramStore>();
        services.AddSingleton<CatalogReceiver>();
        services.AddSingleton<CurriculumReceiver>();
        services.AddSingleton<StudentClassReceiver>();
    }

    public static Task ReceiveAsync(IServiceProvider services, SchoolDelivery delivery, CancellationToken ct) =>
        services.GetRequiredService<CatalogReceiver>().ReceiveAsync(delivery, ct);

    public static void MapCatalog(this IEndpointRouteBuilder routes)
    {
        routes.MapSemesters();
        routes.MapCourses();
        routes.MapPrograms();
    }
}
