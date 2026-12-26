-- The training office decides who left the school. The records of these students are kept.
ALTER TABLE students
    ADD COLUMN study_status text NOT NULL DEFAULT 'STUDYING' CHECK (study_status IN ('STUDYING', 'EXPELLED', 'GRADUATED')),
    ADD COLUMN status_decided_on date,
    ADD COLUMN status_semester_id uuid REFERENCES semesters (id),
    -- Whoever left has the day and the semester of the decision.
    ADD CONSTRAINT students_left CHECK (study_status = 'STUDYING' OR (status_decided_on IS NOT NULL AND status_semester_id IS NOT NULL));
