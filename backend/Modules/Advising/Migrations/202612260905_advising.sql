-- Lets one exclusion constraint compare a uuid and a range.
CREATE EXTENSION IF NOT EXISTS btree_gist;

-- The school sends the first three tables. FMS only shows them.
CREATE TABLE class_advisers (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    class_id uuid NOT NULL REFERENCES student_classes (id),
    lecturer_id uuid NOT NULL REFERENCES users (id),
    starts_on date NOT NULL,
    ends_on date,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT class_advisers_dates CHECK (ends_on >= starts_on),
    CONSTRAINT class_advisers_one_at_a_time EXCLUDE USING gist (class_id WITH =, daterange(starts_on, ends_on, '[]') WITH &&)
);
CREATE INDEX class_advisers_lecturer ON class_advisers (lecturer_id);

CREATE TABLE course_results (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    student_id uuid NOT NULL REFERENCES students (id),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    course_id uuid NOT NULL REFERENCES courses (id),
    class_code text NOT NULL CHECK (class_code = btrim(class_code) AND class_code <> ''),
    score numeric(4,2) NOT NULL CHECK (score BETWEEN 0 AND 10),
    -- The school decides who passed. FMS does not compare the score with a pass mark.
    passed boolean NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT course_results_once UNIQUE (student_id, semester_id, course_id)
);
CREATE INDEX course_results_course ON course_results (course_id, semester_id);
CREATE INDEX course_results_semester ON course_results (semester_id);

CREATE TABLE student_semesters (
    student_id uuid NOT NULL REFERENCES students (id),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    average_score numeric(4,2) NOT NULL CHECK (average_score BETWEEN 0 AND 10),
    earned_credits smallint NOT NULL CHECK (earned_credits >= 0),
    -- 0 means no warning.
    warning_level smallint NOT NULL DEFAULT 0 CHECK (warning_level >= 0),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (student_id, semester_id)
);
CREATE INDEX student_semesters_warned ON student_semesters (semester_id) WHERE warning_level > 0;

CREATE TABLE advising_entries (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    class_id uuid NOT NULL REFERENCES student_classes (id),
    kind text NOT NULL CHECK (kind IN ('CLASS_MEETING', 'COUNSELLING')),
    held_on date NOT NULL,
    student_id uuid REFERENCES students (id),
    content text NOT NULL CHECK (content = btrim(content) AND length(content) BETWEEN 2 AND 5000),
    follow_up text CHECK (follow_up = btrim(follow_up) AND length(follow_up) BETWEEN 2 AND 2000),
    file_id uuid REFERENCES files (id),
    written_by uuid NOT NULL REFERENCES users (id),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT advising_entries_student CHECK ((kind = 'COUNSELLING') = (student_id IS NOT NULL))
);
CREATE INDEX advising_entries_class ON advising_entries (class_id, held_on);
CREATE INDEX advising_entries_student_id ON advising_entries (student_id);
