using System.Text;
using System.Threading.RateLimiting;
using Fms.Accounts;
using Fms.Advising;
using Fms.Catalog;
using Fms.EOffice;
using Fms.Faculties;
using Fms.Files;
using Fms.Labs;
using Fms.Lecturers;
using Fms.Notifications;
using Fms.Research;
using Fms.Syllabuses;
using Fms.Teaching;
using Fms.Theses;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Api;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Npgsql;

// The messages about the data of the offices are Vietnamese. Windows would write them with an old code page.
Console.OutputEncoding = Encoding.UTF8;
var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true)
        .AddUserSecrets<Program>(optional: true).AddEnvironmentVariables();
    if (args.Length > 0) builder.Configuration.AddCommandLine(args);
}
builder.AddTrustedProxy();
builder.AddSessionKeys();
builder.Services.AddProblemDetails();
// Development would otherwise answer 500 to a body that cannot be read.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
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
var hasDatabase = !string.IsNullOrWhiteSpace(postgres);
if (hasDatabase)
{
    builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(ServerSettings.LimitConnections(postgres!)));
    builder.Services.AddSingleton<ISchoolDataSource, SchoolDataFiles>();
    builder.Services.AddSingleton<SchoolDataReceiver>();
    builder.Services.AddSingleton<ISchoolDataReceiver>(services => services.GetRequiredService<SchoolDataReceiver>());
    builder.Services.AddSingleton<RecordNameLookup>();
    builder.Services.AddFaculties();
    builder.Services.AddLecturers();
    builder.Services.AddCatalog();
    builder.Services.AddNotifications();
    builder.Services.AddTeaching();
    builder.Services.AddFiles();
    builder.Services.AddTheses();
    builder.Services.AddResearch();
    builder.Services.AddSyllabuses();
    builder.Services.AddEOffice();
    builder.Services.AddLabs();
    builder.Services.AddAdvising();
    checks.AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
}

var app = builder.Build();
if (app.Services.GetService<NpgsqlDataSource>() is { } database)
{
    await DatabaseMigrator.ApplyAsync(database, typeof(AccountsModule).Assembly, typeof(FacultiesModule).Assembly,
        typeof(LecturersModule).Assembly, typeof(CatalogModule).Assembly, typeof(FilesModule).Assembly,
        typeof(NotificationsModule).Assembly, typeof(TeachingModule).Assembly, typeof(ThesesModule).Assembly,
        typeof(ResearchModule).Assembly, typeof(SyllabusesModule).Assembly,
        typeof(EOfficeModule).Assembly, typeof(LabsModule).Assembly, typeof(AdvisingModule).Assembly);
    await app.Services.GetRequiredService<SchoolDataReceiver>().ReceiveAtStartAsync();
    await AccountsModule.EnsureFirstAdminAsync(app.Services);
    await AccountsModule.SeedSamplesAsync(app.Services);
}
app.WarnAboutMissingSettings();
app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseTabAssignment();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/api/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapAccounts(hasDatabase);
if (hasDatabase)
{
    app.MapFaculties();
    app.MapLecturers();
    app.MapCatalog();
    app.MapTeaching();
    app.MapNotifications();
    app.MapTheses();
    app.MapResearch();
    app.MapSyllabuses();
    app.MapEOffice();
    app.MapLabs();
    app.MapAdvising();
}

app.Run();
