# Progress

Update this file in the same commit as the work it describes.

## Done

- Working base: handoff files, lint, tests, Git hooks, CI, numbered migrations with a checksum.
- Foundation database: `users`, `faculties`, `departments`, `assignments`, `audit_logs`, joined by foreign keys.
- Google sign-in only. The first sign-in records a person without rights. Passwords, the account form and Super Admin are gone.
- Administration screens: faculties and departments to read, and people with filters and paging on the server. Admin IT grants and revokes roles, blocks and unblocks. A profile page for every role.
- Every change to faculties, departments, roles and people writes one row to `audit_logs` in the same transaction.
- `Auth:FirstAdminEmail` gives a new database its first Admin IT.
- Lecturers module: a list with filters by faculty, department, academic rank and degree, and a profile with research interests, education and certificates. Every change is recorded in the history.
- Tables of the teaching, thesis, research and workload modules, with constraint tests.
- Teaching assignment: the Secretary opens a term with the classes of the training office; the department head assigns lecturers and submits; the Dean approves, rejects or reopens. Clashes are refused across departments, a load above 150% needs a reason. Lecturers see their own timetable.
- Faculties, departments, semesters, courses, classes with timetables and lecturers with rank and degree are received at start from CSV files. The format and the reload rules are in `backend/README.md`.
- Graduation theses: registration, four milestones with common dates, PDF drafts, the 20% limit, reviewers, councils approved by the Dean, scores with history, a fail with a reason and a retake in a later semester. Students are received from `students.csv`.
- Research declarations: one output per work and year with PDF evidence, co-authors who join it, the check of the Secretary, the approval of the Dean or the Vice Dean for research, and hours shared by approved numbers.
- Quotas and yearly hours: quotas from `quotas.csv`, numbers entered by the Secretary and approved by the Dean, the yearly hours of each lecturer, and a year that the Dean closes for good. Approved weights and a pass mark now give theses a final score and a result, and the approved limit applies to supervisors.
- Curriculum: majors, programmes, their courses and outcomes (PLO) are received from four files and only shown.
- Course syllabuses: versions with a PDF, course outcomes (CLO) and the CLO-PLO matrix, approved by the department head, the vice dean for training and the Dean. An approved version never changes.
- Notifications: every person reads their own messages, opens the record behind one and marks them as read. A bell shows the unread count on every screen.
- History: Admin IT reads and filters `audit_logs`, as sentences with names, and finds them by person or record. Excel exports, PDF downloads, sign-ins, sign-outs and refused sign-ins are recorded too, behind their own type filters. It tells who did what, and shows the values only for what Admin IT manages. Admin IT manages the system: people and roles, the data of the offices, rooms with their equipment, and the history. No list or record of the faculties' work opens in that role.
- Excel export of lecturers, a teaching plan, theses, research outputs, syllabuses and yearly hours, with the filters of the list (a plan is always complete) and at most 20,000 rows. FMS writes the files itself, without a package.
- Tables of E-Office, laboratories, advising, student research and conferences, with constraint tests. Admin IT can give a Vice Dean the facilities portfolio.
- E-Office: leave, travel, class changes and purchases go from the department head to the Dean, internship letters from the Secretary to the Dean. Approving uses the signed-in Google account and stores the person, the time and the IP address. A step that waits more than 48 hours is marked. The Dean can delegate the approval to a Vice Dean for a period, which ends early when the Dean loses that role. Every step sends messages and is recorded in the history.
- Laboratories: Admin IT keeps the rooms and their equipment. Lecturers, department heads and the Secretary book a room; the Secretary or the Vice Dean for facilities approves, never the person who booked. A booking is compared with the timetable, approved class changes and other bookings when it is made, edited and approved, and a class change is compared with the bookings. Damage reports go to the Secretary, who records the result and the condition of the equipment.
- Advising: the offices send student classes, advisers, course results and semester summaries as files, which FMS only shows. The adviser of today writes class meetings and counselling notes and may correct their own; earlier texts stay readable in the notebook and the general history hides them. The Dean, the Vice Dean for training and the Secretary see the results of the faculty, an adviser those of their classes, and a department head only grade distributions without any single grade. Warning levels come from the training office; a department head sees only how many students of a class have one. Everybody who is studying is advised, warned or not. Whoever was expelled or has graduated stays readable but gets no new notes. The list of scholarships is shown as the responsible office decided it.
- Student research: a supervisor registers a group of 1 to 20 students with one leader. The Vice Dean for research endorses and the Dean approves; without another such Vice Dean the Dean decides alone. The supervisor hands in the report, the Secretary records passed or failed with the minutes and may correct the result with a reason. Nobody decides about their own project.
- Conferences: the Secretary writes the plan, the same two people approve it, and the proceedings are added from the day of the conference. Lecturers see approved conferences without the plan.
- Dashboard: the first screen of every role shows summary numbers, what needs attention and what waits for that person. Each number opens the list it counts, with the same filters in the address. Requests can be approved or rejected there. The Secretary enters the yearly target of ISI and Scopus papers and the Dean approves it.

