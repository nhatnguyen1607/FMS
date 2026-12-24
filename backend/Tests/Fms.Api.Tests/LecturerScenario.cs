using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fms.Api.Tests;

/// <summary>Requests to the lecturer endpoints that several test classes share.</summary>
internal static class LecturerScenario
{
    internal const string LecturersPath = "/api/v1/lecturers";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    internal static object Qualification(string title = "Tiến sĩ", string kind = "EDUCATION", string? fieldOfStudy = null,
        string issuer = "Đại học Đà Nẵng", int? issuedYear = 2015) => new { kind, title, fieldOfStudy, issuer, issuedYear };

    internal static async Task<Guid> AddQualificationAsync(HttpClient browser, Guid userId, object qualification)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{LecturersPath}/{userId}/qualifications", qualification);
        using var response = await browser.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    internal static Task<JsonElement> ReadAsync(HttpClient browser, Guid userId) =>
        browser.GetFromJsonAsync<JsonElement>($"{LecturersPath}/{userId}", Cancel);

    internal static async Task<HttpStatusCode> GetStatusAsync(HttpClient browser, string path)
    {
        using var response = await browser.GetAsync(path, Cancel);
        return response.StatusCode;
    }

    internal static async Task<(HttpStatusCode Status, string? Detail)> WriteAsync(HttpClient browser, HttpMethod method,
        string path, object? body = null, bool includeHeader = true)
    {
        using var request = DatabaseFixture.CreateWriteRequest(method, path, body, includeHeader);
        using var response = await browser.SendAsync(request, Cancel);
        var detail = response.IsSuccessStatusCode
            ? null
            : (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("detail").GetString();
        return (response.StatusCode, detail);
    }

    internal static async Task SwitchAsync(HttpClient browser, Guid assignmentId) =>
        Assert.Equal(HttpStatusCode.OK, await DatabaseFixture.WriteAsync(browser, HttpMethod.Post, "/api/v1/auth/scope", new { assignmentId }));

    internal static string?[] ReadTexts(JsonElement element, string property) =>
        [.. element.GetProperty(property).EnumerateArray().Select(item => item.GetString())];
}
