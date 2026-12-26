using Fms.EOffice.Data;
using Fms.EOffice.Endpoints;
using Fms.EOffice.Interfaces;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.EOffice;

public static class EOfficeModule
{
    public static void AddEOffice(this IServiceCollection services)
    {
        services.AddSingleton<RequestReader>();
        services.AddSingleton<RequestList>();
        services.AddSingleton<RequestChanges>();
        services.AddSingleton<ClassChanges>();
        services.AddSingleton<SchoolClassDay>();
        services.AddSingleton<IClassDay>(services => services.GetRequiredService<SchoolClassDay>());
        services.AddSingleton<ClassChangeClashes>();
        services.AddSingleton<RequestStore>();
        services.AddSingleton<RequestDecisions>();
        services.AddSingleton<RequestCancellations>();
        services.AddSingleton<AbsenceReader>();
        services.AddSingleton<DelegationStore>();
        services.AddSingleton<IRoleRevocation, DelegationRevocation>();
        services.AddSingleton<IDelegatedRoles, ActingDeans>();
        services.AddSingleton<ILateHistory, DelegationExpiry>();
        services.AddSingleton<IRecordNames, EOfficeRecordNames>();
    }

    public static void MapEOffice(this IEndpointRouteBuilder routes) => routes.MapEOfficeEndpoints();
}
