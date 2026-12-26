namespace Fms.Shared.Http;

public static class RoleLabels
{
    public static string DisplayName(string role) => role switch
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
