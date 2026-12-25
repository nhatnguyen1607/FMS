CREATE TABLE programs (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    major_id uuid NOT NULL REFERENCES majors (id),
    code text NOT NULL UNIQUE CHECK (code = btrim(code) AND code <> ''),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 200),
    -- The year in which the first students of this programme were admitted. It applies until the major gets a newer one.
    first_cohort smallint NOT NULL CHECK (first_cohort BETWEEN 2000 AND 2100),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    -- Checked at the end, so one delivery can move several programmes by a year.
    CONSTRAINT programs_cohort UNIQUE (major_id, first_cohort) DEFERRABLE INITIALLY DEFERRED
);

CREATE TABLE program_courses (
    program_id uuid NOT NULL REFERENCES programs (id),
    course_id uuid NOT NULL REFERENCES courses (id),
    knowledge_block text NOT NULL CHECK (knowledge_block = btrim(knowledge_block) AND knowledge_block <> ''),
    planned_semester smallint CHECK (planned_semester > 0),
    created_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (program_id, course_id)
);
CREATE INDEX program_courses_course ON program_courses (course_id);

-- A text never changes, because approved syllabuses point at it. A new text is a new row and the old one gets a retired_at.
CREATE TABLE program_outcomes (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    program_id uuid NOT NULL REFERENCES programs (id),
    code text NOT NULL CHECK (code = btrim(code) AND code <> ''),
    content text NOT NULL CHECK (content = btrim(content) AND content <> ''),
    retired_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT program_outcomes_text UNIQUE (program_id, code, content)
);
CREATE UNIQUE INDEX program_outcomes_code ON program_outcomes (program_id, code) WHERE retired_at IS NULL;
