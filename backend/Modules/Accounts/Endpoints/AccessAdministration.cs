using System.Net.Mail;
using System.Text.RegularExpressions;
using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Faculties.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Npgsql;

using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static partial class AccessAdministration
{
    internal record AccountInput(string? Username, string? Name, string? Email, string? Password,
        Guid FacultyId, string? Role, string? Department, string? Portfolio);

    internal static void MapAdministration(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/administration").RequireAuthorization();
        api.MapGet("/overview", async (HttpContext http, AccountStore store, IFacultyDirectory directory, CancellationToken ct) =>
        {
            var session = FmsAuthentication.GetSession(http);
            if (!CanManage(session)) return Results.Forbid();
            http.Response.Headers.CacheControl = "no-store";
            Guid? faculty = session!.Account.IsSuperAdmin ? null : session.Active!.FacultyId;
            var faculties = await directory.ReadFacultiesAsync(faculty, ct);
            return Results.Ok(new
            {
                faculties,
                accounts = await store.ReadAccountsAsync(faculty, faculties, ct),
            });
        });
        api.MapPost("/accounts", async (AccountInput input, HttpContext http, AccountStore store, IPasswordHasher<Account> hasher, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            var session = FmsAuthentication.GetSession(http);
            var grant = CleanGrant(new(null, input.FacultyId, input.Role, input.Department, input.Portfolio));
            if (!CanGrant(session, grant)) return Results.Forbid();
            if (!ValidGrant(grant)) return Error(400, "Hãy chọn Khoa và điền phạm vi còn thiếu của vai trò.");
            var username = input.Username?.Trim().ToLowerInvariant();
            var name = input.Name?.Trim();
            var email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim().ToLowerInvariant();
            var password = string.IsNullOrEmpty(input.Password) ? null : input.Password;
            if (username is null || !UsernamePattern().IsMatch(username) || name is null || name.Length is < 2 or > 150)
                return Error(400, "Nhập họ tên và tên đăng nhập từ 3 đến 64 ký tự, dùng chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang.");
            if (email is not null && (email.Length > 254 || !MailAddress.TryCreate(email, out var address) || address.Address != email))
                return Error(400, "Email không hợp lệ.");
            if (password is null && email is null) return Error(400, "Nhập mật khẩu hoặc email VKU cho tài khoản.");
            if (password is not null && password.Length is < 12 or > 128) return Error(400, "Mật khẩu cần từ 12 đến 128 ký tự.");
            var account = new Account(Guid.NewGuid(), username, name, email, null, false, false);
            if (password is not null) account = account with { PasswordHash = hasher.HashPassword(account, password) };
            try
            {
                var id = await store.CreateAccountAsync(account, grant, ct);
                return id is null ? Error(404, "Khoa đã chọn không còn tồn tại.") : Results.Ok(new { id = id.Value });
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            { return Error(409, "Tên đăng nhập hoặc email đã tồn tại. Dùng mục Cấp quyền cho tài khoản có sẵn."); }
        });

        api.MapPost("/assignments", async (GrantRequest input, HttpContext http, AccountStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            var session = FmsAuthentication.GetSession(http);
            var grant = CleanGrant(input);
            if (!CanGrant(session, grant)) return Results.Forbid();
            if (!ValidGrant(grant) || string.IsNullOrWhiteSpace(grant.Login) || grant.Login.Length > 254)
                return Error(400, "Nhập tài khoản, Khoa và phạm vi phù hợp với vai trò.");
            var target = await store.FindLoginAsync(grant.Login, ct);
            if (target is null || (!session!.Account.IsSuperAdmin && target.IsSuperAdmin)) return Error(404, "Không tìm thấy tài khoản có thể cấp quyền.");
            if (!session!.Account.IsSuperAdmin && target.Id == session.Account.Id) return Results.Forbid();
            try
            {
                return await store.GrantAsync(target.Id, grant, ct) switch
                {
                    GrantResult.Added => Results.NoContent(),
                    GrantResult.Duplicate => Error(409, "Tài khoản đã có vai trò này trong Khoa."),
                    _ => Error(404, "Tài khoản hoặc Khoa không còn tồn tại."),
                };
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            { return Error(404, "Tài khoản hoặc Khoa không còn tồn tại."); }
        });

        api.MapDelete("/assignments/{id:guid}", async (Guid id, HttpContext http, AccountStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            var session = FmsAuthentication.GetSession(http);
            if (!CanManage(session)) return Results.Forbid();
            Guid? faculty = session!.Account.IsSuperAdmin ? null : session.Active!.FacultyId;
            return await store.RevokeAsync(id, faculty, ct) ? Results.NoContent() : Error(404, "Quyền này không tồn tại trong phạm vi bạn quản lý.");
        });
    }

    private static GrantRequest CleanGrant(GrantRequest grant) => grant with
    {
        Department = grant.Role == "DepartmentHead" ? grant.Department?.Trim() : null,
        Portfolio = grant.Role == "ViceDean" ? grant.Portfolio : null,
    };

    private static bool ValidGrant(GrantRequest grant) => grant.FacultyId != Guid.Empty && grant.Role is not null && AccountStore.Roles.Contains(grant.Role)
        && (grant.Role != "DepartmentHead" || grant.Department is { Length: >= 2 and <= 150 })
        && (grant.Role != "ViceDean" || grant.Portfolio is "training" or "research");

    private static bool CanManage(AccountSession? session) => session?.Account.IsSuperAdmin == true || session?.Active?.Role == "Dean";
    private static bool CanGrant(AccountSession? session, GrantRequest grant) => session?.Account.IsSuperAdmin == true ||
        (session?.Active is { Role: "Dean" } active && active.FacultyId == grant.FacultyId && grant.Role is not null && AccountStore.DelegatedRoles.Contains(grant.Role));

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{2,63}$", RegexOptions.CultureInvariant)]
    internal static partial Regex UsernamePattern();
}
