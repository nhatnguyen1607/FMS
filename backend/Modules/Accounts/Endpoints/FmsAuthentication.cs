using System.Security.Claims;
using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Accounts.Services;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class FmsAuthentication
{
    private const string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string SchoolScheme = "school";
    private const string RoleClaim = "fms_role";
    private const string AssignmentClaim = "fms_assignment";

    internal sealed record AuthOptions(bool SsoEnabled, SampleAccounts.Option[] Samples);
    internal sealed record SampleInput(string? Code);
    internal sealed record ScopeInput(Guid AssignmentId);

    internal static void AddFmsAuthentication(this IServiceCollection services, IConfiguration config, IWebHostEnvironment environment)
    {
        var postgres = config.GetConnectionString("Fms");
        var authority = config["Sso:Authority"] ?? "https://accounts.google.com";
        var clientId = config["Sso:ClientId"];
        var clientSecret = config["Sso:ClientSecret"];
        var domains = (config.GetSection("Sso:AllowedHostedDomains").Get<string[]>() ?? [])
            .Where(domain => !string.IsNullOrWhiteSpace(domain)).Select(domain => domain.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ssoEnabled = !string.IsNullOrWhiteSpace(postgres) && authority is "https://accounts.google.com" or "https://accounts.google.com/" &&
            !string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(clientSecret) && domains.Count > 0;
        var samplesEnabled = SampleAccounts.Enabled(environment.IsDevelopment(), config.GetValue<bool>("Auth:EnableSampleAccounts"), postgres);
        services.AddSingleton(new AuthOptions(ssoEnabled, samplesEnabled ? SampleAccounts.Options() : []));

        var auth = services.AddAuthentication(CookieScheme).AddCookie(options =>
        {
            options.Cookie.Name = "Fms.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(1);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
            options.Events.OnValidatePrincipal = async context =>
            {
                var principal = context.Principal;
                var store = context.HttpContext.RequestServices.GetService<AccountStore>();
                if (store is not null && Guid.TryParse(principal?.FindFirstValue("sub"), out var userId))
                {
                    var selected = Guid.TryParse(principal?.FindFirstValue(AssignmentClaim), out var id) ? id : (Guid?)null;
                    var session = await store.FindSessionAsync(userId, selected, context.HttpContext.RequestAborted);
                    if (session is not null)
                    {
                        context.HttpContext.Features.Set<ICurrentUser>(session);
                        context.ReplacePrincipal(CreatePrincipal(session));
                        return;
                    }
                }
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieScheme);
            };
        });

        if (!ssoEnabled) return;
        auth.AddOpenIdConnect(SchoolScheme, options =>
        {
            options.SignInScheme = CookieScheme;
            options.Authority = authority;
            options.ClientId = clientId!;
            options.ClientSecret = clientSecret;
            options.CallbackPath = "/api/v1/auth/sso/callback";
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = true;
            options.MapInboundClaims = false;
            options.SaveTokens = false;
            options.Scope.Add("email");
            options.Events.OnRedirectToIdentityProvider = context =>
            {
                if (domains.Count == 1) context.ProtocolMessage.SetParameter("hd", domains.Single());
                return Task.CompletedTask;
            };
            options.Events.OnTicketReceived = async context =>
            {
                var principal = context.Principal;
                var subject = principal?.FindFirstValue("sub");
                var email = principal?.FindFirstValue("email");
                var domain = principal?.FindFirstValue("hd");
                if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email) || domain is null || !domains.Contains(domain) ||
                    !bool.TryParse(principal?.FindFirstValue("email_verified"), out var verified) || !verified)
                {
                    context.HandleResponse();
                    context.Response.Redirect("/login?error=sso");
                    return;
                }

                var store = context.HttpContext.RequestServices.GetRequiredService<AccountStore>();
                var ct = context.HttpContext.RequestAborted;
                var identity = await store.SignInWithGoogleAsync(subject, email, principal?.FindFirstValue("name"),
                    GetCallerAddress(context.HttpContext), ct);
                var session = identity is { Blocked: false } ? await store.FindSessionAsync(identity.Id, null, ct) : null;
                if (session is null)
                {
                    context.HandleResponse();
                    context.Response.Redirect(identity?.Blocked == true ? "/login?error=blocked" : "/login?error=access");
                    return;
                }
                context.Principal = CreatePrincipal(session);
            };
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/login?error=sso");
                return Task.CompletedTask;
            };
        });
    }

    internal static void MapFmsAuth(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/auth");
        api.MapGet("/options", (AuthOptions options, HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(options);
        });
        api.MapGet("/sso", (AuthOptions options) => options.SsoEnabled
            ? Results.Challenge(new AuthenticationProperties { RedirectUri = "/" }, [SchoolScheme])
            : Results.Redirect("/login?error=unavailable"));

        var options = routes.ServiceProvider.GetRequiredService<AuthOptions>();
        if (options.Samples.Length > 0)
        {
            api.MapPost("/sample", async (SampleInput input, HttpContext http, AccountStore store, CancellationToken ct) =>
            {
                if (!IsAppRequest(http)) return Results.BadRequest();
                http.Response.Headers.CacheControl = "no-store";
                if (input.Code is null || !options.Samples.Any(sample => sample.Code == input.Code)) return Results.Unauthorized();
                var session = await store.FindSampleSessionAsync(input.Code, ct);
                if (session is null) return Error(401, "Tài khoản mẫu này đã bị khóa hoặc chưa có quyền.");
                await http.SignInAsync(CookieScheme, CreatePrincipal(session));
                return Results.Ok(session);
            }).RequireRateLimiting("login");
        }

        api.MapGet("/me", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(GetSession(http));
        }).RequireAuthorization();

        api.MapGet("/profile", async (HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var store = http.RequestServices.GetRequiredService<AccountStore>();
            var profile = await store.FindProfileAsync(GetSession(http).Id, ct);
            return profile is null ? Results.Unauthorized() : Results.Ok(profile);
        }).RequireAuthorization();

        api.MapPost("/scope", async (ScopeInput input, HttpContext http, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            http.Response.Headers.CacheControl = "no-store";
            var previous = GetSession(http);
            var store = http.RequestServices.GetRequiredService<AccountStore>();
            var session = await store.FindSessionAsync(previous.Id, input.AssignmentId, ct);
            if (session?.ActiveAssignment.Id != input.AssignmentId) return Results.Forbid();
            var current = await http.AuthenticateAsync(CookieScheme);
            await http.SignInAsync(CookieScheme, CreatePrincipal(session), current.Properties);
            return Results.Ok(session);
        }).RequireAuthorization();

        api.MapPost("/logout", async (HttpContext http) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            await http.SignOutAsync(CookieScheme);
            return Results.NoContent();
        }).RequireAuthorization();
    }

    internal static AccountSession GetSession(HttpContext http) => (AccountSession)http.Features.Get<ICurrentUser>()!;

    private static ClaimsPrincipal CreatePrincipal(AccountSession session) => new(new ClaimsIdentity(
        [
            new("sub", session.Id.ToString()),
            new("name", session.Name),
            new(AssignmentClaim, session.ActiveAssignment.Id.ToString()),
            new(RoleClaim, session.ActiveAssignment.Role),
        ], CookieScheme, "name", RoleClaim));
}
