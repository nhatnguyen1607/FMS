# Faculties

Faculties owns the public tables `faculties` and `departments`. Admin can create, rename and delete faculties. A foreign key prevents deletion when a department or assignment references the faculty. Names are case-insensitively unique within their scope.

Modules can read both tables through SQL joins. The Accounts sample setup calls `FacultiesModule.EnsureSampleDepartmentAsync` to create the sample department.

Run `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` for the PostgreSQL checks.
