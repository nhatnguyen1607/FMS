using Fms.Shared.Http;

namespace Fms.Advising.Models;

internal static class AdvisingRules
{
    internal static readonly Refusal FutureDay = new(400, "Ngày ghi nhận không được sau hôm nay.");
    internal static readonly Refusal WrongStudent = new(400, "Sinh viên này không thuộc lớp.");
    internal static readonly Refusal Left = new(400, "Sinh viên này đã tốt nghiệp hoặc bị buộc thôi học, không ghi tư vấn mới.");

    internal static bool Warnings(AdvisingScope scope) => Results(scope) || scope.Role == "DepartmentHead";
    internal static bool Allowed(AdvisingScope scope) => WholeFaculty(scope) || scope.Role is "Admin" or "DepartmentHead" or "Lecturer";
    internal static bool WholeFaculty(AdvisingScope scope) => Export(scope)
        || scope.Role == "ViceDean" && scope.Active.Portfolio == "training";
    internal static bool Results(AdvisingScope scope) => WholeFaculty(scope) || scope.Role == "Lecturer";
    internal static bool Grades(AdvisingScope scope) => WholeFaculty(scope) || scope.Role == "DepartmentHead";
    internal static bool Export(AdvisingScope scope) => scope.Role is "Dean" or "Secretary";
    internal static bool Writer(AdvisingScope scope) => scope.Role == "Lecturer";
    internal static bool CanWrite(AdvisingScope scope, Guid? adviser) => Writer(scope) && adviser == scope.Person;
    internal static bool CanEdit(AdvisingScope scope, Guid? adviser, Guid writer) => CanWrite(scope, adviser) && writer == scope.Person;
}
