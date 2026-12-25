CREATE TABLE research_outputs (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    declared_by uuid NOT NULL REFERENCES users (id),
    academic_year smallint NOT NULL CHECK (academic_year BETWEEN 2000 AND 2100),
    category text NOT NULL CHECK (category IN ('ISI_Q12', 'ISI_Q34', 'SCOPUS', 'DOMESTIC', 'PROJECT', 'BOOK')),
    title text NOT NULL CHECK (title = btrim(title) AND length(title) BETWEEN 1 AND 500),
    doi_or_code text CHECK (doi_or_code = btrim(doi_or_code) AND length(doi_or_code) BETWEEN 1 AND 100),
    issn_isbn text CHECK (issn_isbn = btrim(issn_isbn) AND issn_isbn <> ''),
    total_authors integer NOT NULL CHECK (total_authors > 0),
    evidence_file_id uuid NOT NULL REFERENCES files (id),
    status text NOT NULL DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'VERIFIED', 'REJECTED')),
    verified_by uuid REFERENCES users (id),
    verified_at timestamptz,
    approved_by uuid REFERENCES users (id),
    approved_at timestamptz,
    review_note text CHECK (btrim(review_note) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT research_outputs_verification CHECK ((verified_by IS NULL) = (verified_at IS NULL)),
    CONSTRAINT research_outputs_verified CHECK (status <> 'VERIFIED' OR verified_at IS NOT NULL),
    CONSTRAINT research_outputs_approval CHECK ((approved_by IS NULL) = (approved_at IS NULL)),
    -- The secretary verifies first. The vice dean's approval is approved_at on a verified row.
    CONSTRAINT research_outputs_approved CHECK (approved_at IS NULL OR status = 'VERIFIED'),
    CONSTRAINT research_outputs_reason CHECK (status <> 'REJECTED' OR review_note IS NOT NULL)
);
CREATE UNIQUE INDEX research_outputs_doi ON research_outputs (academic_year, lower(doi_or_code));
CREATE UNIQUE INDEX research_outputs_title ON research_outputs (academic_year, category, lower(title));
CREATE INDEX research_outputs_declared_by ON research_outputs (declared_by);

CREATE TABLE research_authors (
    output_id uuid NOT NULL REFERENCES research_outputs (id),
    lecturer_id uuid NOT NULL REFERENCES users (id),
    author_role text NOT NULL CHECK (author_role IN ('FIRST_CORR', 'CO_AUTHOR')),
    converted_hours numeric(6,2) CHECK (converted_hours >= 0),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (output_id, lecturer_id)
);
CREATE INDEX research_authors_lecturer ON research_authors (lecturer_id);
