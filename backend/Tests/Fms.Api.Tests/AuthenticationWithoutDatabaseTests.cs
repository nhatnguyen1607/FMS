using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Testing;

namespace Fms.Api.Tests;

public class AuthenticationWithoutDatabaseTests
{
    private static readonly object Credentials = new { login = "someone", password = "a-wrong-password" };
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_responds_without_a_session()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();

        var response = await browser.GetAsync("/api/health", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Session_requires_sign_in()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();

        var response = await browser.GetAsync("/api/v1/auth/me", Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Password_sign_in_is_unavailable()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();

        var response = await browser.PostAsJsonAsync("/api/v1/auth/login", Credentials, Cancel);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Sign_in_rejects_requests_without_the_app_header()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();
        browser.DefaultRequestHeaders.Remove("X-FMS-Request");

        var response = await browser.PostAsJsonAsync("/api/v1/auth/login", Credentials, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sign_in_is_limited_to_twelve_attempts_per_minute()
    {
        await using var api = new ApiFactory();
        using var browser = api.CreateBrowser();

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 13; attempt++)
            statuses.Add((await browser.PostAsJsonAsync("/api/v1/auth/login", Credentials, Cancel)).StatusCode);

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses.Take(12));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[12]);
    }

    [Fact]
    public async Task Demo_is_unavailable_in_production_even_when_enabled()
    {
        await using var api = new ApiFactory(enableDemo: true);
        using var browser = api.CreateBrowser();

        var response = await browser.PostAsync("/api/v1/auth/demo", null, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Demo_opens_a_demo_session_in_development()
    {
        await using var api = new ApiFactory(environment: "Development", enableDemo: true);
        using var browser = api.CreateBrowser();

        var signIn = await browser.PostAsync("/api/v1/auth/demo", null, Cancel);
        var session = await browser.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Cancel);

        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);
        Assert.True(session.GetProperty("isDemo").GetBoolean());
    }
}
