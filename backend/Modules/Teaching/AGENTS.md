# Teaching

## Purpose

Teaching plans: which lecturer teaches which class (FR-3.2, UC-01). The training office sends the classes and timetables. The Secretary opens a term, the department head assigns lecturers and submits, the Dean reviews.

## Data

- Owns: `teaching_plans` (one per department and semester), `course_sections`, `section_sessions`, `teaching_assignments` and `received_sections`.
- `received_sections` holds the latest classes of the training office. `course_sections` is the copy a plan works on.
- Reads: `users`, `assignments`, `audit_logs` (who submitted), `faculties`, `departments`, `semesters`, `majors` and `courses`.

## Permissions

| Role | Sees | May do |
| --- | --- | --- |
| Dean | Own faculty | Approve, reject, reopen, give one class of an approved plan another lecturer |
| ViceDean for training | Own faculty | Nothing |
| Other ViceDean portfolios | Own classes (`/my-teaching`) | Nothing |
| Admin | Nothing | Nothing |
| DepartmentHead | Own department | Assign, explain, submit |
| Secretary | Own faculty | Open a term |
| Lecturer | Own classes (`/my-teaching`) | Nothing |

Missing hours are only sent to the lecturer, the head of their department and the Dean. `PlanScope` holds all of these rules.

## Interfaces

- Offers: `ITaughtCourses`, the courses a lecturer teaches in approved plans of any semester, and `ILecturerTimetable`, the classes of a lecturer, a class with everybody who teaches it, and the sessions of the whole school at a time. Sessions come from the latest data of the training office, lecturers from approved plans.
- Implements: `IWorkloadSource` and `IRuleFollower` from Lecturers, in `TeachingWorkload`.
- Uses: `ITeachingStandards` and `IClosedYears` from Lecturers; `ICurrentUser`, `IAuditLog` and `INotificationSender` from `Fms.Shared`.

## Business rules

- Proposed and overdue lists use the last submission in history, oldest first. Overdue means still proposed after 48 hours.

- A plan is submitted and reviewed as a whole. Its status goes `DRAFT`, `DEPT_PROPOSED`, `DEAN_APPROVED`, `SYNCED_SIS` (document 02, section 2.2) or `REJECTED` (document 04, UC-01 E3).
- A rejection needs a reason. So does a Dean who reopens an approved plan, which returns to `DRAFT`.
- The Dean can give one class of an approved plan another lecturer with a reason. The rest stays approved.
- An approved plan tells every lecturer who has a class in it.
- Assignment, submission, review and replacement require the current plan version. Saving an assignment or removing a lecturer advances it for every section. A missing or stale version gives 409.
- Only a `DRAFT` or `REJECTED` plan can be edited. Every change starts with `PlanLock`.
- Nobody adds, changes or deletes a class in FMS. A term opens only when the training office sent classes of the faculty for it.
- `SectionUpdater` copies new data into plans that can be edited, at every load and when a plan is rejected or reopened. It never drops a lecturer: a removed class stays while it has one, and a timetable that now clashes keeps its lecturer and shows the clash.
- A submitted or approved plan is never changed by new data. `SchoolChanges` shows the difference, and a submitted plan with a difference cannot be approved.
- A plan is submitted when it has a class, no removed class, no clash, every class has a lecturer and every lecturer above 150% of the quota has a reason.
- A section has at most one `MAIN` lecturer. The API does not use `ASSIST` yet.
- A class code is unique in a semester, checked when the data is received.
- A lecturer outside the major of the course is a warning, never a block.
- The database does not check timetable clashes, because they span plans of several departments. `TeachingSql.CheckTimetableAsync` locks the lecturer for the semester and checks; call it after every change of a lecturer. `FindClashesAsync` finds the clashes that new timetables caused. Take locks in the order plan, lecturer.
- `k_size`, `k_lang` and `converted_hours` stay empty until the faculty approves the coefficients `HOURS_PER_CREDIT`, `K_SIZE`, `K_LANG_VI` and `K_LANG_EN` in `faculty_rules`. The formula in `ConvertedHours` still needs to be confirmed (BR-TEACH-02 is not in the documents). A class with empty hours makes the total and the 150% check unknown, never 0. New coefficients update every plan of the year, also approved ones.
- Nothing changes in a plan of a closed year.

## History and exports

Deans and Secretaries can export sections of plans in their faculty. Teaching implements `IRecordNames` for plans and class sections.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
