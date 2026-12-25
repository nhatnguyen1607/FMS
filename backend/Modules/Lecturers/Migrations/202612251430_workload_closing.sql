-- The faculty that closed the year. People may move to another faculty later, and the closed year stays with this one.
ALTER TABLE lecturer_workloads
    ADD COLUMN faculty_id uuid REFERENCES faculties (id),
    DROP CONSTRAINT lecturer_workloads_closing,
    ADD CONSTRAINT lecturer_workloads_closing CHECK (num_nonnulls(teaching_hours, thesis_hours, research_hours,
        overtime_hours, approved_by, approved_at, faculty_id) IN (0, 7));
CREATE INDEX lecturer_workloads_faculty ON lecturer_workloads (faculty_id, academic_year);
