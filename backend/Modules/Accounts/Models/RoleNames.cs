namespace Fms.Accounts.Models;

internal static class RoleNames
{
    internal static readonly HashSet<string> All = ["Admin", "Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary"];

    internal static string DisplayName(string role) => role switch
    {
        "Dean" => "Trưởng khoa",
        "ViceDean" => "Phó Trưởng khoa",
        "DepartmentHead" => "Trưởng Bộ môn",
        "Lecturer" => "Giảng viên",
        "Secretary" => "Giáo vụ Khoa",
        "Admin" => "Admin IT",
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };
}
