# Progress

Update this file in the same commit as the work it describes.

## Done

- Working base: handoff files, lint, tests, Git hooks, CI, numbered migrations with a checksum.
- Foundation database: `users`, `faculties`, `departments`, `assignments`, `audit_logs`, joined by foreign keys.
- Google sign-in only. The first sign-in records a person without rights. Passwords, the account form and Super Admin are gone.
- Administration screens: faculties, departments, and people with filters and paging on the server. Granting and revoking roles, blocking and unblocking. A profile page for every role.
- Every change to faculties, departments, roles and people writes one row to `audit_logs` in the same transaction.
- `Auth:FirstAdminEmail` gives a new database its first Admin IT.
- Lecturers module: a list with filters by faculty, department, academic rank and degree, and a profile with research interests, education and certificates. Every change is recorded in the history.
- Tables of the teaching, thesis, research and workload modules, with constraint tests. Theses, research and workloads have no API or screen yet.
- Teaching assignment: the Secretary manages courses, opens a term and enters classes; the department head assigns lecturers and submits; the Dean approves, rejects or reopens. Clashes are refused across departments, a load above 150% needs a reason. Lecturers see their own timetable.
- Semesters are received at start from `backend/Fms.Api/semesters.json`, which holds the yearly plans of the school.
- The first dashboard was removed. It is still in the Git history.

## Next

Stop after each step so the result can be reviewed.

1. Theses, research, then quotas and yearly hours. Each starts with a short approved brief of its screens and permissions.
2. The dashboard, then connections to outside systems.

## Decisions

- One backend made of separate modules, one database, one schema, foundation tables shared by foreign key.
- A table is added only when a document asks for it and its module is being built. The 19 tables of the current phase were approved and created together.
- A student who takes a thesis again in a later semester failed the earlier one. Every attempt is kept.
- A department head sees the missing hours of lecturers in their own department. A Dean may reopen an approved teaching plan with a reason.
- Database, backend and frontend start separately.
- FMS never creates semesters. The file is replaced by the API of the school when that is available.
- A lecturer outside the major of a course is a warning. A plan with a class without a lecturer cannot be submitted.
- Until the personnel system is connected, the faculty secretary or Admin IT enters academic rank and degree.

## Known gaps

- Converted hours, quotas and the 150% check show `Chưa cấu hình` until the school approves its coefficients and quotas. There is no screen to enter them. The formula for converted hours also needs to be confirmed.
- Notifications are stored but there is no screen to read them.
- There is no Excel import or export and no transfer to the SIS yet.
- Leaving a profile while a form is open drops the text without a warning.
- The history has no screen yet; it can only be read in the database.
- Behind a proxy the history stores the proxy's address until deployment configures forwarded headers.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
- Google sign-in needs a client ID, a secret and the allowed email domain from the school.
