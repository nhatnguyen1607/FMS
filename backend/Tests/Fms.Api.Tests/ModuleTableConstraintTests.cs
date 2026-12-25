using Npgsql;

namespace Fms.Api.Tests;

public sealed class ModuleTableConstraintTests(DatabaseFixture database)
{
    private const string ValidRows = """
        INSERT INTO semesters (id,code,academic_year,starts_on,ends_on) VALUES
            (@semester,'20981',2098,'2098-08-17','2098-12-27'), (@next_semester,'20982',2098,'2099-01-11','2099-05-30');
        INSERT INTO majors (id,faculty_id,code,name) VALUES (@major,@faculty,'KTPM','Software engineering');
        INSERT INTO courses (id,department_id,major_id,code,name,credits) VALUES (@course,@department,@major,'IT4010','Databases',3);
        INSERT INTO students (id,faculty_id,student_code,full_name) VALUES (@student,@faculty,'22IT001','Test student');
        INSERT INTO files (id,file_name,content_type,size_bytes,storage_key,uploaded_by)
            VALUES (@file,'evidence.pdf','application/pdf',10,'key-1',@lecturer);
        INSERT INTO teaching_plans (id,department_id,semester_id) VALUES (@plan,@department,@semester);
        INSERT INTO course_sections (id,plan_id,course_id,class_code,student_count) VALUES (@section,@plan,@course,'IT4010-01',60);
        INSERT INTO section_sessions (section_id,weekday,first_period,last_period,room) VALUES (@section,1,1,3,'A101');
        INSERT INTO teaching_assignments (section_id,lecturer_id) VALUES (@section,@lecturer);
        INSERT INTO faculty_rules (faculty_id,academic_year,kind,code,value) VALUES (@faculty,2026,'QUOTA','test',1);
        INSERT INTO lecturer_majors (user_id,major_id) VALUES (@lecturer,@major);
        INSERT INTO lecturer_workloads (user_id,academic_year) VALUES (@lecturer,2026);
        INSERT INTO thesis_councils (id,department_id,semester_id,name) VALUES (@council,@department,@semester,'Council 1');
        INSERT INTO thesis_council_members (council_id,lecturer_id,role) VALUES (@council,@lecturer,'CHAIR');
        INSERT INTO theses (id,student_id,semester_id,department_id,supervisor_id,council_id,title_vi,title_en)
            VALUES (@thesis,@student,@semester,@department,@lecturer,@council,'Attempt 1','Attempt 1');
        INSERT INTO thesis_milestones (thesis_id,step,due_on) VALUES (@thesis,1,'2026-09-15');
        INSERT INTO research_outputs (id,declared_by,academic_year,category,title,doi_or_code,total_authors,evidence_file_id)
            VALUES (@output,@lecturer,2026,'SCOPUS','A paper','10.1/abc',2,@file);
        INSERT INTO research_authors (output_id,lecturer_id,author_role) VALUES (@output,@lecturer,'FIRST_CORR');
        INSERT INTO programs (id,major_id,code,name,first_cohort) VALUES (@program,@major,'KTPM-2098','Programme',2098);
        INSERT INTO program_courses (program_id,course_id,knowledge_block) VALUES (@program,@course,'Core');
        INSERT INTO program_outcomes (id,program_id,code,content) VALUES (@plo,@program,'PLO1','First text');
        INSERT INTO syllabuses (id,course_id,version_no,file_id,written_by) VALUES (@syllabus,@course,1,@file,@lecturer);
        INSERT INTO course_outcomes (id,syllabus_id,position,code,content) VALUES (@clo,@syllabus,1,'CLO1','Text');
        INSERT INTO outcome_links (course_outcome_id,program_outcome_id) VALUES (@clo,@plo);
        """;

    private const string NewAttempt = """
        INSERT INTO theses (student_id,semester_id,department_id,supervisor_id,title_vi,title_en)
        VALUES (@student,@next_semester,@department,@lecturer,'Attempt 2','Attempt 2')
        """;

    private const string FailThesis = "UPDATE theses SET status='FAILED' WHERE id=@thesis;";
    private const string PassThesis = "UPDATE theses SET status='PASSED',final_score=8 WHERE id=@thesis;";
    private const string ApprovePlan =
        "UPDATE teaching_plans SET status='DEAN_APPROVED',reviewed_by=@other,reviewed_at=now() WHERE id=@plan;";

