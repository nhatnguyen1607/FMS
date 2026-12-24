using Npgsql;

namespace Fms.Api.Tests;

public sealed class FoundationConstraintTests(DatabaseFixture database)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("23514", "INSERT INTO faculties (name) VALUES (' Leading')")]
    [InlineData("23514", "INSERT INTO faculties (name) VALUES ('x')")]
    [InlineData("23514", "INSERT INTO faculties (name) VALUES (repeat('x',151))")]
    [InlineData("23502", "INSERT INTO faculties DEFAULT VALUES")]
    [InlineData("23505", "INSERT INTO faculties (name) SELECT upper(name) FROM faculties WHERE id=@faculty")]
    [InlineData("23505", "UPDATE faculties SET code=@label, updated_at = now() WHERE id IN (@faculty,@other_faculty)")]
    [InlineData("23514", "INSERT INTO departments (faculty_id,name) VALUES (@faculty,'Trailing ')")]
    [InlineData("23514", "INSERT INTO departments (faculty_id,name) VALUES (@faculty,'x')")]
    [InlineData("23514", "INSERT INTO departments (faculty_id,name) VALUES (@faculty,repeat('x',151))")]
    [InlineData("23502", "INSERT INTO departments (name) VALUES (@label)")]
    [InlineData("23502", "INSERT INTO departments (faculty_id) VALUES (@faculty)")]
    [InlineData("23503", "INSERT INTO departments (faculty_id,name) VALUES (@missing,@label)")]
    [InlineData("23505", "INSERT INTO departments (faculty_id,name) SELECT faculty_id,upper(name) FROM departments WHERE id=@department")]
    [InlineData("23505", "UPDATE departments SET code=@label, updated_at = now() WHERE id IN (@department,@other_department)")]
    [InlineData("23514", "INSERT INTO users (full_name,email) VALUES (@label,'Upper@example.test')")]
    [InlineData("23514", "INSERT INTO users (full_name,email) VALUES (@label,' user@example.test ')")]
    [InlineData("23514", "INSERT INTO users (full_name) VALUES (@label)")]
    [InlineData("23502", "INSERT INTO users (staff_code) VALUES (@label)")]
    [InlineData("23514", "INSERT INTO users (full_name,staff_code,google_id) VALUES (@label,@label,@label)")]
    [InlineData("23514", "INSERT INTO users (full_name,staff_code,status) VALUES (@label,@label,'PENDING')")]
    [InlineData("23502", "INSERT INTO users (full_name,staff_code,status) VALUES (@label,@label,NULL)")]
    [InlineData("23503", "INSERT INTO users (full_name,staff_code,department_id) VALUES (@label,@label,@missing)")]
    [InlineData("23505", "UPDATE users SET staff_code=@label, updated_at = now() WHERE id IN (@user,@actor)")]
    [InlineData("23505", "UPDATE users SET email=concat(@label,'@example.test'), updated_at = now() WHERE id IN (@user,@actor)")]
    [InlineData("23505", """
        UPDATE users SET google_id=@label,email=concat(id,'-',@label,'@example.test'), updated_at = now()
        WHERE id IN (@user,@actor)
        """)]
    [InlineData("23502", "INSERT INTO assignments (user_id,role) VALUES (NULL,'Admin')")]
    [InlineData("23502", "INSERT INTO assignments (user_id,faculty_id) VALUES (@user,@faculty)")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@user,'Other',@faculty)")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@user,'Admin',@faculty)")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role) VALUES (@user,'Lecturer')")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@user,'DepartmentHead',@faculty)")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id,department_id) VALUES (@user,'Lecturer',@faculty,@department)")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@user,'ViceDean',@faculty)")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id,portfolio) VALUES (@user,'ViceDean',@faculty,'other')")]
    [InlineData("23514", "INSERT INTO assignments (user_id,role,faculty_id,portfolio) VALUES (@user,'Dean',@faculty,'training')")]
    [InlineData("23503", "INSERT INTO assignments (user_id,role,faculty_id,department_id) VALUES (@user,'DepartmentHead',@faculty,@other_department)")]
    [InlineData("23503", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@user,'Secretary',@missing)")]
    [InlineData("23503", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@missing,'Secretary',@faculty)")]
    [InlineData("23503", "INSERT INTO assignments (user_id,role,faculty_id,granted_by) VALUES (@user,'Secretary',@faculty,@missing)")]
    [InlineData("23505", "INSERT INTO assignments (user_id,role) VALUES (@actor,'Admin')")]
    [InlineData("23505", "INSERT INTO assignments (user_id,role,faculty_id) VALUES (@user,'Lecturer',@faculty)")]
    [InlineData("23503", "INSERT INTO audit_logs (user_id,action,record_type,record_id) VALUES (@missing,'add','users',@user)")]
    [InlineData("23502", "INSERT INTO audit_logs (action,record_type,record_id) VALUES (NULL,'users',@user)")]
    [InlineData("23502", "INSERT INTO audit_logs (action,record_type,record_id) VALUES ('add',NULL,@user)")]
    [InlineData("23502", "INSERT INTO audit_logs (action,record_type,record_id) VALUES ('add','users',NULL)")]
    public async Task Invalid_foundation_rows_are_refused(string sqlState, string sql)
    {
        RequireDatabase();
        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("label", $"test-{Guid.NewGuid():N}");
        command.Parameters.AddWithValue("faculty", database.OwnFaculty);
        command.Parameters.AddWithValue("other_faculty", database.OtherFaculty);
        command.Parameters.AddWithValue("department", database.OwnDepartment);
        command.Parameters.AddWithValue("other_department", database.OtherDepartment);
        command.Parameters.AddWithValue("user", database.UserFor("Lecturer"));
        command.Parameters.AddWithValue("actor", database.UserFor("Admin"));
        command.Parameters.AddWithValue("missing", Guid.NewGuid());
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Equal(sqlState, error.SqlState);
    }

    [Theory]
    [InlineData("UPDATE audit_logs SET action='change' WHERE id=@id")]
    [InlineData("DELETE FROM audit_logs WHERE id=@id")]
    [InlineData("TRUNCATE audit_logs")]
    public async Task History_accepts_inserts_but_cannot_be_changed(string sql)
    {
        RequireDatabase();
        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var insert = new NpgsqlCommand(
            "INSERT INTO audit_logs (user_id,action,record_type,record_id) VALUES (@user,'add','users',@user) RETURNING id",
            connection, transaction);
        insert.Parameters.AddWithValue("user", database.UserFor("Admin"));
        var id = (Guid)(await insert.ExecuteScalarAsync(Cancel))!;
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Equal("audit_logs is append-only", error.MessageText);
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the foundation constraint tests.");
}
