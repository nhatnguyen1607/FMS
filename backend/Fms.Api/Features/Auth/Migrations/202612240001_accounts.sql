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
