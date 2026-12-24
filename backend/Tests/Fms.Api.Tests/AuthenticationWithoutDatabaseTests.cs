using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Testing;

namespace Fms.Api.Tests;

public class AuthenticationWithoutDatabaseTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_responds_without_a_session()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();
        using var response = await browser.GetAsync("/api/health", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/auth/me")]
    [InlineData("/api/v1/auth/profile")]
    public async Task Account_information_requires_sign_in(string path)
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();
        using var response = await browser.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sign_in_options_need_a_database()
    {
        await using var api = new ApiFactory(environment: "Development", enableSampleAccounts: true);
        using var browser = api.CreateBrowser();
        var options = await browser.GetFromJsonAsync<JsonElement>("/api/v1/auth/options", Cancel);
        Assert.False(options.GetProperty("ssoEnabled").GetBoolean());
        Assert.Empty(options.GetProperty("samples").EnumerateArray());
        using var sample = await browser.PostAsJsonAsync("/api/v1/auth/sample", new { code = "adminit" }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, sample.StatusCode);
        using var sso = await browser.GetAsync("/api/v1/auth/sso", Cancel);
        Assert.Equal("/login?error=unavailable", sso.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("POST", "/api/v1/auth/login")]
    [InlineData("POST", "/api/v1/administration/accounts")]
    [InlineData("GET", "/api/v1/dashboard")]
    [InlineData("GET", "/api/v1/dashboard/summary")]
    [InlineData("GET", "/api/v1/dashboard/workload-by-department")]
    [InlineData("GET", "/api/v1/dashboard/early-warnings")]
    [InlineData("GET", "/api/v1/dashboard/pending-approvals")]
    [InlineData("GET", "/dashboard")]
    public async Task Removed_paths_return_not_found(string method, string path)
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await browser.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
