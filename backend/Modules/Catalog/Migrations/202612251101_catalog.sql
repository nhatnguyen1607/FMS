CREATE TABLE semesters (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    code text NOT NULL UNIQUE CHECK (code ~ '^[0-9]{4}[1-9]$'),
    academic_year smallint NOT NULL CHECK (academic_year BETWEEN 2000 AND 2100),
    starts_on date NOT NULL,
    ends_on date NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT semesters_code_year CHECK (left(code, 4) = academic_year::text),
    CONSTRAINT semesters_dates CHECK (starts_on < ends_on)
);

CREATE TABLE majors (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    code text NOT NULL UNIQUE CHECK (code = btrim(code) AND code <> ''),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 150),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX majors_name ON majors (faculty_id, lower(name));

CREATE TABLE courses (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    department_id uuid NOT NULL REFERENCES departments (id),
    major_id uuid REFERENCES majors (id),
    code text NOT NULL UNIQUE CHECK (code = btrim(code) AND code <> ''),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 200),
    credits smallint NOT NULL CHECK (credits > 0),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX courses_department ON courses (department_id);
CREATE INDEX courses_major ON courses (major_id);

CREATE TABLE students (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    student_code text NOT NULL UNIQUE CHECK (student_code = btrim(student_code) AND student_code <> ''),
    full_name text NOT NULL CHECK (full_name = btrim(full_name) AND full_name <> ''),
    email text UNIQUE CHECK (email = lower(btrim(email))),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX students_faculty ON students (faculty_id);
