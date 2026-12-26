using Fms.Shared.Http;

namespace Fms.Shared.Infrastructure;

public static class AuthorDepartment
{
    public static async Task<(Guid? Department, Refusal? Refusal)> FindAsync(Change change, string role, Guid? faculty, Guid? department)
    {
        if (role == "Secretary") return (null, null);
        await using var command = change.CreateCommand("""
            SELECT d.id,u.department_id
            FROM users u LEFT JOIN departments d ON d.id=CASE WHEN @role='DepartmentHead' THEN @department ELSE u.department_id END
                AND d.faculty_id=@faculty
            WHERE u.id=@person
            """);
        command.Parameters.AddWithValue("person", change.ActorId);
        command.Parameters.AddWithValue("role", role);
        Sql.AddId(command, "department", department);
        Sql.AddId(command, "faculty", faculty);
        var (found, membership) = (await Sql.ReadAllAsync(command,
            row => (Sql.ReadValue<Guid>(row, 0), Sql.ReadValue<Guid>(row, 1)), change.Ct)).Single();
        if (found is not null) return (found, null);
        return (null, new(409, membership is null && role == "Lecturer"
            ? "Bạn chưa có Bộ môn. Dữ liệu này do Trường gửi."
            : "Bộ môn của bạn không thuộc Khoa đang chọn. Dữ liệu này do Trường gửi."));
    }
}
