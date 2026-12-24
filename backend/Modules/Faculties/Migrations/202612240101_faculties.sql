CREATE SCHEMA fms_faculties;
ALTER TABLE fms_access.faculties SET SCHEMA fms_faculties;
ALTER TABLE fms_dashboard.departments SET SCHEMA fms_faculties;

DO $$
DECLARE
    fk record;
BEGIN
    FOR fk IN
        SELECT source_schema.nspname AS schema_name, source_table.relname AS table_name, constraint_row.conname
        FROM pg_catalog.pg_constraint constraint_row
        JOIN pg_catalog.pg_class source_table ON source_table.oid = constraint_row.conrelid
        JOIN pg_catalog.pg_namespace source_schema ON source_schema.oid = source_table.relnamespace
        JOIN pg_catalog.pg_class target_table ON target_table.oid = constraint_row.confrelid
        JOIN pg_catalog.pg_namespace target_schema ON target_schema.oid = target_table.relnamespace
        WHERE constraint_row.contype = 'f'
          AND source_schema.oid <> target_schema.oid
          AND source_schema.nspname IN ('fms_access', 'fms_faculties', 'fms_dashboard')
          AND target_schema.nspname IN ('fms_access', 'fms_faculties', 'fms_dashboard')
    LOOP
        EXECUTE format('ALTER TABLE %I.%I DROP CONSTRAINT %I', fk.schema_name, fk.table_name, fk.conname);
    END LOOP;
END;
$$;

CREATE INDEX dashboard_metrics_user_department ON fms_dashboard.period_metrics (user_id, department_id);
CREATE INDEX dashboard_warnings_user_department ON fms_dashboard.warnings (user_id, department_id);
CREATE INDEX dashboard_outcomes_instructor_department ON fms_dashboard.course_outcomes (instructor_id, department_id);
