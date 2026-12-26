CREATE TABLE student_classes (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    code text NOT NULL CONSTRAINT student_classes_code_key UNIQUE CHECK (code = btrim(code) AND code <> ''),
    cohort smallint NOT NULL CHECK (cohort BETWEEN 2000 AND 2100),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (id, faculty_id)
);
CREATE INDEX student_classes_faculty ON student_classes (faculty_id);

ALTER TABLE students
    ADD COLUMN class_id uuid,
    -- A student and their class belong to the same faculty.
    ADD CONSTRAINT students_class FOREIGN KEY (class_id, faculty_id) REFERENCES student_classes (id, faculty_id);
CREATE INDEX students_class_id ON students (class_id);
