CREATE TABLE lecturer_profiles (
    user_id uuid PRIMARY KEY REFERENCES users (id),
    academic_rank text CHECK (academic_rank IN ('GS','PGS')),
    degree text CHECK (degree IN ('TSKH','TS','THS','CN')),
    research_interests text CHECK (length(research_interests) <= 2000),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE TABLE lecturer_qualifications (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users (id),
    kind text NOT NULL CHECK (kind IN ('EDUCATION','LANGUAGE','PEDAGOGY')),
    title text NOT NULL CHECK (title = btrim(title) AND length(title) BETWEEN 2 AND 200),
    field_of_study text,
    issuer text NOT NULL CHECK (issuer = btrim(issuer) AND length(issuer) BETWEEN 2 AND 200),
    issued_year smallint NOT NULL CHECK (issued_year BETWEEN 1950 AND 2100),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT qualifications_field CHECK (kind = 'EDUCATION' OR field_of_study IS NULL),
    CONSTRAINT qualifications_once UNIQUE (user_id, kind, title, issuer, issued_year)
);
