# Advising

## Purpose

Student classes with their advisers, results, academic warnings and the notes of the advisers (FR-5.1, FR-5.2).

## Data

- Owns: `class_advisers`, `course_results`, `student_semesters`, `scholarship_awards` and `advising_entries`.
- Reads: `users`, `faculties`, `departments`, `semesters`, `courses`, `student_classes`, `students`, `files` and `audit_logs`.

## Permissions

Dean, Vice Dean for training and Secretary read their faculty. Department Heads read classes whose current adviser works in their department and view course distributions in that department. Lecturers read and write in classes they advise today. Admin IT only manages the system and gets 403. Dean and Secretary can export the notebook.

## Interfaces

- Implements `IRecordNames` for notebook entries and `INotificationRights` for warning messages: only the current adviser of the class reads them.
- Exposes the school data receiver.
- Uses `IFileStore` and the shared current user, audit and notification interfaces.

## Business rules

- Grade alerts use each visible department's latest semester with results before filtering high failure rates. Return two by default, at most ten, with the number of semesters they come from.

- The class filter `warned=true` sorts by warning count, highest first. High failure lists sort by the unrounded rate.

- The school sends adviser periods, results and warnings. FMS takes the full list of periods for each class included in the delivery and updates results and summaries by their keys.
- Only students still studying count toward class size, warnings and counselling. Count each student counselled in that class in the selected semester once. Department Heads see warning counts for their classes.
- Students who leave keep their results, awards and notes. Writers may correct an existing note but cannot select a former student for counselling.
- The responsible office replaces awards in file order for each semester sent. Keep omitted semesters. Only readers of student results see awards, scoped by current membership. History records only added, changed and removed counts.
- Dates follow the Vietnam calendar. Only the current adviser can write and only the writer can edit while they still advise that class.
- Notebook edits lock the entry and compare its version. The prior text is available to readers of the entry. General history hides notebook values and attachment names.
- Department Heads have no access to individual grades or warning levels. Department Heads see only the result count for a course with a single result, and for every section of a course in which one section has a single result. Such courses never count as high failure for them.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
