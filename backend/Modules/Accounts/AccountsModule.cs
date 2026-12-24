using Fms.Accounts.Data;
using Fms.Accounts.Endpoints;
using Fms.Accounts.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Accounts;

public static class AccountsModule
{
    public static void AddAccounts(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddFmsAuthentication(configuration, environment);
        if (!string.IsNullOrWhiteSpace(configuration.GetConnectionString("Fms")))
            services.AddSingleton<AccountStore>();
    }

    public static void MapAccounts(this IEndpointRouteBuilder routes, bool hasDatabase)
    {
        routes.MapFmsAuth();
        if (hasDatabase) routes.MapAdministration();
    }

    public static Task SeedSamplesAsync(IServiceProvider services) =>
        services.GetRequiredService<FmsAuthentication.AuthOptions>().Samples.Length == 0
            ? Task.CompletedTask
            : SampleAccounts.SeedAsync(services);
}
