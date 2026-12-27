# Syllabuses

## Purpose

Versions of the detailed syllabus of a course, its outcomes (CLO) and the matrix that links them to the outcomes of the programmes (PLO) (FR-3.1).

## Data

- Owns: `syllabuses`, `course_outcomes` and `outcome_links`.
- Reads: `users`, `assignments`, `audit_logs` (the approval steps), `faculties`, `departments`, `majors`, `courses`, `programs`, `program_courses`, `program_outcomes` and `files`.

## Permissions

`SyllabusScope` decides who sees what, `SyllabusRules` who may do what and when. The screens get their buttons from the same rules. Outside the scope gives 404.

| Role | Sees | May |
| --- | --- | --- |
| Dean | Own faculty | Approve or return at the last step |
| ViceDean for training | Own faculty | Approve or return at the second step |
| ViceDean for research, Admin | No | No |
| DepartmentHead | Own department | Write, submit, approve or return at the first step |
| Secretary | Own faculty | Download the PDF |
| Lecturer | Courses they teach in an approved plan | Write and submit |

## Interfaces

- Offers: none.
- Uses: `ICurrentUser`, `IAuditLog` and `INotificationSender` from `Fms.Shared`, `IFileStore` from `Fms.Files`, `ITaughtCourses` from `Fms.Teaching`.

## Business rules

- Break ties on first cohort by greatest programme id. Edit history keeps both notes, outcomes with links and file ids, including an unchanged file.

- Review lists sort by the time the open version reached its current step. Other states have no `waitingSince`.

- The status goes `DRAFT`, `HEAD_REVIEW`, `VICE_DEAN_REVIEW`, `DEAN_REVIEW`, `APPROVED`. `RETURNED` needs a reason, and the version starts again at the department head.
- A faculty without an active vice dean for training skips that step. This is looked up when it matters, so a syllabus never waits for somebody who has left.
- Everybody decides at their own step, also about a syllabus they wrote. No step is left out.
- A course has one version that is not approved. An approved version never changes; a change is a new version and says what changed.
- Details are in the PDF. Only the course outcomes and the matrix are typed in. A link is there or not, without a level.
- Outcomes that can be linked are the current ones of the newest programme of every major that has the course. A link to any other outcome is outdated: an approved version keeps it and shows a notice, any other version cannot be submitted or approved until it is corrected.
- Every change goes through `SyllabusChanges`: lock, scope, version, rule, save, history and notifications in one transaction. An outdated `version` gives 409.

## History and exports

Secretaries can export the syllabus list for their faculty. Syllabuses implements `IRecordNames` for versions, which open by course id.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
