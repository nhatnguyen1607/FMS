using Fms.Shared.Http;
using Microsoft.AspNetCore.Http;

namespace Fms.Advising.Models;

internal sealed record EntryInput(IFormCollection Form)
{
    internal const string Meeting = "CLASS_MEETING";
    internal const string Counselling = "COUNSELLING";

    internal Guid? ClassId => Guid.TryParse(Form["classId"], out var id) ? id : null;
    internal string Kind => Form["kind"].ToString();
    internal VersionCheck Version => VersionCheck.From(Form["version"]);
    internal bool RemoveFile => Form["removeFile"] == "true";

    internal static bool ValidKind(string kind) => kind is Meeting or Counselling;

    internal (EntryText? Text, Refusal? Error) Read(string kind, DateOnly today)
    {
        if (!ValidKind(kind)) return (null, new(400, "Hãy chọn loại ghi nhận hợp lệ."));
        if (!QueryValues.TryReadDay(Form["heldOn"], out var day) || day is null)
            return (null, new(400, "Hãy nhập ngày ghi nhận hợp lệ."));
        if (day > today) return (null, AdvisingRules.FutureDay);
        if (!QueryValues.TryReadId(Form["studentId"], out var student)
            || (student is not null) != (kind == Counselling))
            return (null, new(400, kind == Counselling ? "Hãy chọn một sinh viên của lớp." : "Biên bản họp lớp không chọn sinh viên."));

        var content = InputText.Trim(Form["content"]);
        var followUp = InputText.Trim(Form["followUp"]);
        if (!InputText.HasLength(content, 2, 5000)) return (null, new(400, "Nội dung cần từ 2 đến 5.000 ký tự."));
        if (followUp is not null && !InputText.HasLength(followUp, 2, 2000))
            return (null, new(400, "Hướng xử lý cần từ 2 đến 2.000 ký tự."));
        return (new(day.Value, student, content, followUp), null);
    }
}

internal sealed record EntryText(DateOnly HeldOn, Guid? StudentId, string Content, string? FollowUp);
