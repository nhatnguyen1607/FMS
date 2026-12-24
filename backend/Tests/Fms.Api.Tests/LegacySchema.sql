SELECT pg_advisory_xact_lock(48011956);
CREATE SCHEMA IF NOT EXISTS fms_access;
CREATE TABLE IF NOT EXISTS fms_access.schema_versions (version integer PRIMARY KEY);
CREATE TABLE IF NOT EXISTS fms_access.faculties (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (length(btrim(name)) BETWEEN 2 AND 150)
);
CREATE UNIQUE INDEX IF NOT EXISTS faculties_name ON fms_access.faculties (lower(name));
CREATE TABLE IF NOT EXISTS fms_access.users (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    username text NOT NULL UNIQUE,
    name text NOT NULL,
    email text UNIQUE,
    password_hash text,
    google_subject text UNIQUE,
    is_super_admin boolean NOT NULL DEFAULT false,
    is_sample boolean NOT NULL DEFAULT false
);
CREATE TABLE IF NOT EXISTS fms_access.assignments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES fms_access.users(id) ON DELETE CASCADE,
    faculty_id uuid NOT NULL REFERENCES fms_access.faculties(id) ON DELETE RESTRICT,
    role text NOT NULL CHECK (role IN ('Dean','ViceDean','DepartmentHead','Lecturer','Secretary','Admin')),
    department text,
    portfolio text CHECK (portfolio IN ('training','research')),
    UNIQUE (user_id, faculty_id, role)
);
CREATE INDEX IF NOT EXISTS assignments_faculty ON fms_access.assignments (faculty_id);
INSERT INTO fms_access.faculties(name)
SELECT name FROM (VALUES ('Khoa học máy tính'), ('Kĩ thuật máy tính và điện tử'),
    ('Kinh tế số và thương mại điện tử'), ('Trí tuệ nhân tạo và khoa học dữ liệu')) AS defaults(name)
WHERE NOT EXISTS (SELECT 1 FROM fms_access.schema_versions WHERE version=1)
ON CONFLICT DO NOTHING;
INSERT INTO fms_access.schema_versions(version) VALUES(1) ON CONFLICT DO NOTHING;

SELECT pg_advisory_xact_lock(48011958);
CREATE SCHEMA IF NOT EXISTS fms_dashboard;
CREATE TABLE IF NOT EXISTS fms_dashboard.departments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES fms_access.faculties(id),
    name text NOT NULL CHECK (name=btrim(name) AND length(name) BETWEEN 1 AND 150),
    short_name text
);
CREATE UNIQUE INDEX IF NOT EXISTS dashboard_department_name
    ON fms_dashboard.departments (faculty_id, lower(name));

CREATE TABLE IF NOT EXISTS fms_dashboard.period_metrics (
    department_id uuid NOT NULL REFERENCES fms_dashboard.departments(id),
    start_year integer NOT NULL CHECK (start_year BETWEEN 1900 AND 9998),
    semester integer NOT NULL CHECK (semester IN (1, 2)),
    user_id uuid REFERENCES fms_access.users(id),
    metric text NOT NULL CHECK (metric IN ('teaching_hours','research_hours','indexed_publications','on_time_graduation','student_warning')),
    numerator numeric(18,3) NOT NULL CHECK (numerator >= 0),
    denominator numeric(18,3) NOT NULL CHECK (denominator >= 0),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CHECK (metric NOT IN ('teaching_hours','research_hours') OR user_id IS NOT NULL),
    CHECK (metric NOT IN ('on_time_graduation','student_warning') OR (user_id IS NULL AND numerator <= denominator)),
    UNIQUE NULLS NOT DISTINCT (department_id, start_year, semester, user_id, metric)
);

CREATE TABLE IF NOT EXISTS fms_dashboard.warnings (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    department_id uuid NOT NULL REFERENCES fms_dashboard.departments(id),
    start_year integer NOT NULL CHECK (start_year BETWEEN 1900 AND 9998),
    semester integer NOT NULL CHECK (semester IN (1, 2)),
    user_id uuid REFERENCES fms_access.users(id),
    portfolio text NOT NULL CHECK (portfolio IN ('training','research')),
    kind text NOT NULL CHECK (kind IN ('thesisOverdue','labUnavailable')),
    severity text NOT NULL CHECK (severity IN ('urgent','attention')),
    title text NOT NULL, subject text NOT NULL, description text NOT NULL,
    current_value text NOT NULL, threshold text NOT NULL,
    occurred_at timestamptz NOT NULL, resolved_at timestamptz
);
CREATE INDEX IF NOT EXISTS dashboard_warnings_period
    ON fms_dashboard.warnings (department_id, start_year, semester);

CREATE TABLE IF NOT EXISTS fms_dashboard.course_outcomes (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    department_id uuid NOT NULL REFERENCES fms_dashboard.departments(id),
    start_year integer NOT NULL CHECK (start_year BETWEEN 1900 AND 9998),
    semester integer NOT NULL CHECK (semester IN (1, 2)),
    instructor_id uuid REFERENCES fms_access.users(id),
    section_code text NOT NULL, title text NOT NULL,
    failed integer NOT NULL CHECK (failed >= 0),
    total integer NOT NULL CHECK (total >= failed),
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (department_id, start_year, semester, section_code)
);

CREATE TABLE IF NOT EXISTS fms_dashboard.approvals (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    department_id uuid NOT NULL REFERENCES fms_dashboard.departments(id),
    start_year integer NOT NULL CHECK (start_year BETWEEN 1900 AND 9998),
    semester integer NOT NULL CHECK (semester IN (1, 2)),
    portfolio text NOT NULL CHECK (portfolio IN ('training','research')),
    title text NOT NULL, category text NOT NULL, description text NOT NULL,
    submitted_by text NOT NULL, submitted_at timestamptz NOT NULL, resolved_at timestamptz
);
CREATE INDEX IF NOT EXISTS dashboard_approvals_period
    ON fms_dashboard.approvals (department_id, start_year, semester);
