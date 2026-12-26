# Research

## Purpose

Research outputs, their evidence, and how their hours are shared between authors (FR-4.1, UC-03).

## Data

- Owns: `research_outputs` and `research_authors`.
- Also owns `student_projects`, `student_project_members` and `conferences` (FR-4.2). Only the tables exist so far.
- Reads: `users`, `assignments`, `faculties`, `departments`, `semesters` and `files`.

## Permissions

`ResearchScope` decides who sees what, `OutputRules` who may do what and when. The screens get their buttons from the same rules. Outside the scope gives 404.

| Role | Sees besides the own outputs | May |
| --- | --- | --- |
| Admin | Whole school | Nothing |
| Secretary | Own faculty | Verify or return what waits for a check |
| Dean, ViceDean for research | Own faculty | Approve or return what the Secretary verified, declare |
| DepartmentHead | Own department | Declare |
| ViceDean for training, Lecturer | Nothing | Declare |

- Nobody verifies, approves or returns an output they are an author of.
- The faculty of the person who declared the output reviews it. The faculty of a co-author sees it only.
- Only the person who declared an output edits it, while it is pending or returned.

## Interfaces

- Offers: none.
- Implements: `IWorkloadSource` from `Fms.Lecturers`, in `ResearchWorkload`.
- Uses: `ICurrentUser`, `IAuditLog` and `INotificationSender` from `Fms.Shared`, `IFileStore` and `PdfUpload` from `Fms.Files`, `ITeachingStandards`, `IClosedYears` and `HomeFaculty` from `Fms.Lecturers`.

## Business rules

- The table has `PENDING`, `VERIFIED` and `REJECTED` (document 02, section 2.3). An approval is `approved_at` on a verified row; the API calls it `APPROVED`.
- A return needs a reason. A corrected output is checked from the start.
- The same DOI or the same title appears once in an academic year (UC-03 E1), whatever its category. The prefix of a DOI, capitals and extra spaces do not matter. A co-author joins the existing output.
- An output has at most one lead author. The linked authors fit in the declared number of authors.
- Somebody who joins or leaves a verified output sends it back to the check. An approved output has to be returned first.
- Hours: the lead author gets the approved share, all others equal parts of the rest, also authors who are not linked. Hundredths that do not divide evenly go to the first co-authors, so the parts add up to the whole. An only author gets everything.
- The numbers are the approved ones of the faculty that reviews the output. Without them there are no hours and the missing numbers are named.
- Hours are computed when they are read, so `converted_hours` stays empty. Closing a year saves the total of each lecturer in `lecturer_workloads`.
- Nothing that counts for a closed year can be declared, joined, verified or approved, and an approved output cannot be returned.

## History and exports

A Dean can export the research list of their faculty, with the same rows as the screen. `mine` is ignored on export. Research implements `IRecordNames` for outputs.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
