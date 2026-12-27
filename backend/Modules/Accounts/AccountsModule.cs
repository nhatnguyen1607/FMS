using Fms.Accounts.Data;
using Fms.Accounts.Endpoints;
using Fms.Accounts.Services;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Hosting;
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
        if (!string.IsNullOrWhiteSpace(configuration.GetConnectionString("Fms")))
        {
            services.AddSingleton<IAuditLog, AuditLog>();
            services.AddSingleton<IRecordNames, AccountsRecordNames>();
            services.AddSingleton<AccountStore>();
            services.AddSingleton<AccessStore>();
            services.AddSingleton<UserDirectory>();
            services.AddSingleton<AuditReader>();
            services.AddSingleton<AuditNames>();
            services.AddSingleton<PeopleReceiver>();
            services.AddSingleton<DeliveryLog>();
        }
    }

    public static void MapAccounts(this IEndpointRouteBuilder routes, bool hasDatabase)
    {
        routes.MapFmsAuth();
        if (hasDatabase)
        {
            routes.MapAdministration();
            routes.MapAuditLogs();
            routes.MapSchoolData();
        }
    }

    public static Task ReceiveAsync(IServiceProvider services, SchoolDelivery delivery, CancellationToken ct) =>
        services.GetRequiredService<PeopleReceiver>().ReceiveAsync(delivery, ct);

    /// <summary>Writes what came of a load into the action history.</summary>
    public static Task RecordDeliveryAsync(IServiceProvider services, NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor,
        SchoolDataOutcome outcome, CancellationToken ct) =>
        services.GetRequiredService<DeliveryLog>().RecordAsync(connection, transaction, actor, outcome, ct);

    /// <summary>Gives Admin to the person named by <c>Auth:FirstAdminEmail</c> while the database has no Admin.</summary>
    public static Task EnsureFirstAdminAsync(IServiceProvider services) => FirstAdmin.EnsureAsync(services);

    public static Task SeedSamplesAsync(IServiceProvider services) =>
        services.GetRequiredService<FmsAuthentication.AuthOptions>().Samples.Length == 0
            ? Task.CompletedTask
            : SampleAccounts.SeedAsync(services);
}
