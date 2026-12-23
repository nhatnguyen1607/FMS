using Fms.Api.Features.Auth;
using Fms.Api.Features.Dashboard;
using Fms.Api.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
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
builder.Services.AddFmsAuthentication(builder.Configuration, builder.Environment);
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
    builder.Services.AddSingleton<AccountStore>();
    builder.Services.AddSingleton<DashboardStore>();
    checks.AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
}

var app = builder.Build();
if (seedFile is not null && (!app.Environment.IsDevelopment() || string.IsNullOrWhiteSpace(postgres) ||
    new Npgsql.NpgsqlConnectionStringBuilder(postgres).Host is not ("localhost" or "127.0.0.1" or "::1")))
    throw new InvalidOperationException("Chỉ quản lý mật khẩu mẫu trong Development trên PostgreSQL local.");
if (app.Services.GetService<AccountStore>() is { } store) await store.InitializeAsync(CancellationToken.None);
if (seedFile is not null)
{
    await SampleAccounts.SeedAsync(app.Services.GetRequiredService<Npgsql.NpgsqlDataSource>(),
        app.Services.GetRequiredService<IPasswordHasher<Account>>(), seedFile, resetPasswords);
    return;
}
if (app.Services.GetService<Npgsql.NpgsqlDataSource>() is { } database) await DashboardSchema.InitializeAsync(database);
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/api/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapFmsAuth();
if (!string.IsNullOrWhiteSpace(postgres))
{
    app.MapAdministration();
    app.MapScopedDashboard();
}

app.Run();
