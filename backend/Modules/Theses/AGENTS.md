# Theses

## Purpose

Graduation theses, their four milestones and the defence councils (FR-3.3, UC-02).

## Data

- Owns: `theses`, `thesis_milestones`, `thesis_councils` and `thesis_council_members`.
- Reads: `users`, `assignments`, `faculties`, `departments`, `semesters`, `students` and `files`.

## Permissions

`ThesisScope` decides who sees what, `ThesisRules` who may do what and when. The screens get their buttons from the same rules. Outside the scope gives 404. Admin only manages the system and gets 403.

| Role | Sees | May |
| --- | --- | --- |
| Secretary | Own faculty | Register, edit the topic, set the dates, enter the plagiarism rate, record a fail, cancel a registration |
| DepartmentHead | Own department, and where they take part | Register, edit the topic, choose the reviewer, cancel a registration, make and submit councils |
| Dean | Own faculty | Approve, reject and reopen councils, undo a fail that was recorded by hand |
| ViceDean for training | Own faculty | Nothing |
| ViceDean for research | No | No |
| Lecturer | Theses they supervise, review or sit in the council of | See the next line |

Whoever supervises a thesis approves the outline and submits the draft, also a Dean or DepartmentHead. The secretary of the council, and nobody else, enters the scores.

## Interfaces

- Offers: none.
- Implements: `IWorkloadSource` (`ThesisWorkload`) and `IRuleFollower` (`ThesisGrader`) from `Fms.Lecturers`.
- Uses: `ICurrentUser`, `IAuditLog` and `INotificationSender` from `Fms.Shared`, `IFileStore` from `Fms.Files`, `IFacultyLimits`, `ITeachingStandards` and `IClosedYears` from `Fms.Lecturers`.

## Business rules

- Late theses sort by the next due date. Proposed and overdue council lists sort by the latest submission in history, oldest first. Overdue means still proposed after 48 hours.

- Each attempt is one row. A student has one thesis per semester and at most one that is not `FAILED`. A retake is only possible in a later semester. Old attempts stay as they are.
- Students who were expelled or have graduated cannot be registered. A thesis that already runs goes on.
- A registration can be cancelled with a reason until the draft is submitted. The rows are deleted, the history keeps them, and the student can register again at once.
- The Dean can undo a recorded fail with a reason until the student registers again. The thesis goes on where it stopped.
- The milestones are completed in order: outline, draft, plagiarism check, defence. All theses of a faculty in a semester share the dates. New dates change open milestones only. Once dates exist, send the latest milestone update time across open theses in that faculty and semester from `options.deadlines`. A closed year for the faculty or any affected supervisor blocks the change.
- A rate above 20% (document 04, UC-02, E1) keeps the third milestone open until another draft passes. A new draft clears the rate.
- The reviewer is not the supervisor (document 02, section 2.4). A change tells the new and former reviewers and the council secretary. Repeating the same choice changes nothing.
- A council takes theses of its own department and semester that passed the plagiarism check, each in one council. It needs a date, a room, a chair, a secretary, a thesis and a reviewer for each thesis before it is submitted or approved. The secretary supervises none of its theses, because the secretary enters the scores. It cannot be reopened once there are scores.
- Scores wait for an approved council. Every change of a score writes the old and the new value to the history.
- The final score needs approved weights and a pass mark. Until then it is empty and the thesis stays open. Approving them grades the theses that already have scores.
- The final score is rounded to two decimals, then compared with the pass mark. A result stays when the numbers change later.
- The council secretary may correct the scores of a graded thesis, which grades it again, until the student registers again or the year is closed.
- Nothing changes in a thesis of a closed year. A defended thesis counts for the hours of its supervisor, passed or not.
- The supervision limit comes from `SUPERVISED_THESES` of `IFacultyLimits`. Without an approved value there is no limit, and the form says so.
- Every change goes through `ThesisChanges`: lock (council first, then theses by id), rule, version, save, history and notifications in one transaction. A missing or outdated `version` gives 409, including outline approval and recording a fail (JSON) and draft submission (form field).

## History and exports

Deans and Secretaries can export the thesis list for their faculty, including final scores when available. Theses implements `IRecordNames` for theses and councils.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
