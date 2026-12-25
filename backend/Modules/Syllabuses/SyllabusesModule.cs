using Fms.Shared.Interfaces;
using Fms.Syllabuses.Data;
using Fms.Syllabuses.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Syllabuses;

public static class SyllabusesModule
{
    public static void AddSyllabuses(this IServiceCollection services)
    {
        services.AddSingleton<SyllabusReader>();
        services.AddSingleton<IRecordNames, SyllabusesRecordNames>();
        services.AddSingleton<SyllabusChanges>();
        services.AddSingleton<DraftStore>();
        services.AddSingleton<ReviewStore>();
    }

    public static void MapSyllabuses(this IEndpointRouteBuilder routes) => SyllabusEndpoints.MapSyllabuses(routes);
}
