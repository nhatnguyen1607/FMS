using Fms.Accounts.Data;
using Fms.Accounts.Endpoints;
using Fms.Accounts.Interfaces;
using Fms.Accounts.Models;
using Fms.Accounts.Services;
using Fms.Faculties.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Accounts;

public static class AccountsModule
{
    public static void AddAccounts(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddFmsAuthentication(configuration, environment);
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Fms"))) return;
        services.AddSingleton<AccountStore>();
        services.AddSingleton<IAccountDirectory>(services => services.GetRequiredService<AccountStore>());
        services.AddSingleton<IFacultyUsage, AssignmentFacultyUsage>();
    }

    public static void MapAccounts(this IEndpointRouteBuilder routes, bool hasDatabase)
    {
        routes.MapFmsAuth();
        if (hasDatabase) routes.MapAdministration();
    }

    public static Task SeedSamplesAsync(IServiceProvider services, string file, bool resetPasswords) =>
        SampleAccounts.SeedAsync(services.GetRequiredService<NpgsqlDataSource>(),
            services.GetRequiredService<IPasswordHasher<Account>>(), services.GetRequiredService<IFacultyDirectory>(), file, resetPasswords);
}
