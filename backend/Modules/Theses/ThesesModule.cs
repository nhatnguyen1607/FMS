using Fms.Lecturers.Interfaces;
using Fms.Shared.Interfaces;
using Fms.Theses.Data;
using Fms.Theses.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Theses;

public static class ThesesModule
{
    public static void AddTheses(this IServiceCollection services)
    {
        services.AddSingleton<ThesisReader>();
        services.AddSingleton<IRecordNames, ThesesRecordNames>();
        services.AddSingleton<CouncilReader>();
        services.AddSingleton<ThesisChanges>();
        services.AddSingleton<RegistrationStore>();
        services.AddSingleton<ProgressStore>();
        services.AddSingleton<CouncilStore>();
        services.AddSingleton<ThesisGrader>();
        services.AddSingleton<IRuleFollower>(provider => provider.GetRequiredService<ThesisGrader>());
        services.AddSingleton<IWorkloadSource, ThesisWorkload>();
    }

    public static void MapTheses(this IEndpointRouteBuilder routes)
    {
        routes.MapThesisList();
        routes.MapThesisProgress();
        routes.MapCouncils();
    }
}
