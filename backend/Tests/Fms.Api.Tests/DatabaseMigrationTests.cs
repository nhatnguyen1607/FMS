using System.Net;
using Fms.Accounts;
using Fms.Dashboard;
using Fms.Faculties;
using Fms.Faculties.Interfaces;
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
        Assert.Equal(["202612240001_accounts.sql", "202612240002_dashboard.sql", "202612240101_faculties.sql"], names);

        var faculties = await api.Services.GetRequiredService<IFacultyDirectory>().ReadFacultiesAsync(null, Cancel);
        Assert.Equal(4, faculties.Length);
    }

    [Fact]
    public async Task Legacy_database_keeps_its_rows_and_deleted_default_faculty()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var database = NpgsqlDataSource.Create(temporary.ConnectionString);
        using var resource = typeof(DatabaseMigrationTests).Assembly
            .GetManifestResourceStream("Fms.Api.Tests.LegacySchema.sql")!;
        using var reader = new StreamReader(resource);
        await using (var schema = database.CreateCommand(await reader.ReadToEndAsync(Cancel)))
            await schema.ExecuteNonQueryAsync(Cancel);

        const string deletedFaculty = "Khoa học máy tính";
        await using var seed = database.CreateCommand("""
            INSERT INTO fms_access.faculties(id, name) VALUES (@faculty, @facultyName);
            INSERT INTO fms_access.users(id, username, name) VALUES (@account, @username, @accountName);
            INSERT INTO fms_access.assignments(user_id, faculty_id, role) VALUES (@account, @faculty, @role);
            INSERT INTO fms_dashboard.departments(id, faculty_id, name) VALUES (@department, @faculty, @departmentName);
            INSERT INTO fms_dashboard.period_metrics(department_id, start_year, semester, user_id, metric, numerator, denominator)
                VALUES (@department, @year, @semester, @account, @metric, @numerator, @denominator);
            """);
        seed.Parameters.AddWithValue("faculty", Guid.NewGuid());
        seed.Parameters.AddWithValue("facultyName", "Legacy faculty");
        seed.Parameters.AddWithValue("account", Guid.NewGuid());
        seed.Parameters.AddWithValue("username", "legacy-lecturer");
        seed.Parameters.AddWithValue("accountName", "Legacy lecturer");
        seed.Parameters.AddWithValue("role", "Lecturer");
        seed.Parameters.AddWithValue("department", Guid.NewGuid());
        seed.Parameters.AddWithValue("departmentName", "Legacy department");
        seed.Parameters.AddWithValue("year", 2026);
        seed.Parameters.AddWithValue("semester", 1);
        seed.Parameters.AddWithValue("metric", "teaching_hours");
        seed.Parameters.AddWithValue("numerator", 12m);
        seed.Parameters.AddWithValue("denominator", 20m);
        await seed.ExecuteNonQueryAsync(Cancel);

        await using var delete = database.CreateCommand("DELETE FROM fms_access.faculties WHERE name = @name");
        delete.Parameters.AddWithValue("name", deletedFaculty);
        Assert.Equal(1, await delete.ExecuteNonQueryAsync(Cancel));

        await using var snapshot = database.CreateCommand("""
            SELECT jsonb_build_array(
                (SELECT jsonb_agg(to_jsonb(f) ORDER BY f.id) FROM fms_access.faculties f),
                (SELECT jsonb_agg(to_jsonb(u)) FROM fms_access.users u),
                (SELECT jsonb_agg(to_jsonb(a)) FROM fms_access.assignments a),
                (SELECT jsonb_agg(to_jsonb(d)) FROM fms_dashboard.departments d),
                (SELECT jsonb_agg(to_jsonb(m)) FROM fms_dashboard.period_metrics m)
            )::text
            """);
        var before = Assert.IsType<string>(await snapshot.ExecuteScalarAsync(Cancel));
        await ApplyModuleMigrationsAsync(database);
        snapshot.CommandText = snapshot.CommandText
            .Replace("fms_access.faculties", "fms_faculties.faculties", StringComparison.Ordinal)
            .Replace("fms_dashboard.departments", "fms_faculties.departments", StringComparison.Ordinal);
        var after = Assert.IsType<string>(await snapshot.ExecuteScalarAsync(Cancel));
        Assert.Equal(before, after);
        Assert.DoesNotContain(deletedFaculty, after);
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
        DatabaseMigrator.ApplyAsync(database, typeof(AccountsModule).Assembly, typeof(FacultiesModule).Assembly, typeof(DashboardModule).Assembly);

    private Task<TemporaryDatabase> CreateDatabaseAsync()
    {
        Assert.SkipUnless(fixture.IsAvailable, "Set FMS_TEST_DB to run the database migration tests.");
        return fixture.CreateDatabaseAsync();
    }
}
