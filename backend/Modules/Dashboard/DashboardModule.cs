using Fms.Dashboard.Data;
using Fms.Dashboard.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Dashboard;

public static class DashboardModule
{
    public static void AddDashboard(this IServiceCollection services) => services.AddSingleton<DashboardStore>();

    public static void MapDashboard(this IEndpointRouteBuilder routes) => routes.MapScopedDashboard();
}
