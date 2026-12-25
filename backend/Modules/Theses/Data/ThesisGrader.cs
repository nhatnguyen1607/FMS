using Fms.Lecturers.Interfaces;
using Fms.Shared.Infrastructure;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>
/// Works out final scores from the approved weights and pass mark. A thesis that has a final score keeps it when the numbers change
/// later, so nobody passes or fails twice.
/// </summary>
internal sealed class ThesisGrader(ITeachingStandards standards, IFacultyLimits limits) : IRuleFollower
{
    /// <summary>Returns null as long as one of the numbers is not approved.</summary>
    internal async Task<GradeStandard?> FindStandardAsync(NpgsqlConnection connection, Guid facultyId, short academicYear, CancellationToken ct)
    {
        var weights = (await standards.ReadCoefficientsAsync(connection, facultyId, academicYear, ct)).ToLookup(item => item.Code, item => item.Value);
        var passMark = await limits.FindAsync(connection, facultyId, academicYear, RuleCodes.PassMark, ct);
        string[] codes = [RuleCodes.SupervisorWeight, RuleCodes.ReviewerWeight, RuleCodes.CouncilWeight];
        return passMark is { } mark && codes.All(weights.Contains)
            ? new(weights[codes[0]].Single(), weights[codes[1]].Single(), weights[codes[2]].Single(), mark)
            : null;
    }

    /// <summary>Grades the theses that were scored before the numbers were approved.</summary>
    public async Task ApplyAsync(Change change, Guid facultyId, short academicYear)
    {
        if (await FindStandardAsync(change.Connection, facultyId, academicYear, change.Ct) is not { } standard) return;
        await using var command = change.CreateCommand($"""
            SELECT t.id,t.supervisor_id,t.supervisor_score,t.reviewer_score,t.council_score
            FROM theses t JOIN departments d ON d.id=t.department_id JOIN semesters sem ON sem.id=t.semester_id
            WHERE d.faculty_id=@faculty AND sem.academic_year=@year AND t.status='{ThesisStatus.InProgress}'
                AND num_nulls(t.supervisor_score,t.reviewer_score,t.council_score)=0 ORDER BY t.id FOR UPDATE OF t
            """);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("year", academicYear);
        var scored = await Sql.ReadAllAsync(command, reader => (Id: reader.GetGuid(0), SupervisorId: reader.GetGuid(1),
            Result: standard.Grade(reader.GetDecimal(2), reader.GetDecimal(3), reader.GetDecimal(4))), change.Ct);
        foreach (var (id, supervisorId, result) in scored)
        {
            await SaveAsync(change, id, result.Final, result.Status);
            await change.RecordAsync("thesis.graded", "theses", id, new { status = ThesisStatus.InProgress }, new { result.Final, result.Status });
            await change.NotifyAsync("thesis.graded", "theses", id, [supervisorId]);
        }
    }

    internal static async Task SaveAsync(Change change, Guid thesisId, decimal final, string status)
    {
        await using var command = change.CreateCommand(
            "UPDATE theses SET final_score=@final, status=@status, updated_at=clock_timestamp() WHERE id=@id");
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("final", final);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
