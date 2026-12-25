# Teaching

## Purpose

Teaching plans: which lecturer teaches which class (FR-3.2, UC-01). The Secretary opens a term and enters classes, the department head assigns lecturers and submits, the Dean reviews.

## Data

- Owns: `teaching_plans` (one per department and semester), `course_sections`, `section_sessions` and `teaching_assignments`.
- Reads: `users`, `assignments`, `audit_logs` (who submitted), `faculties`, `departments`, `semesters`, `majors` and `courses`.

## Permissions

| Role | Sees | May do |
| --- | --- | --- |
| Admin | Whole school | Nothing |
| Dean | Own faculty | Approve, reject, reopen |
| ViceDean for training | Own faculty | Nothing |
| ViceDean for research | Nothing | Nothing |
| DepartmentHead | Own department | Assign, explain, submit |
| Secretary | Own faculty | Open a term, enter classes and timetables |
| Lecturer | Own classes (`/my-teaching`) | Nothing |

Missing hours are only sent to the lecturer, the head of their department and the Dean. `PlanScope` holds all of these rules.

## Interfaces

- Offers: none.
- Uses: `ITeachingStandards` from Lecturers; `ICurrentUser`, `IAuditLog` and `INotificationSender` from `Fms.Shared`.

## Business rules

- A plan is submitted and reviewed as a whole. Its status goes `DRAFT`, `DEPT_PROPOSED`, `DEAN_APPROVED`, `SYNCED_SIS` (document 02, section 2.2) or `REJECTED` (document 04, UC-01 E3).
- A rejection needs a reason. So does a Dean who reopens an approved plan, which returns to `DRAFT`.
- Only a `DRAFT` or `REJECTED` plan can be edited. Every change starts with `PlanLock`.
- A plan is submitted when it has a class, every class has a lecturer and every lecturer above 150% of the quota has a reason.
- A section has at most one `MAIN` lecturer. The API does not use `ASSIST` yet.
- A class code is unique in a semester. The database checks one plan, `SectionStore` checks the others.
- A lecturer outside the major of the course is a warning, never a block.
- The database does not check timetable clashes, because they span plans of several departments. `TeachingSql.CheckTimetableAsync` locks the lecturer for the semester and checks; call it after every change to a lecturer or a timetable. Take locks in the order plan, class code, lecturer.
- `k_size`, `k_lang` and `converted_hours` stay empty until the school provides the coefficients `HOURS_PER_CREDIT`, `K_SIZE`, `K_LANG_VI` and `K_LANG_EN` in `faculty_rules`. The formula in `ConvertedHours` still needs to be confirmed (BR-TEACH-02 is not in the documents). A class with empty hours makes the total and the 150% check unknown, never 0.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
