using Fms.Shared.Infrastructure;

namespace Fms.Api.Tests;

public sealed class MigrationFileTests
{
    [Theory]
    [InlineData("accounts.sql")]
    [InlineData("20261224001_accounts.sql")]
    [InlineData("2026122400001_accounts.sql")]
    [InlineData("202613240001_accounts.sql")]
    [InlineData("202612242400_accounts.sql")]
    [InlineData("202612240001_.sql")]
    [InlineData("202612240001_accounts.txt")]
    public void Invalid_names_report_the_file(string name)
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseMigrator.LoadMigrations([(name, "SELECT 1")]));
        Assert.Contains(name, error.Message);
        Assert.Contains("yyyyMMddHHmm_name.sql", error.Message);
    }

    [Fact]
    public void Duplicate_versions_report_both_files()
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseMigrator.LoadMigrations([
            ("202612240001_accounts.sql", "SELECT 1"),
            ("202612240001_faculties.sql", "SELECT 2")
        ]));
        Assert.Contains("Duplicate migration version 202612240001", error.Message);
        Assert.Contains("202612240001_accounts.sql", error.Message);
        Assert.Contains("202612240001_faculties.sql", error.Message);
    }

    [Fact]
    public void Line_endings_have_the_same_sha256()
    {
        var migrations = DatabaseMigrator.LoadMigrations([
            ("202612240003_cr.sql", "SELECT 1;\rSELECT 2;\r"),
            ("202612240002_crlf.sql", "SELECT 1;\r\nSELECT 2;\r\n"),
            ("202612240001_lf.sql", "SELECT 1;\nSELECT 2;\n")
        ]);
        Assert.Equal(["202612240001", "202612240002", "202612240003"], migrations.Select(migration => migration.Version));
        Assert.All(migrations, migration => Assert.Equal(migrations[0].Checksum, migration.Checksum));
    }
}
