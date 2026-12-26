# FMS working rules

Read this file first, then the files listed under "Read first" in your task. Subfolder instructions are not loaded automatically: before editing a folder, open the `AGENTS.md` inside it if there is one.

## Project

Faculty management system for VKU. Backend: ASP.NET Core (`net10.0`) with PostgreSQL 16 and plain Npgsql. Frontend: React 19, TypeScript, Vite. Screen text is Vietnamese. Code, comments, file names and commit messages are English.

| Path | Content |
| --- | --- |
| `backend/Fms.Api/` | Startup only: configuration, migrations, joining the modules |
| `backend/Modules/<Name>/` | One folder per module, each with its own `AGENTS.md` |
| `backend/Fms.Shared/` | Migration runner, current user, response helpers |
| `backend/Tests/` | One test project per backend project |
| `frontend/src/app/` | Navigation by session |
| `frontend/src/features/<name>/` | One folder per feature |
| `frontend/src/shared/`, `frontend/src/styles/` | Shared components, colours and fonts |
| `deploy/` | Running FMS on the server of the school: settings, web server, backup, restore |
| `handoff/` | Work handoff: process, templates, progress |
| `docs/` | Requirements. New files here stay on this computer and are not in Git |

## Taking a task

1. Read `handoff/PROGRESS.md`, then your task file in `handoff/tasks/`.
2. Change only the files the task allows. If another file must change, stop and say so in the report.
3. Run every command under "Done when". Never report a command as passing if you did not run it.
4. Write the report in the format given in the task.

## Boundaries

- A module or feature uses another one only through its public interface. It never uses the other's internal types or components.
- There is one PostgreSQL database and one schema. Foundation tables: `users`, `faculties`, `departments`, `assignments`, `audit_logs`. Shared lists: `semesters`, `majors`, `courses`, `student_classes`, `students`, `programs`, `program_courses`, `program_outcomes`, `files`. Any module may point foreign keys at them and read them with a JOIN. Only the owning module writes a table. Tables of a business module are private to it.
- Add a table only when a requirement document asks for it and its module is being built. Never copy data that a foundation table already holds.
- Shared code holds no business rules.
- Faculties, departments, semesters, courses, classes with their timetables, majors, curricula with their outcomes (PLO), and the name, department, rank and degree of lecturers belong to the offices of the school. FMS receives them through `ISchoolDataSource` and only shows them. Never add an endpoint, form or button that adds, changes or deletes them, not even for Admin IT. FMS adds its own work to them: assigning lecturers, approving, and the CV part of a profile.
- Coefficients, quotas and thresholds come from the people who decide them. If a value is missing, show that it is missing. Never invent one.
- Connections to outside systems come last. Do not add them unless the task says so.
- Database, backend and frontend start separately. Do not add a command that starts everything.

## Names

- Role names on screens: `Trưởng khoa`, `Phó Trưởng khoa`, `Trưởng Bộ môn`, `Giảng viên`, `Giáo vụ Khoa`, `Admin IT`. Admin IT works for the whole school and there is no other administrator role. Take them from `frontend/src/shared/roles.ts` or `backend/Fms.Shared/Http/RoleLabels.cs`, never write them again.
- People read names. Screens, messages, history and Excel files show the name first and the business code beside it: `nameWithCode` in `frontend/src/shared/names.ts`, `IRecordNames` in the backend. They never show an id, a hash, a storage key or an English key.
- Sample account codes: `<role>.<faculty>`, for example `truongkhoa.khmt`; `adminit` has no faculty. One role per account. The full list is in `backend/README.md`.

## Security

- People sign in with Google only. Never add passwords or a form that creates accounts.
- Every endpoint requires sign-in unless the task says it is public. Check role and scope in the backend, before reading data.
- Every request that changes data checks the `X-FMS-Request` header.
- SQL uses parameters for every value.
- Never commit, print or log passwords, tokens, keys, `.env*` or `appsettings.Local.json`.
- Only Admin IT grants and revokes roles, including who heads a department.
- New or changed permissions need a test for a role that is allowed and one that is refused.

## Code

- Clear names, small functions, no dead code. Comment only what the code cannot say.
- Follow the patterns already in the folder. Do not reformat lines you are not changing.
- No new dependency unless the task allows it.
- Screens follow `DESIGN.md`. Read it before changing one, and look at the result on a desktop and a phone size.
- Use the colour variables in `frontend/src/styles/tokens.css`, not raw colour values.
- A bug fix comes with a test that fails without it. Do not weaken or delete a test, lint rule or check to make it pass.

## Checks

| Part | Commands, from the repository root |
| --- | --- |
| Frontend | `npm --prefix frontend run lint`, `npm --prefix frontend test`, `npm --prefix frontend run build` |
| Backend | `dotnet format backend/Fms.slnx --verify-no-changes`, `dotnet build backend/Fms.slnx -warnaserror`, `dotnet test --solution backend/Fms.slnx` |
| Git rules, backup | `node --test scripts/git-rules.test.mjs scripts/backup.test.mjs` |

If `dotnet` finds no SDK, use `.dotnet/dotnet.exe`. Permission tests are skipped unless `FMS_TEST_DB` is set; say so in the report.

## Git

- Workers do not commit, push, switch branches or open pull requests. The coordinator does this after checking the work.
- Work happens on a branch such as `feat/lecturer-search`, never on `main`.
- Commit messages follow Conventional Commits: `feat(lecturers): add search`. First line at most 72 characters, no final period.
- Pull request titles and descriptions are written in Vietnamese. The title keeps the commit prefix: `feat(lecturers): thêm tìm kiếm`.
- No co-author lines and no names of AI tools anywhere: commits, branches, pull requests, code, file names. Hooks and CI reject them.
