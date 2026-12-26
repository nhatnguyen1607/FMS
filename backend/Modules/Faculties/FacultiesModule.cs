using Fms.Faculties.Data;
using Fms.Faculties.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Faculties;

public static class FacultiesModule
{
    public static void AddFaculties(this IServiceCollection services)
    {
        services.AddSingleton<FacultyStore>();
        services.AddSingleton<IRecordNames, FacultiesRecordNames>();
        services.AddSingleton<DepartmentStore>();
        services.AddSingleton<FacultyReceiver>();
    }

    public static void MapFaculties(this IEndpointRouteBuilder routes) => routes.MapFacultyAdministration();

    public static Task ReceiveAsync(IServiceProvider services, SchoolDelivery delivery, CancellationToken ct) =>
        services.GetRequiredService<FacultyReceiver>().ReceiveAsync(delivery, ct);

    public static Task<Guid> EnsureSampleDepartmentAsync(IServiceProvider services, Guid facultyId) =>
        services.GetRequiredService<DepartmentStore>().EnsureSampleDepartmentAsync(facultyId);
}
