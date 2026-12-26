-- The list that the responsible office decided. FMS only shows it.
CREATE TABLE scholarship_awards (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    student_id uuid NOT NULL REFERENCES students (id),
    -- The place in the file. The screen keeps that order.
    position integer NOT NULL CHECK (position > 0),
    cohort smallint NOT NULL,
    program text NOT NULL CHECK (program = btrim(program) AND program <> ''),
    -- The number printed in the list. It starts again in every group.
    number integer NOT NULL CHECK (number > 0),
    -- The class as printed. The student may have moved since.
    class_code text NOT NULL CHECK (class_code = btrim(class_code) AND class_code <> ''),
    average_score numeric(4,2) NOT NULL CHECK (average_score BETWEEN 0 AND 10),
    conduct_score smallint NOT NULL CHECK (conduct_score BETWEEN 0 AND 100),
    rank text NOT NULL CHECK (rank = btrim(rank) AND rank <> ''),
    note text CHECK (note = btrim(note) AND note <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT scholarship_awards_once UNIQUE (semester_id, student_id)
);
CREATE INDEX scholarship_awards_student ON scholarship_awards (student_id);
