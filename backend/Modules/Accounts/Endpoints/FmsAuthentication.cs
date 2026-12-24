using System.Security.Claims;
using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class FmsAuthentication
{
    private const string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string SchoolScheme = "school";
    private const string RoleClaim = "fms_role";
    private const string AssignmentClaim = "fms_assignment";
    private const string DemoClaim = "fms_demo";
    private static readonly string DemoLecturerName = $"{RoleNames.DisplayName("Lecturer")} mẫu";

    internal record AuthOptions(bool SsoEnabled, bool DemoEnabled, bool PasswordEnabled);
    internal record LoginInput(string? Login, string? Password);
    internal record ScopeInput(Guid AssignmentId);

    internal static void AddFmsAuthentication(this IServiceCollection services, IConfiguration config, IWebHostEnvironment environment)
    {
        var hasDatabase = !string.IsNullOrWhiteSpace(config.GetConnectionString("Fms"));
        var authority = config["Sso:Authority"] ?? "https://accounts.google.com";
        var clientId = config["Sso:ClientId"];
        var clientSecret = config["Sso:ClientSecret"];
        var domains = (config.GetSection("Sso:AllowedHostedDomains").Get<string[]>() ?? [])
            .Where(domain => !string.IsNullOrWhiteSpace(domain)).Select(domain => domain.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ssoEnabled = hasDatabase && (authority == "https://accounts.google.com" || authority == "https://accounts.google.com/") &&
            !string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(clientSecret) && domains.Count > 0;
        var demoEnabled = environment.IsDevelopment() && config.GetValue<bool>("Auth:EnableDemo");
        var hasher = AccountStore.CreateHasher();
        var dummyAccount = new Account(Guid.Empty, "invalid", "", null, null, false, false);
        services.AddSingleton(hasher);
        services.AddSingleton(new LoginFallback(dummyAccount, hasher.HashPassword(dummyAccount, Guid.NewGuid().ToString())));
        services.AddSingleton(new AuthOptions(ssoEnabled, demoEnabled, hasDatabase));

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
                if (demoEnabled && principal?.HasClaim(DemoClaim, "true") == true) return;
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
                var id = await store.LinkGoogleAsync(subject, email, ct);
                var session = id is null ? null : await store.FindSessionAsync(id.Value, null, ct);
                if (session is null)
                {
                    context.HandleResponse();
                    context.Response.Redirect("/login?error=access");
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

        api.MapPost("/login", async (LoginInput input, HttpContext http, IPasswordHasher<Account> hasher, LoginFallback fallback, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            http.Response.Headers.CacheControl = "no-store";
            var store = http.RequestServices.GetService<AccountStore>();
            if (store is null) return Error(503, "Đăng nhập bằng mật khẩu cần kết nối PostgreSQL.");
            if (string.IsNullOrWhiteSpace(input.Login) || input.Login.Length > 254 || input.Password is null || input.Password.Length is < 1 or > 128)
                return InvalidLogin();
            var account = await store.FindLoginAsync(input.Login, ct);
            var hash = account?.PasswordHash;
            var result = hasher.VerifyHashedPassword(account ?? fallback.Account, hash ?? fallback.Hash, input.Password);
            if (account is null || hash is null || result == PasswordVerificationResult.Failed) return InvalidLogin();
            var session = await store.FindSessionAsync(account.Id, null, ct);
            if (session is null) return Error(403, "Tài khoản chưa được phân quyền FMS.");
            await http.SignInAsync(CookieScheme, CreatePrincipal(session));
            return Results.Ok(SessionResponse(session));
        }).RequireRateLimiting("login");

        api.MapGet("/me", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var session = GetSession(http);
            if (session is not null) return Results.Ok(SessionResponse(session));
            return Results.Ok(new
            {
                id = "demo-lecturer", name = DemoLecturerName, email = (string?)null, roles = new[] { "Lecturer" },
                isDemo = true, isSample = false, isSuperAdmin = false, assignments = Array.Empty<Assignment>(), activeAssignment = (Assignment?)null,
            });
        }).RequireAuthorization();

        api.MapPost("/scope", async (ScopeInput input, HttpContext http, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            http.Response.Headers.CacheControl = "no-store";
            var previous = GetSession(http);
            if (previous is null) return Results.Forbid();
            var store = http.RequestServices.GetRequiredService<AccountStore>();
            var session = await store.FindSessionAsync(previous.Account.Id, input.AssignmentId, ct);
            if (session?.Active?.Id != input.AssignmentId) return Results.Forbid();
            var current = await http.AuthenticateAsync(CookieScheme);
            await http.SignInAsync(CookieScheme, CreatePrincipal(session), current.Properties);
            return Results.Ok(SessionResponse(session));
        }).RequireAuthorization();

        api.MapPost("/logout", async (HttpContext http) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            await http.SignOutAsync(CookieScheme);
            return Results.NoContent();
        }).RequireAuthorization();

        if (routes.ServiceProvider.GetRequiredService<AuthOptions>().DemoEnabled)
        {
            api.MapPost("/demo", async (HttpContext http) =>
            {
                if (!IsAppRequest(http)) return Results.BadRequest();
                var identity = new ClaimsIdentity([new Claim("sub", "demo-lecturer"), new Claim("name", DemoLecturerName),
                    new Claim(RoleClaim, "Lecturer"), new Claim(DemoClaim, "true")], CookieScheme, "name", RoleClaim);
                await http.SignInAsync(CookieScheme, new ClaimsPrincipal(identity));
                return Results.NoContent();
            });
        }
    }

    internal static AccountSession? GetSession(HttpContext http) => http.Features.Get<ICurrentUser>() as AccountSession;

    private static IResult InvalidLogin() => Error(401, "Tên đăng nhập hoặc mật khẩu chưa đúng.");
    private sealed record LoginFallback(Account Account, string Hash);

    private static ClaimsPrincipal CreatePrincipal(AccountSession session)
    {
        var claims = new List<Claim> { new("sub", session.Account.Id.ToString()), new("name", session.Account.Name) };
        if (session.Active is not null)
        {
            claims.Add(new(AssignmentClaim, session.Active.Id.ToString()));
            claims.Add(new(RoleClaim, session.Active.Role));
        }
        if (session.Account.IsSuperAdmin) claims.Add(new(RoleClaim, "SuperAdmin"));
        return new(new ClaimsIdentity(claims, CookieScheme, "name", RoleClaim));
    }

    private static object SessionResponse(AccountSession session) => new
    {
        session.Account.Id, session.Account.Name, session.Account.Email,
        roles = session.Account.IsSuperAdmin ? new[] { "SuperAdmin" } : new[] { session.Active!.Role },
        isDemo = false, session.Account.IsSample, session.Account.IsSuperAdmin, session.Assignments, activeAssignment = session.Active,
    };
}
