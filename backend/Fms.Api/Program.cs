using Fms.Accounts;
using Fms.Dashboard;
using Fms.Faculties;
using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using System.Threading.RateLimiting;

var resetPasswords = args is ["--reset-local-passwords", _];
var seedFile = args is ["--seed-local-accounts" or "--reset-local-passwords", var output] ? output : null;
var builder = WebApplication.CreateBuilder(seedFile is null ? args : []);
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true)
        .AddUserSecrets<Program>(optional: true).AddEnvironmentVariables();
    if (seedFile is null && args.Length > 0) builder.Configuration.AddCommandLine(args);
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
}
builder.Services.AddProblemDetails();
builder.Services.AddAccounts(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
});

var checks = builder.Services.AddHealthChecks();
var postgres = builder.Configuration.GetConnectionString("Fms");
if (!string.IsNullOrWhiteSpace(postgres))
{
    builder.Services.AddSingleton(_ => Npgsql.NpgsqlDataSource.Create(postgres));
    builder.Services.AddFaculties();
    builder.Services.AddDashboard();
    checks.AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
}

var app = builder.Build();
if (seedFile is not null && (!app.Environment.IsDevelopment() || string.IsNullOrWhiteSpace(postgres) ||
    new Npgsql.NpgsqlConnectionStringBuilder(postgres).Host is not ("localhost" or "127.0.0.1" or "::1")))
    throw new InvalidOperationException("Chỉ quản lý mật khẩu mẫu trong Development trên PostgreSQL local.");
if (app.Services.GetService<Npgsql.NpgsqlDataSource>() is { } database)
    await DatabaseMigrator.ApplyAsync(database, typeof(AccountsModule).Assembly, typeof(FacultiesModule).Assembly, typeof(DashboardModule).Assembly);
if (seedFile is not null)
{
    await AccountsModule.SeedSamplesAsync(app.Services, seedFile, resetPasswords);
    return;
}
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/api/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapAccounts(!string.IsNullOrWhiteSpace(postgres));
if (!string.IsNullOrWhiteSpace(postgres))
{
    app.MapFaculties();
    app.MapDashboard();
}

app.Run();
