ALTER TABLE research_authors ADD COLUMN confirmed_at timestamptz;
UPDATE research_authors SET confirmed_at = created_at;
