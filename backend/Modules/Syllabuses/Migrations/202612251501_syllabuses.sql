CREATE TABLE syllabuses (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    course_id uuid NOT NULL REFERENCES courses (id),
    version_no integer NOT NULL CHECK (version_no > 0),
    file_id uuid NOT NULL REFERENCES files (id),
    change_note text CHECK (change_note = btrim(change_note) AND change_note <> ''),
    status text NOT NULL DEFAULT 'DRAFT'
        CHECK (status IN ('DRAFT', 'HEAD_REVIEW', 'VICE_DEAN_REVIEW', 'DEAN_REVIEW', 'APPROVED', 'RETURNED')),
    written_by uuid NOT NULL REFERENCES users (id),
    approved_by uuid REFERENCES users (id),
    approved_at timestamptz,
    return_reason text CHECK (btrim(return_reason) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT syllabuses_version UNIQUE (course_id, version_no),
    -- The first version has nothing to compare with.
    CONSTRAINT syllabuses_change CHECK (version_no = 1 OR change_note IS NOT NULL),
    CONSTRAINT syllabuses_approval CHECK ((approved_by IS NULL) = (approved_at IS NULL)),
    CONSTRAINT syllabuses_approved CHECK ((status = 'APPROVED') = (approved_at IS NOT NULL)),
    CONSTRAINT syllabuses_returned CHECK ((status = 'RETURNED') = (return_reason IS NOT NULL))
);
-- One version at a time is on its way to approval.
CREATE UNIQUE INDEX syllabuses_open ON syllabuses (course_id) WHERE status <> 'APPROVED';

CREATE TABLE course_outcomes (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    syllabus_id uuid NOT NULL REFERENCES syllabuses (id),
    position smallint NOT NULL CHECK (position > 0),
    code text NOT NULL CHECK (code = btrim(code) AND code <> ''),
    content text NOT NULL CHECK (content = btrim(content) AND content <> ''),
    CONSTRAINT course_outcomes_position UNIQUE (syllabus_id, position)
);
CREATE UNIQUE INDEX course_outcomes_code ON course_outcomes (syllabus_id, lower(code));

CREATE TABLE outcome_links (
    course_outcome_id uuid NOT NULL REFERENCES course_outcomes (id) ON DELETE CASCADE,
    program_outcome_id uuid NOT NULL REFERENCES program_outcomes (id),
    PRIMARY KEY (course_outcome_id, program_outcome_id)
);
CREATE INDEX outcome_links_program_outcome ON outcome_links (program_outcome_id);
