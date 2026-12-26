using Fms.EOffice.Interfaces;
using Fms.Labs.Data;
using Fms.Labs.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Labs;

public static class LabsModule
{
    public static void AddLabs(this IServiceCollection services)
    {
        services.AddSingleton<LabChanges>();
        services.AddSingleton<LabClashes>();
        services.AddSingleton<IRoomBookings>(services => services.GetRequiredService<LabClashes>());
        services.AddSingleton<LabPage>();
        services.AddSingleton<RoomReader>();
        services.AddSingleton<RoomChanges>();
        services.AddSingleton<EquipmentChanges>();
        services.AddSingleton<BookingReader>();
        services.AddSingleton<BookingChanges>();
        services.AddSingleton<ReportReader>();
        services.AddSingleton<ReportChanges>();
        services.AddSingleton<IRecordNames, LabsRecordNames>();
    }

    public static void MapLabs(this IEndpointRouteBuilder routes) => routes.MapLabEndpoints();
}
