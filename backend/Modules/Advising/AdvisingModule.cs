using Fms.Advising.Data;
using Fms.Advising.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Advising;

public static class AdvisingModule
{
    public static void AddAdvising(this IServiceCollection services)
    {
        services.AddSingleton<AdvisingPage>();
        services.AddSingleton<ClassReader>();
        services.AddSingleton<StudentReader>();
        services.AddSingleton<ScholarshipReader>();
        services.AddSingleton<GradeReader>();
        services.AddSingleton<EntryReader>();
        services.AddSingleton<EntryChanges>();
        services.AddSingleton<AdviserReceiver>();
        services.AddSingleton<ResultReceiver>();
        services.AddSingleton<AdvisingReceiver>();
        services.AddSingleton<IRecordNames, AdvisingRecordNames>();
        services.AddSingleton<INotificationRights, WarningMessageRights>();
    }

    public static void MapAdvising(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/advising").RequireAuthorization();
        api.MapOverview();
        api.MapEntries();
    }

    public static Task ReceiveAsync(IServiceProvider services, SchoolDelivery delivery, CancellationToken ct) =>
        services.GetRequiredService<AdvisingReceiver>().ReceiveAsync(delivery, ct);
}
