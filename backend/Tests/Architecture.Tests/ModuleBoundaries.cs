using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Fms.Accounts;
using Fms.Faculties;
using Fms.Lecturers;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Architecture.Tests;

public sealed class ModuleBoundaries
{
    private const string Shared = "Fms.Shared/Fms.Shared.csproj";
    private const string Faculties = "Modules/Faculties/Fms.Faculties.csproj";
    private const string Accounts = "Modules/Accounts/Fms.Accounts.csproj";
    private const string Lecturers = "Modules/Lecturers/Fms.Lecturers.csproj";
    private const string Api = "Fms.Api/Fms.Api.csproj";

    private static readonly (Type EntryPoint, string Project, string[] Tables)[] Modules =
    [
        (typeof(FacultiesModule), Faculties, ["faculties", "departments"]),
        (typeof(AccountsModule), Accounts, ["users", "assignments", "audit_logs"]),
        (typeof(LecturersModule), Lecturers, ["lecturer_profiles", "lecturer_qualifications"]),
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
    [InlineData(Lecturers, Shared)]
    [InlineData(Api, Shared, Faculties, Accounts, Lecturers)]
    [InlineData("Tests/Architecture.Tests/Architecture.Tests.csproj", Shared, Faculties, Accounts, Lecturers, Api)]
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
    public void Modules_only_write_tables_they_own()
    {
        var backend = BackendDirectory();
        foreach (var (_, project, _) in Modules)
        {
            var directory = Path.GetDirectoryName(Path.Combine(backend, project))!;
            var foreignTables = Modules.Where(module => module.Project != project).SelectMany(module => module.Tables);
            var names = string.Join('|', foreignTables.Select(Regex.Escape));
            var writes = new Regex(
                $$"""\b(?:INSERT\s+INTO|UPDATE|DELETE\s+FROM)\s+(?:ONLY\s+)?(?:"?\w+"?\s*\.\s*)?"?(?:{{names}})\b"?(?=\s|\(|;|$)""",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(backend, path).Replace('\\', '/');
                if (Path.GetExtension(path) is not (".cs" or ".sql") ||
                    relative.Split('/').Any(part => part is "obj" or "bin")) continue;

                var write = writes.Match(File.ReadAllText(path));
                Assert.False(write.Success, $"{relative} writes to another module's table: {write.Value}");
            }
        }
    }

    [Fact]
    public async Task Migrated_database_has_the_expected_foreign_keys()
    {
        var server = Environment.GetEnvironmentVariable("FMS_TEST_DB");
        Assert.False(string.IsNullOrWhiteSpace(server) && Environment.GetEnvironmentVariable("CI") is not null,
            "CI must set FMS_TEST_DB so the foreign key check runs.");
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(server), "Set FMS_TEST_DB to check foreign keys.");
        await using var temporary = await TemporaryDatabase.CreateAsync(server!);
        await using var api = new ApiFactory(temporary.ConnectionString);
        var database = api.Services.GetRequiredService<NpgsqlDataSource>();
        var ct = TestContext.Current.CancellationToken;

        await using var command = database.CreateCommand("""
            SELECT source_schema.nspname, source_table.relname, target_schema.nspname, target_table.relname
            FROM pg_catalog.pg_constraint fk
            JOIN pg_catalog.pg_class source_table ON source_table.oid=fk.conrelid
            JOIN pg_catalog.pg_class target_table ON target_table.oid=fk.confrelid
            JOIN pg_catalog.pg_namespace source_schema ON source_schema.oid=source_table.relnamespace
            JOIN pg_catalog.pg_namespace target_schema ON target_schema.oid=target_table.relnamespace
            WHERE fk.contype='f'
            """);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var foreignKeys = new List<string>();
        while (await rows.ReadAsync(ct))
            foreignKeys.Add($"{rows.GetString(0)}.{rows.GetString(1)} → {rows.GetString(2)}.{rows.GetString(3)}");

        Assert.Equal([
            "public.assignments → public.departments",
            "public.assignments → public.faculties",
            "public.assignments → public.users",
            "public.assignments → public.users",
            "public.audit_logs → public.users",
            "public.departments → public.faculties",
            "public.lecturer_profiles → public.users",
            "public.lecturer_qualifications → public.users",
            "public.users → public.departments",
        ], foreignKeys.Order(StringComparer.Ordinal));
    }
}
