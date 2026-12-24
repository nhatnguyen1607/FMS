using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Fms.Testing;

internal sealed class ApiFactory(string connectionString = "", string environment = "Production", bool enableSampleAccounts = false,
    string? testDatabase = null) : WebApplicationFactory<Program>
{
    private static readonly Uri BaseAddress = new("https://localhost");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Fms", connectionString);
        builder.UseSetting("Auth:EnableSampleAccounts", enableSampleAccounts.ToString());
        builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            if (testDatabase is not null) services.AddSingleton(_ => NpgsqlDataSource.Create(testDatabase));
        });
    }

    internal HttpClient CreateBrowser(bool includeHeader = true)
    {
        var client = CreateDefaultClient(BaseAddress, new CookieContainerHandler());
        if (includeHeader) client.DefaultRequestHeaders.Add("X-FMS-Request", "1");
        return client;
    }

    internal HttpClient CreateSignedInBrowser(Guid userId)
    {
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId.ToString())], scheme));
        var properties = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) };
        var cookie = options.TicketDataFormat.Protect(new AuthenticationTicket(principal, properties, scheme));
        var container = new CookieContainer();
        container.Add(BaseAddress, new Cookie(options.Cookie.Name!, cookie, "/"));
        return CreateDefaultClient(BaseAddress, new CookieContainerHandler(container));
    }
}
