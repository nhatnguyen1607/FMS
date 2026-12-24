CREATE TABLE users (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    email text UNIQUE CHECK (email = lower(btrim(email))),
    full_name text NOT NULL,
    google_id text UNIQUE,
    staff_code text UNIQUE,
    department_id uuid REFERENCES departments (id),
    status text NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE', 'BLOCKED')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT users_identified CHECK (email IS NOT NULL OR staff_code IS NOT NULL),
    CONSTRAINT users_google_needs_email CHECK (google_id IS NULL OR email IS NOT NULL)
);
CREATE INDEX users_department ON users (department_id);

CREATE TABLE assignments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users (id),
    role text NOT NULL CHECK (role IN ('Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary')),
    faculty_id uuid REFERENCES faculties (id),
    department_id uuid,
    portfolio text CHECK (portfolio IN ('training', 'research')),
    granted_by uuid REFERENCES users (id),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT assignments_department FOREIGN KEY (department_id, faculty_id) REFERENCES departments (id, faculty_id),
    CONSTRAINT assignments_faculty_scope CHECK ((role = 'Admin') = (faculty_id IS NULL)),
    CONSTRAINT assignments_department_scope CHECK ((role = 'DepartmentHead') = (department_id IS NOT NULL)),
    CONSTRAINT assignments_portfolio_scope CHECK ((role = 'ViceDean') = (portfolio IS NOT NULL)),
    CONSTRAINT assignments_once UNIQUE NULLS NOT DISTINCT (user_id, role, faculty_id, department_id, portfolio)
);
CREATE INDEX assignments_faculty ON assignments (faculty_id);
CREATE INDEX assignments_department_id ON assignments (department_id);
