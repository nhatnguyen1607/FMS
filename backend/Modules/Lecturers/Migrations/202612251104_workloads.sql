CREATE TABLE lecturer_majors (
    user_id uuid NOT NULL REFERENCES users (id),
    major_id uuid NOT NULL REFERENCES majors (id),
    created_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, major_id)
);
CREATE INDEX lecturer_majors_major ON lecturer_majors (major_id);

CREATE TABLE faculty_rules (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    academic_year smallint NOT NULL CHECK (academic_year BETWEEN 2000 AND 2100),
    kind text NOT NULL CHECK (kind IN ('COEFFICIENT', 'QUOTA', 'LIMIT')),
    code text NOT NULL CHECK (code = btrim(code) AND code <> ''),
    min_value numeric(8,2),
    max_value numeric(8,2),
    value numeric(8,2) NOT NULL CHECK (value >= 0),
    approved_by uuid REFERENCES users (id),
    approved_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT faculty_rules_range CHECK (min_value <= max_value),
    CONSTRAINT faculty_rules_approval CHECK ((approved_by IS NULL) = (approved_at IS NULL)),
    CONSTRAINT faculty_rules_once UNIQUE NULLS NOT DISTINCT (faculty_id, academic_year, kind, code, min_value)
);

CREATE TABLE lecturer_workloads (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users (id),
    academic_year smallint NOT NULL CHECK (academic_year BETWEEN 2000 AND 2100),
    teaching_quota numeric(6,2) CHECK (teaching_quota >= 0),
    research_quota numeric(6,2) CHECK (research_quota >= 0),
    reduction_hours numeric(6,2) CHECK (reduction_hours >= 0),
    teaching_hours numeric(6,2) CHECK (teaching_hours >= 0),
    thesis_hours numeric(6,2) CHECK (thesis_hours >= 0),
    research_hours numeric(6,2) CHECK (research_hours >= 0),
    overtime_hours numeric(6,2) CHECK (overtime_hours >= 0),
    approved_by uuid REFERENCES users (id),
    approved_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT lecturer_workloads_once UNIQUE (user_id, academic_year),
    CONSTRAINT lecturer_workloads_closing CHECK (num_nonnulls(teaching_hours, thesis_hours, research_hours,
        overtime_hours, approved_by, approved_at) IN (0, 6)),
    CONSTRAINT lecturer_workloads_closed_quota CHECK (approved_at IS NULL
        OR num_nulls(teaching_quota, research_quota, reduction_hours) = 0)
);
