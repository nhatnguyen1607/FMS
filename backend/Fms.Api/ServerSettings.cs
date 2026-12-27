using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;

namespace Fms.Api;

/// <summary>What the server of the school decides: its proxy, the folder of the session keys and the limits. See deploy/README.md.</summary>
internal static class ServerSettings
{
    private const string ProxySetting = "Proxy:TrustedAddresses";
    private const string KeysSetting = "SessionKeys:Folder";
    private const string PoolSize = "Maximum Pool Size";
    /// <summary>PostgreSQL accepts 100 connections by default. The rest is for backups and for the people who look after it.</summary>
    private const int MostConnections = 60;

    /// <summary>Without this every request seems to come from the proxy over plain HTTP. Only the named proxies are believed.</summary>
    internal static void AddTrustedProxy(this WebApplicationBuilder builder)
    {
        var addresses = (builder.Configuration.GetSection(ProxySetting).Get<string[]>() ?? [])
            .Where(address => !string.IsNullOrWhiteSpace(address))
            .Select(address => IPAddress.TryParse(address.Trim(), out var proxy)
                ? proxy
                : throw new InvalidOperationException($"{ProxySetting} nhận địa chỉ IP, không nhận '{address}'.")).ToArray();
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = addresses.Length == 0 ? ForwardedHeaders.None : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var address in addresses) options.KnownProxies.Add(address);
            options.ForwardLimit = Math.Max(1, addresses.Length);
        });
    }

    /// <summary>A restart ends every session when the keys are not kept in a folder.</summary>
    internal static void AddSessionKeys(this WebApplicationBuilder builder)
    {
        var protection = builder.Services.AddDataProtection().SetApplicationName("FMS");
        if (builder.Configuration[KeysSetting] is { } folder && !string.IsNullOrWhiteSpace(folder))
            protection.PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(folder, builder.Environment.ContentRootPath)));
        else if (builder.Environment.IsDevelopment()) protection.UseEphemeralDataProtectionProvider();
    }

    internal static void WarnAboutMissingSettings(this WebApplication app)
    {
        if (app.Environment.IsDevelopment()) return;
        if (string.IsNullOrWhiteSpace(app.Configuration[KeysSetting]))
            app.Logger.LogWarning("Chưa đặt {Setting}. Mọi người có thể phải đăng nhập lại mỗi khi FMS khởi động lại.", KeysSetting);
        if (string.IsNullOrWhiteSpace(app.Configuration["Files:Folder"]))
            app.Logger.LogWarning("Chưa đặt Files:Folder. FMS sẽ từ chối mọi tệp tải lên.");
        if (string.IsNullOrWhiteSpace(app.Configuration["VirusScan:Host"]))
            app.Logger.LogWarning("Chưa đặt VirusScan:Host. FMS sẽ từ chối mọi tệp tải lên vì không quét được mã độc.");
    }

    /// <summary>Keeps to the limit of the connection string when it names one.</summary>
    internal static string LimitConnections(string connectionString)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        if (!settings.ShouldSerialize(PoolSize)) settings.MaxPoolSize = MostConnections;
        return settings.ConnectionString;
    }

    /// <summary>For the answers of the API. The web server that sends the pages adds the headers of the pages.</summary>
    internal static void UseSecurityHeaders(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) app.UseHsts();
        app.Use((http, next) =>
        {
            http.Response.OnStarting(() =>
            {
                var headers = http.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                headers["Referrer-Policy"] = "same-origin";
                if (headers.CacheControl.Count == 0) headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            return next(http);
        });
    }
}
