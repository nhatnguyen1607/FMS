using Fms.Lecturers.Interfaces;
using Fms.Research.Data;
using Fms.Research.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Research;

public static class ResearchModule
{
    public static void AddResearch(this IServiceCollection services)
    {
        services.AddSingleton<OutputReader>();
        services.AddSingleton<ProposalChanges>();
        services.AddSingleton<StudentProjectReader>();
        services.AddSingleton<StudentProjectChanges>();
        services.AddSingleton<ConferenceReader>();
        services.AddSingleton<ConferenceChanges>();
        services.AddSingleton<IRecordNames, ResearchRecordNames>();
        services.AddSingleton<OutputChanges>();
        services.AddSingleton<DeclarationStore>();
        services.AddSingleton<ReviewStore>();
        services.AddSingleton<IWorkloadSource, ResearchWorkload>();
    }

    public static void MapResearch(this IEndpointRouteBuilder routes)
    {
        routes.MapOutputs();
        routes.MapStudentProjects();
        routes.MapConferences();
    }
}
