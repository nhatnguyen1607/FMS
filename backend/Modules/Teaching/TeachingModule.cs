using Fms.Lecturers.Interfaces;
using Fms.Teaching.Data;
using Fms.Teaching.Endpoints;
using Fms.Teaching.Interfaces;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Teaching;

public static class TeachingModule
{
    public static void AddTeaching(this IServiceCollection services)
    {
        services.AddSingleton<TeachingReader>();
        services.AddSingleton<IRecordNames, TeachingRecordNames>();
        services.AddSingleton<PlanStore>();
        services.AddSingleton<SectionReceiver>();
        services.AddSingleton<SectionUpdater>();
        services.AddSingleton<AssignmentStore>();
        services.AddSingleton<HoursKeeper>();
        services.AddSingleton<ITaughtCourses, TaughtCourses>();
        services.AddSingleton<ILecturerTimetable, LecturerTimetable>();
        services.AddSingleton<TeachingWorkload>();
        services.AddSingleton<IWorkloadSource>(provider => provider.GetRequiredService<TeachingWorkload>());
        services.AddSingleton<IRuleFollower>(provider => provider.GetRequiredService<TeachingWorkload>());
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
