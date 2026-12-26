using System.Globalization;
using Fms.EOffice.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Http;

namespace Fms.EOffice.Endpoints;

internal sealed record RequestInput(IFormCollection Form)
{
    internal string Kind => Form["kind"].ToString();
    internal bool Submit => IsTrue("submit");
    internal bool RemoveFile => IsTrue("removeFile");
    internal VersionCheck Version => VersionCheck.From(Form["version"]);

    internal (RequestContent? Content, Refusal? Refusal) Read(string kind)
    {
        var title = InputText.Trim(Form["title"]);
        var content = InputText.Trim(Form["content"]);
        if (!InputText.HasLength(title, 2, 200)) return (null, new(400, "Tiêu đề cần từ 2 đến 200 ký tự."));
        if (!InputText.HasLength(content, 2, 5000)) return (null, new(400, "Nội dung cần từ 2 đến 5.000 ký tự."));
        DateOnly? startsOn = null;
        DateOnly? endsOn = null;
        Guid? student = null;
        long? amount = null;
        if (kind is "LEAVE" or "TRAVEL" || (kind == RequestKind.Referral &&
            (!string.IsNullOrEmpty(Form["startsOn"]) || !string.IsNullOrEmpty(Form["endsOn"]))))
        {
            startsOn = Day("startsOn");
            endsOn = Day("endsOn");
            if (startsOn is null || endsOn is null || endsOn < startsOn)
                return (null, new(400, "Hãy nhập ngày bắt đầu và ngày kết thúc hợp lệ."));
        }

        if (kind == RequestKind.Referral)
        {
            if (!Guid.TryParse(Form["studentId"], out var id)) return (null, new(400, "Hãy chọn một sinh viên của Khoa."));
            student = id;
        }
        if (kind == "PURCHASE")
        {
            if (!long.TryParse(Form["amount"], NumberStyles.None, CultureInfo.InvariantCulture, out var dong) ||
                dong is < 1 or > 999_999_999_999)
                return (null, new(400, "Số tiền phải là số nguyên từ 1 đến 999.999.999.999 đồng."));
            amount = dong;
        }
        return (new(title, content, startsOn, endsOn, amount, student), null);
    }

    internal ProposedClassChange ReadClassChange() => new(
        Guid.TryParse(Form["semesterId"], out var id) ? id : Guid.Empty, InputText.Trim(Form["classCode"]),
        Day("oldDate"), Period("oldFirstPeriod"), Day("newDate"), Period("newFirstPeriod"), Period("newLastPeriod"),
        InputText.Trim(Form["newRoom"]));

    private DateOnly? Day(string key) => QueryValues.TryReadDay(Form[key], out var day) ? day : null;

    private short? Period(string key) => short.TryParse(Form[key], NumberStyles.None, CultureInfo.InvariantCulture,
        out var period) && period is >= 1 and <= 20 ? period : null;

    private bool IsTrue(string key) => Form[key] == "true";
}
