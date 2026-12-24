# Faculties

Faculties owns the public tables `faculties` and `departments`. Admin can create, rename and delete faculties and departments. A Dean can list their own faculty and manage its departments. A department never moves to another faculty. Foreign keys prevent deleting a faculty or department that is in use. Names are case-insensitively unique within their scope.

Every change writes its history through `IAuditLog` from `Fms.Shared` in the same transaction. This module does not reference Accounts.

Modules can read both tables through SQL joins. The Accounts sample setup calls `FacultiesModule.EnsureSampleDepartmentAsync` to create the sample department.

Run `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` for the PostgreSQL checks.
