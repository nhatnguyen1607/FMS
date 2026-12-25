-- The latest sections that the training office sent. A plan works on its own copy in course_sections, so a change of the
-- office never alters a submitted or approved plan. The sessions have the form that TeachingSql.Sessions produces.
CREATE TABLE received_sections (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    semester_id uuid NOT NULL REFERENCES semesters (id),
    course_id uuid NOT NULL REFERENCES courses (id),
    class_code text NOT NULL CHECK (class_code = btrim(class_code) AND length(class_code) BETWEEN 1 AND 30),
    student_count integer NOT NULL CHECK (student_count >= 0),
    language text NOT NULL CHECK (language IN ('VI', 'EN')),
    class_type text NOT NULL CHECK (class_type IN ('STANDARD', 'CLC')),
    sessions jsonb NOT NULL CHECK (jsonb_typeof(sessions) = 'array'),
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT received_sections_once UNIQUE (semester_id, class_code)
);
CREATE INDEX received_sections_course ON received_sections (course_id);
