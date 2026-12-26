-- Lets one exclusion constraint compare a uuid and a range.
CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE requests (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    number bigint GENERATED ALWAYS AS IDENTITY,
    code text GENERATED ALWAYS AS ('DT-' || lpad(number::text, greatest(6, length(number::text)), '0')) STORED,
    kind text NOT NULL CHECK (kind IN ('LEAVE', 'TRAVEL', 'CLASS_CHANGE', 'REFERRAL', 'PURCHASE')),
    created_by uuid NOT NULL REFERENCES users (id),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    department_id uuid,
    title text NOT NULL CHECK (title = btrim(title) AND length(title) BETWEEN 2 AND 200),
    content text NOT NULL CHECK (content = btrim(content) AND length(content) BETWEEN 2 AND 5000),
    starts_on date,
    ends_on date,
    student_id uuid REFERENCES students (id),
    -- The amount that was asked for, in dong.
    amount numeric(15,0) CHECK (amount > 0),
    file_id uuid REFERENCES files (id),
    status text NOT NULL DEFAULT 'DRAFT' CHECK (status IN ('DRAFT', 'PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT requests_code_key UNIQUE (code),
    CONSTRAINT requests_department FOREIGN KEY (department_id, faculty_id) REFERENCES departments (id, faculty_id),
    -- The Secretary writes referral letters for the faculty. Every other request comes from somebody in a department.
    CONSTRAINT requests_department_scope CHECK ((kind = 'REFERRAL') = (department_id IS NULL)),
    CONSTRAINT requests_dates CHECK ((starts_on IS NULL) = (ends_on IS NULL) AND ends_on >= starts_on),
    CONSTRAINT requests_period CHECK (
        CASE WHEN kind IN ('LEAVE', 'TRAVEL') THEN starts_on IS NOT NULL
             WHEN kind = 'REFERRAL' THEN true
             ELSE starts_on IS NULL END),
    CONSTRAINT requests_student CHECK ((kind = 'REFERRAL') = (student_id IS NOT NULL)),
    CONSTRAINT requests_amount CHECK ((kind = 'PURCHASE') = (amount IS NOT NULL))
);
CREATE INDEX requests_created_by ON requests (created_by);
CREATE INDEX requests_faculty ON requests (faculty_id, status);
CREATE INDEX requests_department_id ON requests (department_id, status);
CREATE INDEX requests_student_id ON requests (student_id);

CREATE TABLE request_steps (
    request_id uuid NOT NULL REFERENCES requests (id),
    step_no smallint NOT NULL CHECK (step_no BETWEEN 1 AND 2),
    approver_role text NOT NULL CHECK (approver_role IN ('DepartmentHead', 'Dean')),
    -- Empty until the step before it is approved. The 48 hours count from here.
    received_at timestamptz,
    decided_by uuid REFERENCES users (id),
    decided_at timestamptz,
    decided_ip inet,
    result text CHECK (result IN ('APPROVED', 'REJECTED')),
    reason text CHECK (reason = btrim(reason) AND length(reason) BETWEEN 2 AND 500),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (request_id, step_no),
    CONSTRAINT request_steps_decision CHECK (
        (decided_by IS NULL) = (decided_at IS NULL) AND (decided_by IS NULL) = (result IS NULL)),
    CONSTRAINT request_steps_received CHECK (decided_at IS NULL OR (received_at IS NOT NULL AND decided_at >= received_at)),
    CONSTRAINT request_steps_ip CHECK (decided_ip IS NULL OR decided_at IS NOT NULL),
    CONSTRAINT request_steps_reason CHECK (result IS DISTINCT FROM 'REJECTED' OR reason IS NOT NULL)
);
-- A request waits at one step at a time.
CREATE UNIQUE INDEX request_steps_waiting ON request_steps (request_id) WHERE received_at IS NOT NULL AND decided_at IS NULL;
CREATE INDEX request_steps_decided_by ON request_steps (decided_by);

CREATE TABLE class_changes (
    request_id uuid PRIMARY KEY REFERENCES requests (id),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    class_code text NOT NULL CHECK (class_code = btrim(class_code) AND class_code <> ''),
    old_date date NOT NULL,
    old_first_period smallint NOT NULL CHECK (old_first_period BETWEEN 1 AND 20),
    old_last_period smallint NOT NULL CHECK (old_last_period BETWEEN 1 AND 20),
    new_date date NOT NULL,
    new_first_period smallint NOT NULL CHECK (new_first_period BETWEEN 1 AND 20),
    new_last_period smallint NOT NULL CHECK (new_last_period BETWEEN 1 AND 20),
    new_room text NOT NULL CHECK (new_room = btrim(new_room) AND length(new_room) BETWEEN 1 AND 50),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT class_changes_periods CHECK (old_last_period >= old_first_period AND new_last_period >= new_first_period)
);
CREATE INDEX class_changes_semester ON class_changes (semester_id);

CREATE TABLE delegations (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    vice_dean_id uuid NOT NULL REFERENCES users (id),
    starts_on date NOT NULL,
    ends_on date NOT NULL,
    delegated_by uuid NOT NULL REFERENCES users (id),
    -- Set when the Dean takes the right back before ends_on.
    ended_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT delegations_dates CHECK (ends_on >= starts_on),
    CONSTRAINT delegations_other_person CHECK (vice_dean_id <> delegated_by),
    CONSTRAINT delegations_one_at_a_time EXCLUDE USING gist (faculty_id WITH =, daterange(starts_on, ends_on, '[]') WITH &&)
        WHERE (ended_at IS NULL)
);
CREATE INDEX delegations_vice_dean ON delegations (vice_dean_id);
