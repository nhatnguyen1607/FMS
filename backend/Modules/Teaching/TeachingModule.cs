using Fms.Teaching.Data;
using Fms.Teaching.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Teaching;

public static class TeachingModule
{
    public static void AddTeaching(this IServiceCollection services)
    {
        services.AddSingleton<TeachingReader>();
        services.AddSingleton<PlanStore>();
        services.AddSingleton<SectionReceiver>();
        services.AddSingleton<SectionUpdater>();
        services.AddSingleton<AssignmentStore>();
        services.AddSingleton<HoursKeeper>();
    }

    public static Task ReceiveAsync(IServiceProvider services, SchoolDelivery delivery, CancellationToken ct) =>
        services.GetRequiredService<SectionReceiver>().ReceiveAsync(delivery, ct);

    public static void MapTeaching(this IEndpointRouteBuilder routes)
    {
        routes.MapPlans();
        routes.MapSections();
        routes.MapMyTeaching();
    }
}
