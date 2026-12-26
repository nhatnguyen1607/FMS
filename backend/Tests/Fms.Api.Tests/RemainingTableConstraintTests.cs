namespace Fms.Api.Tests;

/// <summary>The tables of E-Office, laboratories, advising and student research.</summary>
public sealed class RemainingTableConstraintTests(DatabaseFixture database) : TableConstraintTests(database, ValidRows, RowIds)
{
    private static readonly string[] RowIds = ["semester", "course", "student", "second_student", "file", "class", "foreign_class",
        "request", "referral", "purchase", "change", "delegation", "room", "equipment", "booking", "report", "adviser", "entry", "project", "conference"];

    private const string ValidRows = """
        INSERT INTO semesters (id,code,academic_year,starts_on,ends_on) VALUES (@semester,'20971',2097,'2097-08-17','2097-12-27');
        INSERT INTO courses (id,department_id,code,name,credits) VALUES (@course,@department,'IT9010','Networks',3);
        INSERT INTO files (id,file_name,content_type,size_bytes,storage_key,uploaded_by)
            VALUES (@file,'plan.pdf','application/pdf',10,'key-9',@lecturer);
        INSERT INTO student_classes (id,faculty_id,code,cohort) VALUES (@class,@faculty,'97IT1',2097),
            (@foreign_class,(SELECT id FROM faculties WHERE id<>@faculty LIMIT 1),'97AI1',2097);
        INSERT INTO students (id,faculty_id,student_code,full_name,class_id) VALUES
            (@student,@faculty,'97IT001','First student',@class), (@second_student,@faculty,'97IT002','Second student',NULL);

        INSERT INTO requests (id,kind,created_by,faculty_id,department_id,title,content,starts_on,ends_on,status)
            VALUES (@request,'LEAVE',@lecturer,@faculty,@department,'Leave','Family matter','2097-09-01','2097-09-02','PENDING');
        INSERT INTO requests (id,kind,created_by,faculty_id,title,content,student_id)
            VALUES (@referral,'REFERRAL',@lecturer,@faculty,'Internship','To a company',@student);
        INSERT INTO requests (id,kind,created_by,faculty_id,department_id,title,content,amount)
            VALUES (@purchase,'PURCHASE',@lecturer,@faculty,@department,'Cables','For the lab',1500000);
        INSERT INTO requests (id,kind,created_by,faculty_id,department_id,title,content)
            VALUES (@change,'CLASS_CHANGE',@lecturer,@faculty,@department,'Change','A conference');
        INSERT INTO request_steps (request_id,step_no,approver_role,received_at) VALUES (@request,1,'DepartmentHead',now()), (@request,2,'Dean',NULL);
        INSERT INTO class_changes (request_id,semester_id,class_code,old_date,old_first_period,old_last_period,new_date,new_first_period,new_last_period,new_room)
            VALUES (@change,@semester,'IT9010-01','2097-09-02',1,3,'2097-09-05',6,8,'A101');
        INSERT INTO delegations (id,faculty_id,vice_dean_id,starts_on,ends_on,delegated_by)
            VALUES (@delegation,@faculty,@lecturer,'2097-09-01','2097-09-07',@other);

        INSERT INTO lab_rooms (id,faculty_id,code,name,capacity) VALUES (@room,@faculty,'LAB1','Network lab',40);
        INSERT INTO lab_equipment (id,room_id,code,name,quantity) VALUES (@equipment,@room,'SW-01','Switch',4);
        INSERT INTO lab_bookings (id,room_id,used_on,first_period,last_period,booked_by,department_id,purpose,people_count,status,reviewed_by,reviewed_at)
            VALUES (@booking,@room,'2097-09-02',3,5,@lecturer,@department,'Practice',30,'APPROVED',@other,now());
        INSERT INTO equipment_reports (id,equipment_id,reported_by,description) VALUES (@report,@equipment,@lecturer,'No power');

        INSERT INTO class_advisers (id,class_id,lecturer_id,starts_on) VALUES (@adviser,@class,@lecturer,'2097-08-01');
        INSERT INTO course_results (student_id,semester_id,course_id,class_code,score,passed) VALUES (@student,@semester,@course,'IT9010-01',7.5,true);
        INSERT INTO student_semesters (student_id,semester_id,average_score,earned_credits) VALUES (@student,@semester,7.5,15);
        INSERT INTO advising_entries (id,class_id,kind,held_on,content,written_by) VALUES (@entry,@class,'CLASS_MEETING','2097-09-10','First meeting',@lecturer);

        INSERT INTO student_projects (id,faculty_id,academic_year,title,supervisor_id,due_on) VALUES (@project,@faculty,2097,'A project',@lecturer,'2098-05-01');
        INSERT INTO student_project_members (project_id,student_id,is_leader) VALUES (@project,@student,true);
        INSERT INTO conferences (id,faculty_id,name,held_on,place,plan_file_id,created_by) VALUES (@conference,@faculty,'Science day','2097-11-20','Hall A',@file,@lecturer);
        """;

