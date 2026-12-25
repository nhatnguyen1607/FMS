using Fms.Teaching.Data;
using Fms.Teaching.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Teaching;

public static class TeachingModule
{
    public static void AddTeaching(this IServiceCollection services)
    {
        services.AddSingleton<TeachingReader>();
        services.AddSingleton<PlanStore>();
        services.AddSingleton<SectionStore>();
        services.AddSingleton<AssignmentStore>();
        services.AddSingleton<HoursKeeper>();
    }

    public static void MapTeaching(this IEndpointRouteBuilder routes)
    {
        routes.MapPlans();
        routes.MapSections();
        routes.MapMyTeaching();
    }
}
