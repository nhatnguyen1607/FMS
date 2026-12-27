using System.Net;
using Fms.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Fms.Api.Tests;

/// <summary>Settings of the server that work without a database.</summary>
public sealed class ServerSettingsTests
{
    private const string Trusted = "Proxy:TrustedAddresses:0";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("203.0.113.7", "198.51.100.20", "https")]
    [InlineData("203.0.113.8", "203.0.113.7", "http")]
    [InlineData("", "203.0.113.7", "http")]
    public async Task Only_a_trusted_proxy_says_who_calls_and_over_which_scheme(string trusted, string caller, string scheme)
    {
        await using var api = new ApiFactory(settings: new() { [Trusted] = trusted });
        var http = await api.Server.SendAsync(request =>
        {
            request.Request.Scheme = "http";
            request.Request.Host = new HostString("localhost");
            request.Request.Path = "/api/health";
            // The first address is what the caller made up. The proxy adds the last one.
            request.Request.Headers["X-Forwarded-For"] = "192.0.2.99, 198.51.100.20";
            request.Request.Headers["X-Forwarded-Proto"] = "https";
        }, Cancel);
        Assert.Equal((IPAddress.Parse(caller), scheme), (Shared.Http.ApiResponses.GetCallerAddress(http), http.Request.Scheme));
    }

    [Fact]
    public async Task Forwarding_stops_after_the_configured_number_of_proxies()
    {
        await using var api = new ApiFactory(settings: new() { [Trusted] = "203.0.113.7" });
        var http = await api.Server.SendAsync(request =>
        {
            request.Request.Path = "/api/health";
            request.Request.Headers["X-Forwarded-For"] = "192.0.2.99, 203.0.113.7";
        }, Cancel);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), Shared.Http.ApiResponses.GetCallerAddress(http));
    }

    [Fact]
    public void A_proxy_without_an_address_stops_the_start()
    {
        using var api = new ApiFactory(settings: new() { [Trusted] = "proxy.example.com" });
        Assert.Contains("Proxy:TrustedAddresses", Assert.Throws<InvalidOperationException>(() => api.Server).Message);
    }

    [Theory]
    [InlineData("Host=localhost", 60)]
    [InlineData("Host=localhost;Maximum Pool Size=15", 15)]
    [InlineData("Host=localhost;MaxPoolSize=15", 15)]
    public void Connections_stay_below_the_limit_of_the_database(string sent, int expected) =>
        Assert.Equal(expected, new NpgsqlConnectionStringBuilder(ServerSettings.LimitConnections(sent)).MaxPoolSize);

    [Fact]
    public async Task Answers_of_the_api_carry_the_security_headers()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();
        using var answer = await browser.GetAsync("/api/v1/auth/options", Cancel);
        Assert.Equal("nosniff", Assert.Single(answer.Headers.GetValues("X-Content-Type-Options")));
        Assert.Contains("frame-ancestors 'none'", Assert.Single(answer.Headers.GetValues("Content-Security-Policy")));
        Assert.True(answer.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public void Session_keys_in_a_folder_survive_a_restart()
    {
        var folder = Directory.CreateTempSubdirectory("fms-keys-");
        try
        {
            var text = Protector().Protect("session");
            Assert.Equal("session", Protector().Unprotect(text));
            Assert.NotEmpty(folder.GetFiles("key-*.xml"));
        }
        finally { folder.Delete(recursive: true); }

        IDataProtector Protector()
        {
            var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection([new("SessionKeys:Folder", folder.FullName)]);
            builder.AddSessionKeys();
            return builder.Services.BuildServiceProvider().GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
        }
    }
}
