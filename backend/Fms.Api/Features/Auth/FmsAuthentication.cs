using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Fms.Api.Features.Auth;

public static class FmsAuthentication
{
    private const string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string SchoolScheme = "school";
    private const string RoleClaim = "fms_role";
    private static readonly HashSet<string> Roles =
        ["Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary", "Admin"];

    public static void AddFmsAuthentication(this IServiceCollection services, IConfiguration config, IWebHostEnvironment environment)
    {
        var authority = config["Sso:Authority"];
        var clientId = config["Sso:ClientId"];
        var clientSecret = config["Sso:ClientSecret"];
        var ssoEnabled = Uri.TryCreate(authority, UriKind.Absolute, out var uri) && uri.Scheme == "https"
            && !string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(clientSecret);
        var demoEnabled = environment.IsDevelopment() && config.GetValue<bool>("Auth:EnableDemo");
        services.AddSingleton(new AuthOptions(ssoEnabled, demoEnabled));

        var auth = services.AddAuthentication(CookieScheme).AddCookie(options =>
        {
            options.Cookie.Name = "Fms.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(1);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        if (ssoEnabled)
        {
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
                options.TokenValidationParameters.NameClaimType = "name";
                options.TokenValidationParameters.RoleClaimType = RoleClaim;
                options.Events.OnTokenValidated = context =>
                {
                    if (context.Principal?.Identity is not ClaimsIdentity identity)
                    {
                        context.Fail("Missing identity.");
                        return Task.CompletedTask;
                    }

                    foreach (var claim in identity.FindAll(RoleClaim).ToArray()) identity.RemoveClaim(claim);
                    foreach (var role in identity.FindAll("roles").Select(item => item.Value).Distinct().Where(Roles.Contains).ToArray())
                        identity.AddClaim(new Claim(RoleClaim, role));

                    if (!identity.HasClaim(claim => claim.Type == RoleClaim)) context.Fail("No authorized FMS role.");
                    return Task.CompletedTask;
                };
                options.Events.OnRemoteFailure = context =>
                {
                    context.HandleResponse();
                    context.Response.Redirect("/login?error=sso");
                    return Task.CompletedTask;
                };
            });
        }
    }

    public static void MapFmsAuth(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/auth");
        api.MapGet("/options", (AuthOptions options, HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(options);
        });

        api.MapGet("/sso", (AuthOptions options) =>
            options.SsoEnabled
                ? Results.Challenge(new AuthenticationProperties { RedirectUri = "/" }, [SchoolScheme])
                : Results.Redirect("/login?error=unavailable"));

        api.MapGet("/me", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var user = http.User;
            return Results.Ok(new
            {
                id = user.FindFirstValue("sub"),
                name = user.Identity?.Name ?? "Người dùng FMS",
                email = user.FindFirstValue("email") ?? user.FindFirstValue("preferred_username"),
                roles = user.FindAll(RoleClaim).Select(item => item.Value).ToArray(),
                isDemo = user.HasClaim("fms_demo", "true"),
            });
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
                var identity = new ClaimsIdentity([
                    new Claim("sub", "demo-lecturer"),
                    new Claim("name", "Giảng viên mẫu"),
                    new Claim(RoleClaim, "Lecturer"),
                    new Claim("fms_demo", "true"),
                ], CookieScheme, "name", RoleClaim);
                await http.SignInAsync(CookieScheme, new ClaimsPrincipal(identity));
                return Results.NoContent();
            });
        }
    }

    private static bool IsAppRequest(HttpContext http) => http.Request.Headers["X-FMS-Request"] == "1";

    internal sealed record AuthOptions(bool SsoEnabled, bool DemoEnabled);
}
