using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Accounts.Data;

/// <summary>SQL fragments and row readers shared by the stores. Queries call the person u and the assignment a.</summary>
internal static class AccountSql
{
    internal const string AssignmentColumns = "a.id,a.role,a.faculty_id,f.name,a.department_id,d.name,a.portfolio";
    internal const string AssignmentJoins = "LEFT JOIN faculties f ON f.id=a.faculty_id LEFT JOIN departments d ON d.id=a.department_id";
    internal const string AssignmentOrder = "f.name,a.role,a.id";
    internal const string VisibleToDean = """
        NOT EXISTS (SELECT 1 FROM assignments admin WHERE admin.user_id=u.id AND admin.role='Admin')
        AND (
            EXISTS (SELECT 1 FROM assignments own WHERE own.user_id=u.id AND own.faculty_id=@scope)
            OR EXISTS (SELECT 1 FROM departments member WHERE member.id=u.department_id AND member.faculty_id=@scope)
            OR (u.department_id IS NULL AND NOT EXISTS (SELECT 1 FROM assignments any_grant WHERE any_grant.user_id=u.id))
        )
        """;

    /// <summary>Somebody who can still work in FMS although the newest list of the personnel office leaves them out.</summary>
    internal const string NoLongerReceived = """
        (u.status='ACTIVE' AND (u.last_received_at < (SELECT max(last_received_at) FROM users)) IS TRUE
            AND EXISTS (SELECT 1 FROM assignments still WHERE still.user_id=u.id))
        """;

    /// <summary>
    /// Somebody in the newest list of the personnel office who never had a role. A role that an Admin took away stays away.
    /// </summary>
    internal const string WaitsForLecturerRole = """
        (u.status='ACTIVE' AND u.department_id IS NOT NULL AND u.last_received_at=(SELECT max(last_received_at) FROM users)
            AND NOT EXISTS (SELECT 1 FROM assignments held WHERE held.user_id=u.id)
            AND NOT EXISTS (SELECT 1 FROM audit_logs taken WHERE taken.record_type='assignments' AND taken.action='assignment.revoked'
                AND taken.old_value->>'userId'=u.id::text))
        """;

    internal static Assignment ReadAssignment(NpgsqlDataReader reader, int offset) =>
        new(reader.GetGuid(offset), reader.GetString(offset + 1), ReadNullable<Guid?>(reader, offset + 2),
            ReadNullable<string>(reader, offset + 3), ReadNullable<Guid?>(reader, offset + 4),
            ReadNullable<string>(reader, offset + 5), ReadNullable<string>(reader, offset + 6));

    internal static T? ReadNullable<T>(NpgsqlDataReader reader, int index) =>
        reader.IsDBNull(index) ? default : reader.GetFieldValue<T>(index);
}
