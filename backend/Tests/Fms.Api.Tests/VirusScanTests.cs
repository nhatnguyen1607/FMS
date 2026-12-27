using System.Net;
using System.Text;
using Fms.Files.Data;
using Fms.Files.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using static Fms.Api.Tests.ThesisScenario;

namespace Fms.Api.Tests;

public sealed class VirusScanTests(DatabaseFixture database)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("nothing special", ScanResult.Clean)]
    [InlineData(FakeClamd.Virus, ScanResult.Infected)]
    [InlineData(FakeClamd.NotSearchedToTheEnd, ScanResult.TooLarge)]
    [InlineData(FakeClamd.Broken, ScanResult.Unavailable)]
    [InlineData(FakeClamd.NoAnswer, ScanResult.Unavailable)]
    internal async Task Only_a_clear_answer_makes_a_file_clean(string content, ScanResult expected)
    {
        using var clamd = new FakeClamd();
        Assert.Equal(expected, await ScanAsync(clamd.Settings, Encoding.ASCII.GetBytes(content)));
    }

    [Fact]
    public async Task The_whole_content_is_sent_in_parts()
    {
        using var clamd = new FakeClamd();
        var content = new byte[3 * 1024 * 1024 + 7];
        Assert.Equal(ScanResult.Clean, await ScanAsync(clamd.Settings, content));
        Encoding.ASCII.GetBytes(FakeClamd.Virus).CopyTo(content, content.Length - FakeClamd.Virus.Length);
        Assert.Equal(ScanResult.Infected, await ScanAsync(clamd.Settings, content));
    }

    [Fact]
    public async Task A_file_beyond_the_limit_of_the_scanner_is_not_clean()
    {
        using var clamd = new FakeClamd(longest: 1024 * 1024);
        Assert.NotEqual(ScanResult.Clean, await ScanAsync(clamd.Settings, new byte[1024 * 1024 + 1]));
    }

    [Fact]
    public async Task Without_a_scanner_no_file_is_clean()
    {
        Assert.Equal(ScanResult.Unavailable, await ScanAsync([], [1]));
        Dictionary<string, string> stopped;
        using (var clamd = new FakeClamd()) stopped = clamd.Settings;
        Assert.Equal(ScanResult.Unavailable, await ScanAsync(stopped, [1]));
    }

    [Fact]
    public async Task Only_a_development_machine_may_skip_the_scan()
    {
        var skip = new Dictionary<string, string> { ["VirusScan:Skip"] = "true" };
        Assert.Equal(ScanResult.Clean, await ScanAsync(skip, [1], Environments.Development));
        Assert.Equal(ScanResult.Unavailable, await ScanAsync(skip, [1]));
    }

    [Fact]
    public async Task An_upload_that_is_not_clean_is_refused_and_not_kept()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));

        var infected = await scenario.UploadAsync(thesis, content: Pdf(FakeClamd.Virus));
        Assert.Equal(HttpStatusCode.BadRequest, infected.Status);
        Assert.Contains("mã độc", infected.Detail);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await scenario.UploadAsync(thesis, content: Pdf(FakeClamd.NotSearchedToTheEnd))).Status);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await scenario.UploadAsync(thesis, content: Pdf(FakeClamd.Broken))).Status);
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM files WHERE uploaded_by=@id", scenario.SupervisorId));

        Assert.Equal(Done, await scenario.UploadAsync(thesis));
    }

    private static async Task<ScanResult> ScanAsync(Dictionary<string, string> settings, byte[] content, string environment = "Production")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(pair => pair.Key, pair => (string?)pair.Value)).Build();
        var scanner = new ClamAvScanner(configuration, new HostingEnvironment { EnvironmentName = environment }, NullLogger<ClamAvScanner>.Instance);
        return await scanner.ScanAsync(new MemoryStream(content), Cancel);
    }
}