## Next

Stop after each step so the result can be reviewed.

1. Connections to outside systems.

## Decisions

- One backend made of separate modules, one database, one schema, foundation tables shared by foreign key.
- A table is added only when a document asks for it and its module is being built. The first 19 module tables were approved and created together, and so were the 16 of the remaining modules.
- Student research and conferences are built on sample data. They may change when the school describes them.
- A student who takes a thesis again in a later semester failed the earlier one. Every attempt is kept.
- A department head sees the missing hours of lecturers in their own department. A Dean may reopen an approved teaching plan with a reason.
- Database, backend and frontend start separately.
- The offices of the school own faculties, departments, semesters, courses, classes, timetables, ranks and degrees. FMS only shows them; the faculty still assigns lecturers and approves. The files are replaced by the APIs of the school when those are available.
- Only Admin IT grants and revokes roles.
- Only the Dean approves thesis councils. The Secretary records a fail with a reason. The final score is never typed in; it stays empty until weights and a pass mark are approved.
- Quotas come from a file of the personnel office. The Secretary enters coefficients and limits, the Dean approves them. Research hours never make up for missing teaching hours.
- A changed number has to be approved again. Until then the hours that need it show `Chưa cấu hình`. A thesis that has a result keeps it.
- A closed year refuses changes to its numbers, plans, theses, outputs and quotas, and cannot be opened again.
- New data of the offices never drops a lecturer from a class and never changes a submitted or approved plan.
- An outcome of a programme that changed is kept beside the new one, so an approved matrix keeps its meaning and shows a notice.
- A syllabus without a vice dean for training goes from the department head to the Dean. A department head who wrote a syllabus still submits and approves it as separate steps.
- A Dean creates no requests, because nobody in FMS could approve them. An author never decides their own request.
- A lecturer outside the major of a course is a warning. A plan with a class without a lecturer cannot be submitted.

## Known gaps

- Approving a request is not a digital signature. FMS sends no message when 48 hours pass, only a mark and a filter. It does not print internship letters.
- An approved class change does not change the timetable, and it is checked against classes, lecturers and rooms of the whole school. Student groups and thesis councils are not compared: FMS has no list of students per course class and no clock time of periods.
- Converted hours, quotas and the 150% check show `Chưa cấu hình` until the faculty approves its coefficients and the personnel office sends quotas. The formula for converted hours also needs to be confirmed.
- The real supervision limit, thesis weights and pass mark are not known yet. The Secretary has to enter them.
- A year cannot be closed before FMS received semesters 1 and 2. FMS cannot tell whether the training office sent every class of a semester.
- UC-02 asks for emails to supervisors and students, and for a list of late students 48 hours ahead. FMS only stores notifications for its own users; late theses are a filter in the list.
- Research hours show `Chưa cấu hình` until the hours of each category and the share of the lead author are approved. There is no list of journals to check a category against.
- Every uploaded PDF is scanned by ClamAV before it is kept, and may have any size that ClamAV can scan (2 GB). Files from before the scan was added are not scanned again. Replaced files stay in the folder, so the disk needs watching.
- The offices have not confirmed the file format. Majors are received, but no file says which major a course belongs to or which majors a lecturer may teach, so the expertise check shows that it is missing.
- New files are only read when the backend starts.
- There is no transfer to the SIS yet.
- A message about approved numbers or a closed year opens the screen at the current year. The person chooses the other year there.
- A message about a syllabus opens the newest version of that course.
- A student project cannot be cancelled, and its due day cannot change after the approval. An approved conference cannot be moved to another day. The school has not said who may do this.
- The form dialogs of theses and research outputs do not register their values with `useUnsavedForm` yet; other forms and `ReasonDialog` ask before unsaved text is lost.
- Behind a proxy the history stores the proxy's address until deployment configures forwarded headers.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
- Google sign-in needs a client ID, a secret and the allowed email domain from the school.
