CREATE TABLE teaching_plans (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    department_id uuid NOT NULL REFERENCES departments (id),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    status text NOT NULL DEFAULT 'DRAFT'
        CHECK (status IN ('DRAFT', 'DEPT_PROPOSED', 'DEAN_APPROVED', 'REJECTED', 'SYNCED_SIS')),
    reviewed_by uuid REFERENCES users (id),
    reviewed_at timestamptz,
    review_note text CHECK (btrim(review_note) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT teaching_plans_once UNIQUE (department_id, semester_id),
    CONSTRAINT teaching_plans_review CHECK ((reviewed_by IS NULL) = (reviewed_at IS NULL)),
    CONSTRAINT teaching_plans_reviewed CHECK (status IN ('DRAFT', 'DEPT_PROPOSED') OR reviewed_at IS NOT NULL),
    -- A rejected plan and an approved plan that was reopened both need a reason.
    CONSTRAINT teaching_plans_reason CHECK (reviewed_at IS NULL OR status IN ('DEAN_APPROVED', 'SYNCED_SIS')
        OR review_note IS NOT NULL)
);
CREATE INDEX teaching_plans_semester ON teaching_plans (semester_id);

CREATE TABLE course_sections (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plan_id uuid NOT NULL REFERENCES teaching_plans (id),
    course_id uuid NOT NULL REFERENCES courses (id),
    class_code text NOT NULL CHECK (class_code = btrim(class_code) AND length(class_code) BETWEEN 1 AND 30),
    student_count integer NOT NULL CHECK (student_count >= 0),
    language text NOT NULL DEFAULT 'VI' CHECK (language IN ('VI', 'EN')),
    class_type text NOT NULL DEFAULT 'STANDARD' CHECK (class_type IN ('STANDARD', 'CLC')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT course_sections_once UNIQUE (plan_id, class_code)
);
CREATE INDEX course_sections_course ON course_sections (course_id);

CREATE TABLE section_sessions (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    section_id uuid NOT NULL REFERENCES course_sections (id),
    -- 1 is Monday and 7 is Sunday, as in ISO 8601.
    weekday smallint NOT NULL CHECK (weekday BETWEEN 1 AND 7),
    first_period smallint NOT NULL CHECK (first_period >= 1),
    last_period smallint NOT NULL,
    room text NOT NULL CHECK (room = btrim(room) AND room <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT section_sessions_periods CHECK (first_period <= last_period),
    CONSTRAINT section_sessions_once UNIQUE (section_id, weekday, first_period)
);

CREATE TABLE teaching_assignments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    section_id uuid NOT NULL REFERENCES course_sections (id),
    lecturer_id uuid NOT NULL REFERENCES users (id),
    teaching_role text NOT NULL DEFAULT 'MAIN' CHECK (teaching_role IN ('MAIN', 'ASSIST')),
    k_size numeric(4,2) CHECK (k_size > 0),
    k_lang numeric(4,2) CHECK (k_lang > 0),
    converted_hours numeric(6,2) CHECK (converted_hours >= 0),
    overload_reason text CHECK (btrim(overload_reason) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT teaching_assignments_once UNIQUE (section_id, lecturer_id),
    CONSTRAINT teaching_assignments_hours CHECK (converted_hours IS NULL OR num_nulls(k_size, k_lang) = 0)
);
CREATE UNIQUE INDEX teaching_assignments_main ON teaching_assignments (section_id) WHERE teaching_role = 'MAIN';
CREATE INDEX teaching_assignments_lecturer ON teaching_assignments (lecturer_id);
