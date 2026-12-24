using System.Net.Mail;
using Fms.Accounts.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Accounts.Services;

internal static class FirstAdmin
{
    private const string Setting = "Auth:FirstAdminEmail";

    internal static async Task EnsureAsync(IServiceProvider services)
    {
        var email = services.GetRequiredService<IConfiguration>()[Setting]?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email)) return;
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
            throw new InvalidOperationException($"{Setting} is not an email address.");
        await services.GetRequiredService<AccessStore>().EnsureFirstAdminAsync(email);
    }
}
