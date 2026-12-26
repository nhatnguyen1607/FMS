using System.Security.Claims;
using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Shared.Http;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Accounts.Services;

/// <summary>Decides whether a person whom Google has identified may enter FMS, and records the answer.</summary>
internal static class GoogleSignIn
{
    /// <summary>Has either a session or the error code of the sign-in screen.</summary>
    internal sealed record Decision(AccountSession? Session, string? Error);

    internal static async Task<Decision> DecideAsync(HttpContext http, ClaimsPrincipal? principal, IReadOnlySet<string> domains)
    {
        var subject = principal?.FindFirstValue("sub");
        var email = principal?.FindFirstValue("email");
        var domain = principal?.FindFirstValue("hd");
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email) || domain is null || !domains.Contains(domain) ||
            !bool.TryParse(principal?.FindFirstValue("email_verified"), out var verified) || !verified)
            return await RefuseAsync(http, null, email, "NOT_SCHOOL_ACCOUNT", "sso");

        var store = http.RequestServices.GetRequiredService<AccountStore>();
        var identity = await store.SignInWithGoogleAsync(subject, email, principal?.FindFirstValue("name"),
            ApiResponses.GetCallerAddress(http), http.RequestAborted);
        if (identity is null) return await RefuseAsync(http, null, email, "OTHER_GOOGLE_ACCOUNT", "access");
        if (identity.Blocked) return await RefuseAsync(http, identity.Id, email, "BLOCKED", "blocked");
        if (await store.FindSessionAsync(identity.Id, null, http.RequestAborted) is not { } session)
            return await RefuseAsync(http, identity.Id, email, "NO_ROLE", "access");
        await RecordAsync(http, "user.signed_in", session.Id);
        return new(session, null);
    }

    internal static Task RecordExitAsync(HttpContext http) =>
        RecordAsync(http, "user.signed_out", ApiResponses.GetActor(http).UserId!.Value);

    private static Task RecordAsync(HttpContext http, string action, Guid person) =>
        AccessHistory.RecordAsync(http, new(new(person, ApiResponses.GetCallerAddress(http)), action, "sign_ins", person, null, null));

    /// <summary>The person is null when the email proves nothing about who in FMS it is.</summary>
    private static async Task<Decision> RefuseAsync(HttpContext http, Guid? person, string? email, string refusal, string error)
    {
        var actor = new Actor(person, ApiResponses.GetCallerAddress(http));
        await AccessHistory.RecordAsync(http, new(actor, "user.sign_in_refused", "sign_ins", person ?? Guid.Empty, null,
            new { email = email?.Trim().ToLowerInvariant(), refusal }));
        return new(null, error);
    }
}