    private const string EndorseAndApprove = "endorsed_by=@other,endorsed_at=now(),approved_by=@other,approved_at=now()";

    [Theory]
    [InlineData("assignments_portfolio_check", "UPDATE assignments SET portfolio='other' WHERE role='ViceDean'")]
    [InlineData("student_classes_code_key", "INSERT INTO student_classes (faculty_id,code,cohort) VALUES (@faculty,'97IT1',2097)")]
    [InlineData("student_classes_cohort_check", "UPDATE student_classes SET cohort=97 WHERE id=@class")]
    [InlineData("students_class", "UPDATE students SET class_id=@foreign_class WHERE id=@student")]
    public Task Invalid_portfolios_and_classes_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("requests_kind_check", "UPDATE requests SET kind='OTHER' WHERE id=@request")]
    [InlineData("requests_status_check", "UPDATE requests SET status='OTHER' WHERE id=@request")]
    [InlineData("requests_dates", "UPDATE requests SET ends_on='2097-08-31' WHERE id=@request")]
    [InlineData("requests_dates", "UPDATE requests SET starts_on='2097-09-01' WHERE id=@referral")]
    [InlineData("requests_period", "UPDATE requests SET starts_on=NULL,ends_on=NULL WHERE id=@request")]
    [InlineData("requests_period", "UPDATE requests SET starts_on='2097-09-01',ends_on='2097-09-01' WHERE id=@purchase")]
    [InlineData("requests_student", "UPDATE requests SET student_id=NULL WHERE id=@referral")]
    [InlineData("requests_student", "UPDATE requests SET student_id=@student WHERE id=@request")]
    [InlineData("requests_amount", "UPDATE requests SET amount=NULL WHERE id=@purchase")]
    [InlineData("requests_amount", "UPDATE requests SET amount=1 WHERE id=@request")]
    [InlineData("requests_amount_check", "UPDATE requests SET amount=0 WHERE id=@purchase")]
    [InlineData("requests_department_scope", "UPDATE requests SET department_id=(SELECT department_id FROM requests WHERE id=@request) WHERE id=@referral")]
    [InlineData("requests_department", "UPDATE requests SET faculty_id=(SELECT id FROM faculties WHERE id<>@faculty LIMIT 1) WHERE id=@request")]
    [InlineData("request_steps_pkey", "INSERT INTO request_steps (request_id,step_no,approver_role) VALUES (@request,1,'Dean')")]
    [InlineData("request_steps_waiting", "UPDATE request_steps SET received_at=now() WHERE request_id=@request")]
    [InlineData("request_steps_approver_role_check", "UPDATE request_steps SET approver_role='Lecturer' WHERE request_id=@request")]
    [InlineData("request_steps_decision", "UPDATE request_steps SET result='APPROVED' WHERE request_id=@request AND step_no=1")]
    [InlineData("request_steps_received", "UPDATE request_steps SET result='APPROVED',decided_by=@other,decided_at=now() WHERE request_id=@request AND step_no=2")]
    [InlineData("request_steps_reason", "UPDATE request_steps SET result='REJECTED',decided_by=@other,decided_at=now() WHERE request_id=@request AND step_no=1")]
    [InlineData("request_steps_ip", "UPDATE request_steps SET decided_ip='127.0.0.1' WHERE request_id=@request AND step_no=1")]
    [InlineData("class_changes_periods", "UPDATE class_changes SET new_last_period=5 WHERE request_id=@change")]
    [InlineData("class_changes_semester_id_fkey", "UPDATE class_changes SET semester_id=@missing WHERE request_id=@change")]
    [InlineData("delegations_dates", "UPDATE delegations SET ends_on='2097-08-31' WHERE id=@delegation")]
    [InlineData("delegations_other_person", "UPDATE delegations SET vice_dean_id=delegated_by WHERE id=@delegation")]
    [InlineData("delegations_one_at_a_time", """
        INSERT INTO delegations (faculty_id,vice_dean_id,starts_on,ends_on,delegated_by) VALUES (@faculty,@lecturer,'2097-09-07','2097-09-09',@other)
        """)]
    public Task Invalid_requests_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("lab_rooms_code", "INSERT INTO lab_rooms (faculty_id,code,name,capacity) VALUES (@faculty,'lab1','Copy',1)")]
    [InlineData("lab_rooms_capacity_check", "UPDATE lab_rooms SET capacity=0 WHERE id=@room")]
    [InlineData("lab_equipment_code", "INSERT INTO lab_equipment (room_id,code,name,quantity) VALUES (@room,'sw-01','Copy',1)")]
    [InlineData("lab_equipment_condition_check", "UPDATE lab_equipment SET condition='OTHER' WHERE id=@equipment")]
    [InlineData("lab_bookings_no_overlap", """
        INSERT INTO lab_bookings (room_id,used_on,first_period,last_period,booked_by,purpose,people_count,status,reviewed_by,reviewed_at)
        VALUES (@room,'2097-09-02',5,6,@lecturer,'Same period',10,'APPROVED',@other,now())
        """)]
    [InlineData("lab_bookings_periods", "UPDATE lab_bookings SET last_period=2 WHERE id=@booking")]
    [InlineData("lab_bookings_reviewed", "UPDATE lab_bookings SET reviewed_by=NULL,reviewed_at=NULL WHERE id=@booking")]
    [InlineData("lab_bookings_reason", "UPDATE lab_bookings SET status='REJECTED' WHERE id=@booking")]
    [InlineData("equipment_reports_handled", "UPDATE equipment_reports SET status='IN_PROGRESS' WHERE id=@report")]
    [InlineData("equipment_reports_outcome", "UPDATE equipment_reports SET status='DONE',handled_by=@other WHERE id=@report")]
    public Task Invalid_laboratory_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("class_advisers_one_at_a_time", "INSERT INTO class_advisers (class_id,lecturer_id,starts_on) VALUES (@class,@other,'2097-10-01')")]
    [InlineData("class_advisers_dates", "UPDATE class_advisers SET ends_on='2097-07-01' WHERE id=@adviser")]
    [InlineData("course_results_once", "INSERT INTO course_results (student_id,semester_id,course_id,class_code,score,passed) VALUES (@student,@semester,@course,'IT9010-02',5,true)")]
    [InlineData("course_results_score_check", "UPDATE course_results SET score=10.5 WHERE student_id=@student")]
    [InlineData("student_semesters_pkey", "INSERT INTO student_semesters (student_id,semester_id,average_score,earned_credits) VALUES (@student,@semester,5,10)")]
    [InlineData("student_semesters_warning_level_check", "UPDATE student_semesters SET warning_level=-1 WHERE student_id=@student")]
    [InlineData("advising_entries_student", "UPDATE advising_entries SET kind='COUNSELLING' WHERE id=@entry")]
    [InlineData("advising_entries_student", "UPDATE advising_entries SET student_id=@student WHERE id=@entry")]
    public Task Invalid_advising_rows_are_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("student_projects_title", """
        INSERT INTO student_projects (faculty_id,academic_year,title,supervisor_id,due_on) VALUES (@faculty,2097,'A PROJECT',@other,'2098-05-01')
        """)]
    [InlineData("student_projects_approved", "UPDATE student_projects SET status='IN_PROGRESS' WHERE id=@project")]
    [InlineData("student_projects_order", "UPDATE student_projects SET status='IN_PROGRESS',approved_by=@other,approved_at=now() WHERE id=@project")]
    [InlineData("student_projects_report", "UPDATE student_projects SET status='SUBMITTED'," + EndorseAndApprove + " WHERE id=@project")]
    [InlineData("student_projects_result", "UPDATE student_projects SET status='FINISHED',report_file_id=@file,result='PASSED'," + EndorseAndApprove + " WHERE id=@project")]
    [InlineData("student_project_members_pkey", "INSERT INTO student_project_members (project_id,student_id) VALUES (@project,@student)")]
    [InlineData("student_project_members_one_leader", "INSERT INTO student_project_members (project_id,student_id,is_leader) VALUES (@project,@second_student,true)")]
    [InlineData("conferences_name", """
        INSERT INTO conferences (faculty_id,name,held_on,place,plan_file_id,created_by) VALUES (@faculty,'SCIENCE DAY','2097-11-20','Hall B',@file,@other)
        """)]
    [InlineData("conferences_approved", "UPDATE conferences SET status='APPROVED' WHERE id=@conference")]
    [InlineData("conferences_order", "UPDATE conferences SET status='APPROVED',approved_by=@other,approved_at=now() WHERE id=@conference")]
    [InlineData("conferences_proceedings", "UPDATE conferences SET proceedings_file_id=@file WHERE id=@conference")]
    public Task Invalid_student_research_is_refused(string constraint, string sql) => AssertRefusedAsync(constraint, sql);

    [Theory]
    [InlineData("""
        UPDATE request_steps SET result='APPROVED',decided_by=@other,decided_at=now(),decided_ip='10.0.0.1' WHERE request_id=@request AND step_no=1;
        UPDATE request_steps SET received_at=now() WHERE request_id=@request AND step_no=2
        """)]
    [InlineData("""
        UPDATE delegations SET ended_at=now() WHERE id=@delegation;
        INSERT INTO delegations (faculty_id,vice_dean_id,starts_on,ends_on,delegated_by) VALUES (@faculty,@lecturer,'2097-09-02','2097-09-09',@other)
        """)]
    [InlineData("""
        INSERT INTO lab_bookings (room_id,used_on,first_period,last_period,booked_by,purpose,people_count) VALUES (@room,'2097-09-02',3,5,@other,'Waiting',10)
        """)]
    [InlineData("""
        INSERT INTO lab_bookings (room_id,used_on,first_period,last_period,booked_by,purpose,people_count,status,reviewed_by,reviewed_at)
        VALUES (@room,'2097-09-02',6,7,@other,'Right after',10,'APPROVED',@other,now())
        """)]
    [InlineData("""
        UPDATE class_advisers SET ends_on='2097-09-30' WHERE id=@adviser;
        INSERT INTO class_advisers (class_id,lecturer_id,starts_on) VALUES (@class,@other,'2097-10-01')
        """)]
    [InlineData("UPDATE student_projects SET status='FINISHED',report_file_id=@file,minutes_file_id=@file,result='FAILED'," + EndorseAndApprove + " WHERE id=@project")]
    public async Task Valid_changes_are_accepted(string sql)
    {
        await using var transaction = await BeginWithValidRowsAsync();
        Assert.True(await ExecuteAsync(transaction, sql) > 0);
    }

    [Fact]
    public async Task Every_request_gets_its_own_code()
    {
        await using var transaction = await BeginWithValidRowsAsync();
        await using var command = CreateCommand(transaction, """
            SELECT count(DISTINCT code)=4 AND bool_and(code ~ '^DT-[0-9]{6}$') FROM requests WHERE id IN (@request,@referral,@purchase,@change)
            """);
        Assert.Equal(true, await command.ExecuteScalarAsync(Cancel));
    }
}
