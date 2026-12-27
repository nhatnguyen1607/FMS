using System.Net;
using Fms.Accounts;
using Fms.Catalog;
using Fms.Faculties;
using Fms.Files;
using Fms.Lecturers;
using Fms.Notifications;
using Fms.Research;
using Fms.Teaching;
using Fms.Theses;
using Fms.Shared.Infrastructure;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class DatabaseMigrationTests(DatabaseFixture fixture)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Empty_database_is_migrated_at_api_startup()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var api = new ApiFactory(temporary.ConnectionString);
        using var browser = api.CreateBrowser();
        using var response = await browser.GetAsync("/api/health/ready", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var database = api.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = database.CreateCommand("SELECT name FROM fms_migrations.applied ORDER BY version");
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var names = new List<string>();
        while (await reader.ReadAsync(Cancel)) names.Add(reader.GetString(0));
        Assert.Equal(["202612241501_faculties.sql", "202612241502_accounts.sql", "202612241503_audit_logs.sql",
            "202612241630_lecturers.sql", "202612251101_catalog.sql", "202612251102_files.sql",
            "202612251103_notifications.sql", "202612251104_workloads.sql", "202612251105_teaching.sql",
            "202612251106_theses.sql", "202612251107_research.sql", "202612251400_received_sections.sql",
            "202612251430_workload_closing.sql", "202612251500_curriculum.sql", "202612251501_syllabuses.sql",
            "202612252030_audit_log_time.sql", "202612260901_facilities_portfolio.sql", "202612260902_student_classes.sql",
            "202612260903_eoffice.sql", "202612260904_labs.sql", "202612260905_advising.sql", "202612260906_student_research.sql",
            "202612260907_student_statuses.sql", "202612260908_scholarships.sql",
            "202612261915_conference_editor.sql", "202612270010_absent_approvers.sql",
            "202612270100_last_received.sql", "202612270200_confirm_co_authors.sql"], names);

        await reader.DisposeAsync();
        await using var faculties = database.CreateCommand("SELECT count(*) FROM faculties");
        Assert.Equal(4L, await faculties.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task Existing_authors_keep_their_link_time()
    {
        Assert.SkipUnless(fixture.IsAvailable, "Set FMS_TEST_DB to run the database migration tests.");
        using var script = new StreamReader(typeof(ResearchModule).Assembly.GetManifestResourceStream(
            "Fms.Migrations/202612270200_confirm_co_authors.sql")!);
        await using var connection = await fixture.Source.OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var command = new NpgsqlCommand($"""
            CREATE TEMP TABLE research_authors (created_at timestamptz);
            INSERT INTO research_authors VALUES (now() - interval '1 day');
            {await script.ReadToEndAsync(Cancel)}
            SELECT confirmed_at=created_at FROM research_authors
            """, connection, transaction);
        Assert.Equal(true, await command.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task Concurrent_runs_succeed_and_a_repeat_leaves_history_unchanged()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var first = NpgsqlDataSource.Create(temporary.ConnectionString);
        await using var second = NpgsqlDataSource.Create(temporary.ConnectionString);
        var migrations = DatabaseMigrator.LoadMigrations([
            ("202612240002_extend.sql", "ALTER TABLE sample ADD COLUMN description text"),
            ("202612240001_create.sql", "CREATE TABLE sample (id integer PRIMARY KEY)")
        ]);

        await Task.WhenAll(DatabaseMigrator.ApplyAsync(first, migrations), DatabaseMigrator.ApplyAsync(second, migrations));
        await using var history = first.CreateCommand("SELECT jsonb_agg(to_jsonb(a) ORDER BY a.version)::text FROM fms_migrations.applied a");
        var before = Assert.IsType<string>(await history.ExecuteScalarAsync(Cancel));
        Assert.Contains(migrations[0].Name, before);
        Assert.Contains(migrations[1].Name, before);
        await DatabaseMigrator.ApplyAsync(first, migrations);
        Assert.Equal(before, await history.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task Changed_checksum_stops_with_the_file_name()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var database = NpgsqlDataSource.Create(temporary.ConnectionString);
        const string name = "202612240001_create.sql";
        await DatabaseMigrator.ApplyAsync(database, DatabaseMigrator.LoadMigrations([(name, "CREATE TABLE sample (id integer)")]));
        var changed = DatabaseMigrator.LoadMigrations([(name, "CREATE TABLE sample (id bigint)")]);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseMigrator.ApplyAsync(database, changed));
        Assert.Contains("Checksum mismatch", error.Message);
        Assert.Contains(name, error.Message);
    }

    [Fact]
    public async Task Unknown_applied_version_stops_with_the_version()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var database = NpgsqlDataSource.Create(temporary.ConnectionString);
        const string version = "202612240003";
        await DatabaseMigrator.ApplyAsync(database, DatabaseMigrator.LoadMigrations([($"{version}_extra.sql", "SELECT 1")]));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyModuleMigrationsAsync(database));
        Assert.Equal($"Unknown applied migration version {version}.", error.Message);
    }

    [Fact]
    public async Task Failing_script_rolls_back_and_reports_the_file_name()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var database = NpgsqlDataSource.Create(temporary.ConnectionString);
        const string name = "202612240001_fail.sql";
        var migrations = DatabaseMigrator.LoadMigrations([
            (name, "CREATE TABLE partial (id integer); INSERT INTO partial VALUES (1); SELECT 1 / 0;")
        ]);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseMigrator.ApplyAsync(database, migrations));
        Assert.Equal($"Migration '{name}' failed.", error.Message);
        Assert.IsType<PostgresException>(error.InnerException);
        await using var history = database.CreateCommand("SELECT count(*) FROM fms_migrations.applied");
        Assert.Equal(0L, await history.ExecuteScalarAsync(Cancel));
        await using var table = database.CreateCommand("SELECT to_regclass(@name) IS NULL");
        table.Parameters.AddWithValue("name", "public.partial");
        Assert.Equal(true, await table.ExecuteScalarAsync(Cancel));
    }

    private static Task ApplyModuleMigrationsAsync(NpgsqlDataSource database) =>
        DatabaseMigrator.ApplyAsync(database, typeof(AccountsModule).Assembly, typeof(FacultiesModule).Assembly,
            typeof(LecturersModule).Assembly, typeof(CatalogModule).Assembly, typeof(FilesModule).Assembly,
            typeof(NotificationsModule).Assembly, typeof(TeachingModule).Assembly, typeof(ThesesModule).Assembly,
            typeof(ResearchModule).Assembly);

    private Task<TemporaryDatabase> CreateDatabaseAsync()
    {
        Assert.SkipUnless(fixture.IsAvailable, "Set FMS_TEST_DB to run the database migration tests.");
        return fixture.CreateDatabaseAsync();
    }
}
