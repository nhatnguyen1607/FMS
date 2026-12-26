using Fms.Accounts;
using Fms.Advising;
using Fms.Catalog;
using Fms.Faculties;
using Fms.Lecturers;
using Fms.Shared.Interfaces;
using Fms.Teaching;
using Npgsql;

namespace Fms.Api;

/// <summary>Takes in the data of the school offices at startup: all of it, or none when it has a mistake.</summary>
internal static class SchoolDataReceiver
{
    private const long LockId = 48011961;

    /// <summary>A mistake in the data is logged and leaves the data that FMS already has, so FMS still starts.</summary>
    internal static async Task ReceiveAsync(IServiceProvider services, ILogger logger, CancellationToken ct)
    {
        try
        {
            if (await services.GetRequiredService<ISchoolDataSource>().ReadAsync(ct) is not { } data)
            {
                logger.LogInformation("Chưa có tệp dữ liệu của các phòng. FMS giữ dữ liệu đang có.");
                return;
            }
            await SaveAsync(services, data, ct);
            logger.LogInformation("Đã nhận dữ liệu của các phòng: {Faculties} Khoa, {Departments} Bộ môn, {Semesters} học kỳ, " +
                "{Courses} học phần, {Lecturers} giảng viên, {Students} sinh viên, {Sections} lớp học phần, {Quotas} định mức, " +
                "{Majors} ngành, {Programs} chương trình đào tạo, {Outcomes} PLO, {StudentClasses} lớp sinh viên, " +
                "{ClassStudents} thành viên lớp, {ClassAdvisers} giai đoạn cố vấn, {CourseResults} kết quả học phần, " +
                "{StudentSemesters} tổng kết học kỳ, {Statuses} tình trạng sinh viên, {Awards} học bổng.",
                data.Faculties.Count, data.Departments.Count,
                data.Semesters.Count, data.Courses.Count, data.Lecturers.Count, data.Students.Count,
                data.Sections.Count, data.Quotas.Count,
                data.Majors.Count, data.Programs.Count, data.ProgramOutcomes.Count, data.StudentClasses.Count,
                data.ClassStudents.Count, data.ClassAdvisers.Count, data.CourseResults.Count, data.StudentSemesters.Count,
                data.StudentStatuses.Count, data.Scholarships.Count);
        }
        catch (SchoolDataException ex)
        {
            logger.LogError("Dữ liệu của các phòng có lỗi nên FMS chưa nhận dòng nào và giữ dữ liệu đang có:\n{Problems}", ex.Message);
        }
    }

    private static async Task SaveAsync(IServiceProvider services, SchoolData data, CancellationToken ct)
    {
        await using var connection = await services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using (var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(@id)", connection, transaction))
        {
            command.Parameters.AddWithValue("id", LockId);
            await command.ExecuteNonQueryAsync(ct);
        }

        // Each part looks up codes that the parts before it saved.
        var delivery = new SchoolDelivery(data, connection, transaction);
        await FacultiesModule.ReceiveAsync(services, delivery, ct);
        await CatalogModule.ReceiveAsync(services, delivery, ct);
        await AccountsModule.ReceiveAsync(services, delivery, ct);
        await AdvisingModule.ReceiveAsync(services, delivery, ct);
        await LecturersModule.ReceiveAsync(services, delivery, ct);
        await TeachingModule.ReceiveAsync(services, delivery, ct);
        await transaction.CommitAsync(ct);
    }
}
