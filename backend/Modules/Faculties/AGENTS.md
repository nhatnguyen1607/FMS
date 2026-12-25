# Faculties

Faculties owns the public tables `faculties` and `departments`. Both belong to the school: the API only lists them, for Admin (whole school) and Dean (own faculty). Never add an endpoint that changes them.

`FacultyReceiver` saves what the school sent. It finds a row by its code, or by its name while it has no code yet. Rows that are no longer sent stay, because people and plans point at them. A department that comes with another faculty is refused, because a move changes who may see its data. Names are case-insensitively unique within their scope.

Every received change writes its history through `IAuditLog` from `Fms.Shared` in the same transaction. This module does not reference Accounts.

Modules can read both tables through SQL joins. The Accounts sample setup calls `FacultiesModule.EnsureSampleDepartmentAsync` to create the sample department.

Faculties implements `IRecordNames` for faculties and departments.

Run `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` for the PostgreSQL checks.
