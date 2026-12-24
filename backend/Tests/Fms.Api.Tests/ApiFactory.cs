using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

internal sealed class ApiFactory(string connectionString = "", string environment = "Production", bool enableDemo = false)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Fms", connectionString);
        builder.UseSetting("Auth:EnableDemo", enableDemo.ToString());
        builder.ConfigureTestServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
    }

    internal HttpClient CreateBrowser(bool includeHeader = true)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });
        if (includeHeader) client.DefaultRequestHeaders.Add("X-FMS-Request", "1");
        return client;
    }
}
