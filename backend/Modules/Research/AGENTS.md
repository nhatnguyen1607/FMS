# Research

## Purpose

Research outputs, their evidence, and how their hours are shared between authors (FR-4.1, UC-03).
Student research groups, their reports and results, conference plans and proceedings (FR-4.2).

## Data

- Owns: `research_outputs` and `research_authors`.
- Also owns `student_projects`, `student_project_members` and `conferences`.
- Reads: `users`, `assignments`, `faculties`, `departments`, `semesters`, `students`, `student_classes`, `files` and `audit_logs` (the corrections of a result).

## Permissions

`ResearchScope` decides who sees what, `OutputRules` who may do what and when. The screens get their buttons from the same rules. Outside the scope gives 404. Admin only manages the system and gets 403.

| Role | Sees besides the own outputs | May |
| --- | --- | --- |
| Secretary | Own faculty | Verify or return what waits for a check |
| Dean, ViceDean for research | Own faculty | Approve or return what the Secretary verified, declare |
| DepartmentHead | Own department | Declare |
| ViceDean for training, Lecturer | Nothing | Declare |

- Nobody verifies, approves or returns an output they are an author of.
- The faculty of the person who declared the output reviews it. The faculty of a co-author sees it only.
- Only the person who declared an output edits it, while it is pending or returned.

### Student projects and conferences

| Role | Projects | Conferences |
| --- | --- | --- |
| Lecturer, ViceDean outside research | Register and follow own | Approved, without plans |
| DepartmentHead | Same, also reads the department | Approved, without plans |
| ViceDean for research | Register own, read and endorse in faculty | Read and endorse in faculty |
| Dean | Read and approve in faculty | Read and approve in faculty |
| Secretary | Read and record results in faculty | Prepare, edit and upload proceedings in faculty |

`ProposalSql` computes the state for both lists and locked changes. `Proposal.Check` also supplies the detail actions.
Only another active research ViceDean can endorse. If none is available, the Dean fills both steps.
Owners cannot review or record their own results. A Dean starts no project or conference in their faculty, also under another role, and edits no conference plan. Whoever edited a conference plan last cannot review that version. A return clears endorsement. Editing starts the review again.
Student groups keep one leader and 1–20 distinct members. Only new members must still be studying in the faculty of the project, which stays the same when the supervisor moves.
Supervisors can replace submitted reports until the Secretary records the result and minutes, also after they became Dean.
A Secretary other than the supervisor may correct a recorded result, with a reason. The history keeps both results, the reason and the replaced minutes; the page of the project shows them to everybody who reads the project. Only the supervisor is told.
Plans cannot be approved after the conference day. Proceedings can be replaced starting that day after approval.

## Interfaces

- Offers: none.
- Implements: `IWorkloadSource` from `Fms.Lecturers`, in `ResearchWorkload`.
- Uses: `ICurrentUser`, `IAuditLog` and `INotificationSender` from `Fms.Shared`, `IFileStore` and `PdfUpload` from `Fms.Files`, `ITeachingStandards`, `IClosedYears` and `HomeFaculty` from `Fms.Lecturers`.

## Business rules

- Use `category=INDEXED` for ISI and Scopus together. With `waiting=true`, show only outputs the caller may verify or approve, their declarations with waiting author requests, and proposals they may decide or record, oldest step first. Keep this in sync with `OutputRules` and `Proposal.Decisions`.

- The table has `PENDING`, `VERIFIED` and `REJECTED` (document 02, section 2.3). An approval is `approved_at` on a verified row; the API calls it `APPROVED`.
- A return needs a reason. A corrected output is checked from the start.
- The same DOI or the same title appears once in an academic year (UC-03 E1), whatever its category. The prefix of a DOI, capitals and extra spaces do not matter. A co-author requests a link to the existing output.
- An output has at most one lead author. The linked authors fit in the declared number of authors.
- Only confirmed authors count for access, review, exports, hours and closing. The declarer is confirmed immediately. Other authors are ordered by confirmation time.
- Only the declarer sees and decides incoming requests, even under another research role. Applicants can list and withdraw their own requests. Asking, withdrawing and declining leave the output and version unchanged.
- Asking and confirming require an eligible applicant, an open year for both sides, room and no approval. Confirming or leaving a verified output sends it back for checking. Confirmed authors cannot leave an approved output or a closed year.
- Hours: the lead author gets the approved share, all others equal parts of the rest, also authors who are not linked. Hundredths that do not divide evenly go to the first co-authors, so the parts add up to the whole. An only author gets everything.
- The numbers are the approved ones of the faculty that reviews the output. Without them there are no hours and the missing numbers are named.
- Hours are computed when they are read, so `converted_hours` stays empty. Closing a year saves the total of each lecturer in `lecturer_workloads`.
- Nothing that counts for a closed year can be declared, joined, verified or approved, and an approved output cannot be returned.

## History and exports

A Dean can export the research list of their faculty, with the same rows as the screen. `mine` is ignored on export. Research implements `IRecordNames` for outputs, student projects and conferences.
Student projects and conferences have no export or workload hours.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
