using Fms.Accounts;
using Fms.Advising;
using Fms.Catalog;
using Fms.Faculties;
using Fms.Lecturers;
using Fms.Shared.Interfaces;
using Fms.Teaching;
using Npgsql;

namespace Fms.Api;

/// <summary>Takes in the data of the school offices, at startup and when an Admin asks: all of it, or none when it has a mistake.</summary>
internal sealed class SchoolDataReceiver(IServiceProvider services, ISchoolDataSource source, NpgsqlDataSource database,
    IHostApplicationLifetime lifetime, ILogger<SchoolDataReceiver> logger) : ISchoolDataReceiver
{
    private const long LockId = 48011961;

    /// <summary>A load goes on when the browser stops waiting, so it only listens to FMS itself.</summary>
    private CancellationToken Ct => lifetime.ApplicationStopping;

    internal Task ReceiveAtStartAsync() => ReceiveAsync(Actor.System, waits: true);

    public Task<SchoolDataOutcome?> TryReceiveAsync(Actor actor) => ReceiveAsync(actor, waits: false);

    /// <summary>A mistake in the data is logged and leaves the data that FMS already has, so FMS still starts.</summary>
    private async Task<SchoolDataOutcome?> ReceiveAsync(Actor actor, bool waits)
    {
        await using var connection = await database.OpenConnectionAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        if (!await LockAsync(connection, transaction, waits)) return null;
        try
        {
            if (await source.ReadAsync(Ct) is not { } data)
            {
                logger.LogInformation("Chưa có tệp dữ liệu của các phòng. FMS giữ dữ liệu đang có.");
                return SchoolDataOutcome.Nothing;
            }
            await SaveAsync(new(data, connection, transaction));
            var received = Count(data);
            await AccountsModule.RecordDeliveryAsync(services, connection, transaction, actor, new(received, []), Ct);
            await transaction.CommitAsync(Ct);
            logger.LogInformation("Đã nhận dữ liệu của các phòng: {Rows} dòng.", received.Values.Sum());
            return new(received, []);
        }
        catch (SchoolDataException ex)
        {
            await transaction.RollbackAsync(Ct);
            logger.LogError("Dữ liệu của các phòng có lỗi nên FMS chưa nhận dòng nào và giữ dữ liệu đang có:\n{Problems}", ex.Message);
            await using var report = await connection.BeginTransactionAsync(Ct);
            var outcome = new SchoolDataOutcome(null, ex.Problems);
            await AccountsModule.RecordDeliveryAsync(services, connection, report, actor, outcome, Ct);
            await report.CommitAsync(Ct);
            return outcome;
        }
    }

    private async Task<bool> LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, bool waits)
    {
        await using var command = new NpgsqlCommand(waits
            ? "SELECT true FROM (SELECT pg_advisory_xact_lock(@id)) held"
            : "SELECT pg_try_advisory_xact_lock(@id)", connection, transaction)
        { CommandTimeout = 0 };
        command.Parameters.AddWithValue("id", LockId);
        return (bool)(await command.ExecuteScalarAsync(Ct))!;
    }

    private async Task SaveAsync(SchoolDelivery delivery)
    {
        // Each part looks up codes that the parts before it saved.
        await FacultiesModule.ReceiveAsync(services, delivery, Ct);
        await CatalogModule.ReceiveAsync(services, delivery, Ct);
        await AccountsModule.ReceiveAsync(services, delivery, Ct);
        await AdvisingModule.ReceiveAsync(services, delivery, Ct);
        await LecturersModule.ReceiveAsync(services, delivery, Ct);
        await TeachingModule.ReceiveAsync(services, delivery, Ct);
    }

    /// <summary>Kinds of data that were not sent are left out.</summary>
    private static Dictionary<string, int> Count(SchoolData data) => new[]
    {
        ("faculties", data.Faculties.Count), ("departments", data.Departments.Count), ("semesters", data.Semesters.Count),
        ("majors", data.Majors.Count), ("courses", data.Courses.Count), ("programs", data.Programs.Count),
        ("programCourses", data.ProgramCourses.Count), ("programOutcomes", data.ProgramOutcomes.Count),
        ("lecturers", data.Lecturers.Count), ("students", data.Students.Count), ("studentStatuses", data.StudentStatuses.Count),
        ("sections", data.Sections.Count), ("quotas", data.Quotas.Count), ("studentClasses", data.StudentClasses.Count),
        ("classStudents", data.ClassStudents.Count), ("classAdvisers", data.ClassAdvisers.Count),
        ("courseResults", data.CourseResults.Count), ("studentSemesters", data.StudentSemesters.Count),
        ("scholarships", data.Scholarships.Count),
    }.Where(kind => kind.Item2 > 0).ToDictionary(kind => kind.Item1, kind => kind.Item2);
}
