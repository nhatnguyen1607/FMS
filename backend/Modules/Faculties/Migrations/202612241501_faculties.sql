CREATE TABLE faculties (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    code text UNIQUE,
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 150),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX faculties_name ON faculties (lower(name));

CREATE TABLE departments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    code text UNIQUE,
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 150),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (id, faculty_id)
);
CREATE UNIQUE INDEX departments_name ON departments (faculty_id, lower(name));

INSERT INTO faculties (name) VALUES
    ('Khoa học máy tính'),
    ('Kĩ thuật máy tính và điện tử'),
    ('Kinh tế số và thương mại điện tử'),
    ('Trí tuệ nhân tạo và khoa học dữ liệu');
