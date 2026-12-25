using Fms.Lecturers.Data;
using Fms.Lecturers.Endpoints;
using Fms.Lecturers.Interfaces;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Lecturers;

public static class LecturersModule
{
    public static void AddLecturers(this IServiceCollection services)
    {
        services.AddSingleton<LecturerDirectory>();
        services.AddSingleton<IRecordNames, LecturersRecordNames>();
        services.AddSingleton<ProfileStore>();
        services.AddSingleton<TitleReceiver>();
        services.AddSingleton<ITeachingStandards, TeachingStandards>();
        services.AddSingleton<IFacultyLimits, FacultyLimits>();
        services.AddSingleton<IClosedYears, ClosedYears>();
        services.AddSingleton<QuotaReceiver>();
        services.AddSingleton<RuleStore>();
        services.AddSingleton<WorkloadReader>();
        services.AddSingleton<WorkloadStore>();
    }

    public static async Task ReceiveAsync(IServiceProvider services, SchoolDelivery delivery, CancellationToken ct)
    {
        await services.GetRequiredService<TitleReceiver>().ReceiveAsync(delivery, ct);
        await services.GetRequiredService<QuotaReceiver>().ReceiveAsync(delivery, ct);
    }

    public static void MapLecturers(this IEndpointRouteBuilder routes)
    {
        routes.MapLecturerDirectory();
        routes.MapProfileChanges();
        routes.MapFacultyRules();
        routes.MapWorkloads();
    }
}