    private const string ApproveSyllabus =
        "UPDATE syllabuses SET status='APPROVED',approved_by=@other,approved_at=now() WHERE id=@syllabus;";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("semesters_code_check", "UPDATE semesters SET code='2026-1' WHERE id=@semester")]
    [InlineData("semesters_code_key", "UPDATE semesters SET code='20981' WHERE id=@next_semester")]
    [InlineData("semesters_code_year", "UPDATE semesters SET academic_year=2025 WHERE id=@semester")]
    [InlineData("semesters_dates", "UPDATE semesters SET ends_on=starts_on WHERE id=@semester")]
    [InlineData("majors_name", "INSERT INTO majors (faculty_id,code,name) VALUES (@faculty,'X1','SOFTWARE ENGINEERING')")]
    [InlineData("majors_code_key", "INSERT INTO majors (faculty_id,code,name) VALUES (@faculty,'KTPM','Another major')")]
    [InlineData("courses_code_key", "INSERT INTO courses (department_id,code,name,credits) VALUES (@department,'IT4010','Copy',3)")]
    [InlineData("courses_credits_check", "UPDATE courses SET credits=0 WHERE id=@course")]
    [InlineData("students_student_code_key", "INSERT INTO students (faculty_id,student_code,full_name) VALUES (@faculty,'22IT001','Copy')")]
    [InlineData("students_email_check", "UPDATE students SET email='Upper@example.test' WHERE id=@student")]
    public Task Invalid_catalog_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("files_size_bytes_check", "UPDATE files SET size_bytes=0 WHERE id=@file")]
    [InlineData("files_storage_key_key", """
        INSERT INTO files (file_name,content_type,size_bytes,storage_key,uploaded_by) VALUES ('b.pdf','application/pdf',1,'key-1',@lecturer)
        """)]
    [InlineData("notifications_user_id_fkey", "INSERT INTO notifications (user_id,kind,record_type,record_id) VALUES (@missing,'test','teaching_plans',@plan)")]
    [InlineData("notifications_kind_check", "INSERT INTO notifications (user_id,kind,record_type,record_id) VALUES (@lecturer,'','teaching_plans',@plan)")]
    public Task Invalid_files_and_notifications_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("lecturer_majors_pkey", "INSERT INTO lecturer_majors (user_id,major_id) VALUES (@lecturer,@major)")]
    [InlineData("faculty_rules_once", "INSERT INTO faculty_rules (faculty_id,academic_year,kind,code,value) VALUES (@faculty,2026,'QUOTA','test',2)")]
    [InlineData("faculty_rules_kind_check", "UPDATE faculty_rules SET kind='OTHER' WHERE faculty_id=@faculty")]
    [InlineData("faculty_rules_range", "UPDATE faculty_rules SET min_value=2,max_value=1 WHERE faculty_id=@faculty")]
    [InlineData("faculty_rules_approval", "UPDATE faculty_rules SET approved_by=@other WHERE faculty_id=@faculty")]
    [InlineData("lecturer_workloads_once", "INSERT INTO lecturer_workloads (user_id,academic_year) VALUES (@lecturer,2026)")]
    [InlineData("lecturer_workloads_closing", "UPDATE lecturer_workloads SET teaching_hours=10 WHERE user_id=@lecturer")]
    [InlineData("lecturer_workloads_closed_quota", """
        UPDATE lecturer_workloads SET teaching_hours=1,thesis_hours=1,research_hours=1,overtime_hours=0,
            approved_by=@other,approved_at=now(),faculty_id=@faculty WHERE user_id=@lecturer
        """)]
    [InlineData("lecturer_workloads_closing", """
        UPDATE lecturer_workloads SET teaching_quota=1,research_quota=1,reduction_hours=0,teaching_hours=1,thesis_hours=1,
            research_hours=1,overtime_hours=0,approved_by=@other,approved_at=now() WHERE user_id=@lecturer
        """)]
    public Task Invalid_rules_and_workloads_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("teaching_plans_once", "INSERT INTO teaching_plans (department_id,semester_id) VALUES (@department,@semester)")]
    [InlineData("teaching_plans_status_check", ApprovePlan + "UPDATE teaching_plans SET status='APPROVED',review_note='x' WHERE id=@plan")]
    [InlineData("teaching_plans_review", "UPDATE teaching_plans SET reviewed_by=@other WHERE id=@plan")]
    [InlineData("teaching_plans_reviewed", "UPDATE teaching_plans SET status='DEAN_APPROVED' WHERE id=@plan")]
    [InlineData("teaching_plans_reason", "UPDATE teaching_plans SET status='REJECTED',reviewed_by=@other,reviewed_at=now() WHERE id=@plan")]
    [InlineData("teaching_plans_reason", ApprovePlan + "UPDATE teaching_plans SET status='DRAFT' WHERE id=@plan")]
    [InlineData("teaching_plans_review_note_check", ApprovePlan + "UPDATE teaching_plans SET status='DRAFT',review_note=' ' WHERE id=@plan")]
    [InlineData("course_sections_once", "INSERT INTO course_sections (plan_id,course_id,class_code,student_count) VALUES (@plan,@course,'IT4010-01',1)")]
    [InlineData("course_sections_student_count_check", "UPDATE course_sections SET student_count=-1 WHERE id=@section")]
    [InlineData("course_sections_language_check", "UPDATE course_sections SET language='FR' WHERE id=@section")]
    [InlineData("course_sections_class_type_check", "UPDATE course_sections SET class_type='OTHER' WHERE id=@section")]
    [InlineData("section_sessions_weekday_check", "UPDATE section_sessions SET weekday=8 WHERE section_id=@section")]
    [InlineData("section_sessions_periods", "UPDATE section_sessions SET last_period=first_period-1 WHERE section_id=@section")]
    [InlineData("section_sessions_once", "INSERT INTO section_sessions (section_id,weekday,first_period,last_period,room) VALUES (@section,1,1,2,'B1')")]
    [InlineData("teaching_assignments_once", "INSERT INTO teaching_assignments (section_id,lecturer_id,teaching_role) VALUES (@section,@lecturer,'ASSIST')")]
    [InlineData("teaching_assignments_main", "INSERT INTO teaching_assignments (section_id,lecturer_id) VALUES (@section,@other)")]
    [InlineData("teaching_assignments_teaching_role_check", "UPDATE teaching_assignments SET teaching_role='OTHER' WHERE section_id=@section")]
    [InlineData("teaching_assignments_hours", "UPDATE teaching_assignments SET converted_hours=45,k_size=1 WHERE section_id=@section")]
    public Task Invalid_teaching_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("theses_reviewer", "UPDATE theses SET reviewer_id=supervisor_id WHERE id=@thesis")]
    [InlineData("theses_status_check", "UPDATE theses SET status='OTHER' WHERE id=@thesis")]
    [InlineData("theses_passed_score", "UPDATE theses SET status='PASSED' WHERE id=@thesis")]
    [InlineData("theses_final_score_check", "UPDATE theses SET final_score=10.5 WHERE id=@thesis")]
    [InlineData("theses_plagiarism_rate_check", "UPDATE theses SET plagiarism_rate=101 WHERE id=@thesis")]
    [InlineData("theses_council", "UPDATE theses SET semester_id=@next_semester WHERE id=@thesis")]
    [InlineData("thesis_milestones_step_check", "INSERT INTO thesis_milestones (thesis_id,step,due_on) VALUES (@thesis,5,'2026-10-01')")]
    [InlineData("thesis_milestones_once", "INSERT INTO thesis_milestones (thesis_id,step,due_on) VALUES (@thesis,1,'2026-10-01')")]
    [InlineData("thesis_milestones_completion", "UPDATE thesis_milestones SET completed_at=now() WHERE thesis_id=@thesis")]
    [InlineData("thesis_councils_name", "INSERT INTO thesis_councils (department_id,semester_id,name) VALUES (@department,@semester,'COUNCIL 1')")]
    [InlineData("thesis_councils_reviewed", "UPDATE thesis_councils SET status='DEAN_APPROVED' WHERE id=@council")]
    [InlineData("thesis_councils_reason", "UPDATE thesis_councils SET status='REJECTED',reviewed_by=@other,reviewed_at=now() WHERE id=@council")]
    [InlineData("thesis_council_members_pkey", "INSERT INTO thesis_council_members (council_id,lecturer_id,role) VALUES (@council,@lecturer,'MEMBER')")]
    [InlineData("thesis_council_members_single_role", "INSERT INTO thesis_council_members (council_id,lecturer_id,role) VALUES (@council,@other,'CHAIR')")]
    public Task Invalid_thesis_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("research_outputs_doi", """
        INSERT INTO research_outputs (declared_by,academic_year,category,title,doi_or_code,total_authors,evidence_file_id)
        VALUES (@other,2026,'SCOPUS','Another title','10.1/ABC',2,@file)
        """)]
    [InlineData("research_outputs_title", """
        INSERT INTO research_outputs (declared_by,academic_year,category,title,total_authors,evidence_file_id)
        VALUES (@other,2026,'SCOPUS','A PAPER',2,@file)
        """)]
    [InlineData("research_outputs_category_check", "UPDATE research_outputs SET category='OTHER' WHERE id=@output")]
    [InlineData("research_outputs_total_authors_check", "UPDATE research_outputs SET total_authors=0 WHERE id=@output")]
    [InlineData("research_outputs_verified", "UPDATE research_outputs SET status='VERIFIED' WHERE id=@output")]
    [InlineData("research_outputs_approved", "UPDATE research_outputs SET approved_by=@other,approved_at=now() WHERE id=@output")]
    [InlineData("research_outputs_reason", "UPDATE research_outputs SET status='REJECTED' WHERE id=@output")]
    [InlineData("research_authors_pkey", "INSERT INTO research_authors (output_id,lecturer_id,author_role) VALUES (@output,@lecturer,'CO_AUTHOR')")]
    [InlineData("research_authors_author_role_check", "UPDATE research_authors SET author_role='OTHER' WHERE output_id=@output")]
    public Task Invalid_research_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("programs_code_key", "INSERT INTO programs (major_id,code,name,first_cohort) VALUES (@major,'KTPM-2098','Copy',2099)")]
    [InlineData("programs_cohort", """
        INSERT INTO programs (major_id,code,name,first_cohort) VALUES (@major,'KTPM-B','Copy',2098); SET CONSTRAINTS ALL IMMEDIATE
        """)]
    [InlineData("programs_first_cohort_check", "UPDATE programs SET first_cohort=24 WHERE id=@program")]
    [InlineData("program_courses_pkey", "INSERT INTO program_courses (program_id,course_id,knowledge_block) VALUES (@program,@course,'Other')")]
    [InlineData("program_outcomes_code", "INSERT INTO program_outcomes (program_id,code,content) VALUES (@program,'PLO1','Second text')")]
    [InlineData("outcome_links_program_outcome_id_fkey", "DELETE FROM program_outcomes WHERE id=@plo")]
    [InlineData("syllabuses_version", "INSERT INTO syllabuses (course_id,version_no,file_id,written_by) VALUES (@course,1,@file,@lecturer)")]
    [InlineData("syllabuses_open", "INSERT INTO syllabuses (course_id,version_no,file_id,change_note,written_by) VALUES (@course,2,@file,'x',@lecturer)")]
    [InlineData("syllabuses_change", ApproveSyllabus + "INSERT INTO syllabuses (course_id,version_no,file_id,written_by) VALUES (@course,2,@file,@lecturer)")]
    [InlineData("syllabuses_approved", "UPDATE syllabuses SET status='APPROVED' WHERE id=@syllabus")]
    [InlineData("syllabuses_returned", "UPDATE syllabuses SET status='RETURNED' WHERE id=@syllabus")]
    [InlineData("syllabuses_status_check", "UPDATE syllabuses SET status='OTHER' WHERE id=@syllabus")]
    [InlineData("course_outcomes_code", "INSERT INTO course_outcomes (syllabus_id,position,code,content) VALUES (@syllabus,2,'clo1','Copy')")]
    [InlineData("outcome_links_pkey", "INSERT INTO outcome_links (course_outcome_id,program_outcome_id) VALUES (@clo,@plo)")]
    public Task Invalid_curriculum_and_syllabus_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("theses_one_not_failed", NewAttempt)]
    [InlineData("theses_one_not_failed", PassThesis + NewAttempt)]
    [InlineData("theses_once_per_semester", FailThesis + """
        INSERT INTO theses (student_id,semester_id,department_id,supervisor_id,title_vi,title_en)
        VALUES (@student,@semester,@department,@lecturer,'Attempt 2','Attempt 2')
        """)]
    [InlineData("theses_one_not_failed", FailThesis + NewAttempt + ";" + PassThesis)]
    public Task Student_cannot_register_without_failing_in_an_earlier_semester(string constraint, string sql) =>
        AssertRefusedAsync(constraint, sql);

    [Fact]
    public async Task Student_who_failed_registers_again_and_the_old_attempt_stays()
    {
        await using var transaction = await BeginWithValidRowsAsync();
        await ExecuteAsync(transaction, FailThesis + NewAttempt);

        await using var attempts = CreateCommand(transaction, """
            SELECT string_agg(concat_ws(' ', s.code, t.status, t.title_vi, t.council_id IS NOT NULL, m.step), ', ' ORDER BY s.code)
            FROM theses t JOIN semesters s ON s.id=t.semester_id LEFT JOIN thesis_milestones m ON m.thesis_id=t.id
            WHERE t.student_id=@student
            """);
        Assert.Equal("20981 FAILED Attempt 1 t 1, 20982 IN_PROGRESS Attempt 2 f", await attempts.ExecuteScalarAsync(Cancel));
    }

    [Theory]
    [InlineData(ApprovePlan + "UPDATE teaching_plans SET status='DRAFT',review_note='A lecturer is on leave' WHERE id=@plan")]
    [InlineData("UPDATE teaching_plans SET status='REJECTED',reviewed_by=@other,reviewed_at=now(),review_note='Too many hours' WHERE id=@plan")]
    [InlineData("INSERT INTO teaching_assignments (section_id,lecturer_id,teaching_role) VALUES (@section,@other,'ASSIST')")]
    [InlineData(ApproveSyllabus + "INSERT INTO syllabuses (course_id,version_no,file_id,change_note,written_by) VALUES (@course,2,@file,'x',@lecturer)")]
    [InlineData("UPDATE program_outcomes SET retired_at=now(); INSERT INTO program_outcomes (program_id,code,content) VALUES (@program,'PLO1','Second text')")]
    [InlineData("""
        UPDATE lecturer_workloads SET teaching_quota=1,research_quota=1,reduction_hours=0,teaching_hours=1,thesis_hours=1,
            research_hours=1,overtime_hours=0,approved_by=@other,approved_at=now(),faculty_id=@faculty WHERE user_id=@lecturer
        """)]
    [InlineData("""
        UPDATE research_outputs SET status='VERIFIED',verified_by=@other,verified_at=now(),approved_by=@other,approved_at=now()
        WHERE id=@output
        """)]
    [InlineData("""
        INSERT INTO research_outputs (declared_by,academic_year,category,title,doi_or_code,total_authors,evidence_file_id)
        VALUES (@other,2027,'SCOPUS','A paper','10.1/abc',2,@file)
        """)]
    public async Task Valid_changes_are_accepted(string sql)
    {
        await using var transaction = await BeginWithValidRowsAsync();
        Assert.True(await ExecuteAsync(transaction, sql) > 0);
    }

    private async Task AssertRefusedAsync(string constraint, string sql)
    {
        await using var transaction = await BeginWithValidRowsAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(transaction, sql));
        Assert.Equal(constraint, error.ConstraintName);
    }

    private async Task<TestTransaction> BeginWithValidRowsAsync()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the module table tests.");
        var connection = await database.Source.OpenConnectionAsync(Cancel);
        var transaction = new TestTransaction(connection, await connection.BeginTransactionAsync(Cancel), CreateIds());
        await ExecuteAsync(transaction, ValidRows);
        return transaction;
    }

    private Dictionary<string, Guid> CreateIds()
    {
        string[] created = ["semester", "next_semester", "major", "course", "student", "file", "plan", "section", "council",
            "thesis", "output", "program", "plo", "syllabus", "clo", "missing"];
        var ids = created.ToDictionary(name => name, _ => Guid.NewGuid());
        ids.Add("faculty", database.OwnFaculty);
        ids.Add("department", database.OwnDepartment);
        ids.Add("lecturer", database.UserFor("Lecturer"));
        ids.Add("other", database.UserFor("Dean"));
        return ids;
    }

    private static async Task<int> ExecuteAsync(TestTransaction transaction, string sql)
    {
        await using var command = CreateCommand(transaction, sql);
        return await command.ExecuteNonQueryAsync(Cancel);
    }

    private static NpgsqlCommand CreateCommand(TestTransaction transaction, string sql)
    {
        var command = new NpgsqlCommand(sql, transaction.Connection, transaction.Transaction);
        foreach (var (name, id) in transaction.Ids) command.Parameters.AddWithValue(name, id);
        return command;
    }

    /// <summary>Everything a test writes is rolled back when it ends.</summary>
    private sealed record TestTransaction(NpgsqlConnection Connection, NpgsqlTransaction Transaction,
        Dictionary<string, Guid> Ids) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Transaction.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
