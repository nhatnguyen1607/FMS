CREATE TABLE thesis_councils (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    department_id uuid NOT NULL REFERENCES departments (id),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 150),
    defends_at timestamptz,
    room text CHECK (room = btrim(room) AND room <> ''),
    status text NOT NULL DEFAULT 'DRAFT' CHECK (status IN ('DRAFT', 'DEPT_PROPOSED', 'DEAN_APPROVED', 'REJECTED')),
    reviewed_by uuid REFERENCES users (id),
    reviewed_at timestamptz,
    review_note text CHECK (btrim(review_note) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (id, semester_id),
    CONSTRAINT thesis_councils_review CHECK ((reviewed_by IS NULL) = (reviewed_at IS NULL)),
    CONSTRAINT thesis_councils_reviewed CHECK (status IN ('DRAFT', 'DEPT_PROPOSED') OR reviewed_at IS NOT NULL),
    CONSTRAINT thesis_councils_reason CHECK (status <> 'REJECTED' OR review_note IS NOT NULL)
);
CREATE UNIQUE INDEX thesis_councils_name ON thesis_councils (department_id, semester_id, lower(name));

CREATE TABLE thesis_council_members (
    council_id uuid NOT NULL REFERENCES thesis_councils (id),
    lecturer_id uuid NOT NULL REFERENCES users (id),
    role text NOT NULL CHECK (role IN ('CHAIR', 'SECRETARY', 'MEMBER')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (council_id, lecturer_id)
);
CREATE UNIQUE INDEX thesis_council_members_single_role ON thesis_council_members (council_id, role) WHERE role <> 'MEMBER';
CREATE INDEX thesis_council_members_lecturer ON thesis_council_members (lecturer_id);

-- Each attempt is one row. A student who failed registers again in a later semester and the old row stays.
CREATE TABLE theses (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    student_id uuid NOT NULL REFERENCES students (id),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    department_id uuid NOT NULL REFERENCES departments (id),
    supervisor_id uuid NOT NULL REFERENCES users (id),
    reviewer_id uuid REFERENCES users (id),
    council_id uuid,
    title_vi text NOT NULL CHECK (title_vi = btrim(title_vi) AND length(title_vi) BETWEEN 1 AND 300),
    title_en text NOT NULL CHECK (title_en = btrim(title_en) AND length(title_en) BETWEEN 1 AND 300),
    status text NOT NULL DEFAULT 'IN_PROGRESS' CHECK (status IN ('IN_PROGRESS', 'PASSED', 'FAILED')),
    plagiarism_rate numeric(5,2) CHECK (plagiarism_rate BETWEEN 0 AND 100),
    supervisor_score numeric(4,2) CHECK (supervisor_score BETWEEN 0 AND 10),
    reviewer_score numeric(4,2) CHECK (reviewer_score BETWEEN 0 AND 10),
    council_score numeric(4,2) CHECK (council_score BETWEEN 0 AND 10),
    final_score numeric(4,2) CHECK (final_score BETWEEN 0 AND 10),
    converted_hours numeric(6,2) CHECK (converted_hours >= 0),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT theses_council FOREIGN KEY (council_id, semester_id) REFERENCES thesis_councils (id, semester_id),
    CONSTRAINT theses_reviewer CHECK (reviewer_id <> supervisor_id),
    CONSTRAINT theses_passed_score CHECK (status <> 'PASSED' OR final_score IS NOT NULL),
    CONSTRAINT theses_once_per_semester UNIQUE (student_id, semester_id)
);
CREATE UNIQUE INDEX theses_one_not_failed ON theses (student_id) WHERE status <> 'FAILED';
CREATE INDEX theses_department ON theses (department_id, semester_id);
CREATE INDEX theses_supervisor ON theses (supervisor_id);
CREATE INDEX theses_reviewer_id ON theses (reviewer_id);
CREATE INDEX theses_council_id ON theses (council_id);

CREATE TABLE thesis_milestones (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    thesis_id uuid NOT NULL REFERENCES theses (id),
    -- 1 outline approved, 2 draft submitted, 3 plagiarism checked, 4 defended.
    step smallint NOT NULL CHECK (step BETWEEN 1 AND 4),
    due_on date NOT NULL,
    completed_at timestamptz,
    completed_by uuid REFERENCES users (id),
    file_id uuid REFERENCES files (id),
    note text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT thesis_milestones_once UNIQUE (thesis_id, step),
    CONSTRAINT thesis_milestones_completion CHECK ((completed_at IS NULL) = (completed_by IS NULL))
);
