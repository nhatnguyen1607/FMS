using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Fms.Accounts;
using Fms.Dashboard;
using Fms.Faculties;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Architecture.Tests;

public sealed class ModuleBoundaries
{
    private const string Shared = "Fms.Shared/Fms.Shared.csproj";
    private const string Faculties = "Modules/Faculties/Fms.Faculties.csproj";
    private const string Accounts = "Modules/Accounts/Fms.Accounts.csproj";
    private const string Dashboard = "Modules/Dashboard/Fms.Dashboard.csproj";
    private const string Api = "Fms.Api/Fms.Api.csproj";

    private static readonly (Type EntryPoint, string Project, string Schema)[] Modules =
    [
        (typeof(FacultiesModule), Faculties, "fms_faculties"),
        (typeof(AccountsModule), Accounts, "fms_access"),
        (typeof(DashboardModule), Dashboard, "fms_dashboard"),
    ];

    private static string BackendDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Fms.slnx"))) return directory.FullName;
        throw new DirectoryNotFoundException("Could not locate the backend solution above the test binaries.");
    }

    [Theory]
    [InlineData(Shared)]
    [InlineData(Faculties, Shared)]
    [InlineData(Accounts, Shared, Faculties)]
    [InlineData(Dashboard, Shared, Faculties, Accounts)]
    [InlineData(Api, Shared, Faculties, Accounts, Dashboard)]
    [InlineData("Tests/Architecture.Tests/Architecture.Tests.csproj", Shared, Faculties, Accounts, Dashboard, Api)]
    public void Project_references_follow_the_dependency_table(string project, params string[] expected)
    {
        var backend = BackendDirectory();
        var path = Path.Combine(backend, project);
        var references = XDocument.Load(path).Descendants("ProjectReference")
            .Select(reference => Path.GetFullPath((string)reference.Attribute("Include")!, Path.GetDirectoryName(path)!))
            .Select(reference => Path.GetRelativePath(backend, reference).Replace('\\', '/'));

        Assert.Equal(expected.Order(StringComparer.Ordinal), references.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Modules_expose_only_their_entry_points_and_interfaces()
    {
        foreach (var (entryPoint, _, _) in Modules)
        {
            var exported = entryPoint.Assembly.GetExportedTypes();
            Assert.Contains(entryPoint, exported);
            Assert.True(entryPoint.IsAbstract && entryPoint.IsSealed, $"{entryPoint.FullName} must be static.");
            Assert.All(exported, type =>
                Assert.True(type == entryPoint || type.Namespace == $"{entryPoint.Namespace}.Interfaces",
                    $"Unexpected public type {type.FullName}."));
            Assert.All(entryPoint.Assembly.GetCustomAttributes<InternalsVisibleToAttribute>(), friend =>
                Assert.EndsWith(".Tests", friend.AssemblyName));
        }
    }

    [Fact]
    public void Module_sources_use_only_their_own_schema()
    {
        var backend = BackendDirectory();
        // The two applied scripts bootstrap the old layout and must retain their original checksums.
        var exempt = new HashSet<string>(StringComparer.Ordinal)
        {
            "Modules/Accounts/Migrations/202612240001_accounts.sql",
            "Modules/Dashboard/Migrations/202612240002_dashboard.sql",
            "Modules/Faculties/Migrations/202612240101_faculties.sql",
        };
        foreach (var (_, project, schema) in Modules)
        {
            var directory = Path.GetDirectoryName(Path.Combine(backend, project))!;
            var foreignSchemas = Modules.Select(module => module.Schema).Where(other => other != schema);
            foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(backend, path).Replace('\\', '/');
                if (Path.GetExtension(path) is not (".cs" or ".sql") ||
                    relative.Split('/').Any(part => part is "obj" or "bin") || exempt.Contains(relative)) continue;

                var source = File.ReadAllText(path);
                foreach (var foreignSchema in foreignSchemas)
                    Assert.False(source.Contains(foreignSchema, StringComparison.OrdinalIgnoreCase),
                        $"{relative} names schema {foreignSchema}.");
            }
        }
    }

    [Fact]
    public async Task Migrated_database_has_no_cross_schema_foreign_keys()
    {
        var server = Environment.GetEnvironmentVariable("FMS_TEST_DB");
        Assert.False(string.IsNullOrWhiteSpace(server) && Environment.GetEnvironmentVariable("CI") is not null,
            "CI must set FMS_TEST_DB so the foreign key check runs.");
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(server), "Set FMS_TEST_DB to check foreign keys.");
        await using var temporary = await TemporaryDatabase.CreateAsync(server!);
        await using var api = new ApiFactory(temporary.ConnectionString);
        var database = api.Services.GetRequiredService<NpgsqlDataSource>();

        await using var command = database.CreateCommand("""
            SELECT conrelid::regclass::text, conname, confrelid::regclass::text,
                source_table.relnamespace <> target_table.relnamespace
            FROM pg_catalog.pg_constraint fk
            JOIN pg_catalog.pg_class source_table ON source_table.oid=fk.conrelid
            JOIN pg_catalog.pg_class target_table ON target_table.oid=fk.confrelid
            WHERE fk.contype='f'
            """);
        await using var rows = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var foreignKeys = new List<(string Name, bool CrossesSchemas)>();
        while (await rows.ReadAsync(TestContext.Current.CancellationToken))
            foreignKeys.Add(($"{rows.GetString(0)}.{rows.GetString(1)} → {rows.GetString(2)}", rows.GetBoolean(3)));
        Assert.NotEmpty(foreignKeys);
        Assert.DoesNotContain(foreignKeys, key => key.CrossesSchemas);
    }
}
