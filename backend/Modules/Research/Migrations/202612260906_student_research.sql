CREATE TABLE student_projects (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    academic_year smallint NOT NULL CHECK (academic_year BETWEEN 2000 AND 2100),
    title text NOT NULL CHECK (title = btrim(title) AND length(title) BETWEEN 2 AND 300),
    supervisor_id uuid NOT NULL REFERENCES users (id),
    due_on date NOT NULL,
    status text NOT NULL DEFAULT 'PROPOSED' CHECK (status IN ('PROPOSED', 'IN_PROGRESS', 'SUBMITTED', 'FINISHED')),
    -- The Vice Dean for research looks first, then the Dean approves.
    endorsed_by uuid REFERENCES users (id),
    endorsed_at timestamptz,
    approved_by uuid REFERENCES users (id),
    approved_at timestamptz,
    return_reason text CHECK (btrim(return_reason) <> ''),
    report_file_id uuid REFERENCES files (id),
    minutes_file_id uuid REFERENCES files (id),
    result text CHECK (result IN ('PASSED', 'FAILED')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT student_projects_endorsement CHECK ((endorsed_by IS NULL) = (endorsed_at IS NULL)),
    CONSTRAINT student_projects_approval CHECK ((approved_by IS NULL) = (approved_at IS NULL)),
    CONSTRAINT student_projects_order CHECK (approved_at IS NULL OR endorsed_at IS NOT NULL),
    CONSTRAINT student_projects_approved CHECK ((status = 'PROPOSED') = (approved_at IS NULL)),
    CONSTRAINT student_projects_report CHECK (status NOT IN ('SUBMITTED', 'FINISHED') OR report_file_id IS NOT NULL),
    CONSTRAINT student_projects_result CHECK (
        (status = 'FINISHED') = (result IS NOT NULL) AND (status <> 'FINISHED' OR minutes_file_id IS NOT NULL))
);
CREATE UNIQUE INDEX student_projects_title ON student_projects (faculty_id, academic_year, lower(title));
CREATE INDEX student_projects_supervisor ON student_projects (supervisor_id);

CREATE TABLE student_project_members (
    project_id uuid NOT NULL REFERENCES student_projects (id),
    student_id uuid NOT NULL REFERENCES students (id),
    is_leader boolean NOT NULL DEFAULT false,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (project_id, student_id)
);
CREATE UNIQUE INDEX student_project_members_one_leader ON student_project_members (project_id) WHERE is_leader;
CREATE INDEX student_project_members_student ON student_project_members (student_id);

CREATE TABLE conferences (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 300),
    held_on date NOT NULL,
    place text NOT NULL CHECK (place = btrim(place) AND length(place) BETWEEN 2 AND 200),
    plan_file_id uuid NOT NULL REFERENCES files (id),
    proceedings_file_id uuid REFERENCES files (id),
    status text NOT NULL DEFAULT 'PROPOSED' CHECK (status IN ('PROPOSED', 'APPROVED')),
    endorsed_by uuid REFERENCES users (id),
    endorsed_at timestamptz,
    approved_by uuid REFERENCES users (id),
    approved_at timestamptz,
    return_reason text CHECK (btrim(return_reason) <> ''),
    created_by uuid NOT NULL REFERENCES users (id),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT conferences_endorsement CHECK ((endorsed_by IS NULL) = (endorsed_at IS NULL)),
    CONSTRAINT conferences_approval CHECK ((approved_by IS NULL) = (approved_at IS NULL)),
    CONSTRAINT conferences_order CHECK (approved_at IS NULL OR endorsed_at IS NOT NULL),
    CONSTRAINT conferences_approved CHECK ((status = 'APPROVED') = (approved_at IS NOT NULL)),
    CONSTRAINT conferences_proceedings CHECK (proceedings_file_id IS NULL OR status = 'APPROVED')
);
CREATE UNIQUE INDEX conferences_name ON conferences (faculty_id, held_on, lower(name));
