using System.Globalization;

namespace Fms.Shared.Http;

/// <summary>Why a change was not made, with the HTTP status that fits.</summary>
public sealed record Refusal(int Status, string Message)
{
    public static readonly Refusal Missing = new(404, "Không tìm thấy trong phạm vi của bạn.");
    public static readonly Refusal NotAllowed = new(403, "Bạn không có quyền thực hiện thao tác này.");
    public static readonly Refusal Outdated = new(409, "Dữ liệu vừa được người khác thay đổi. Hãy tải lại trang rồi thử lại.");
}

/// <summary>The version of the record that the person had on screen. Null when the request did not send one.</summary>
public sealed record VersionCheck(DateTimeOffset? Read)
{
    public Refusal? Check(DateTimeOffset current) => Read == current ? null : Refusal.Outdated;

    /// <summary>Reads the version from the text field of a form.</summary>
    public static VersionCheck From(string? text) =>
        new(DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, out var read) ? read : null);
}
