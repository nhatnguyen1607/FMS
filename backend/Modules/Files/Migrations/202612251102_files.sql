CREATE TABLE files (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    file_name text NOT NULL CHECK (length(btrim(file_name)) BETWEEN 1 AND 255),
    content_type text NOT NULL CHECK (content_type <> ''),
    size_bytes bigint NOT NULL CHECK (size_bytes > 0),
    storage_key text NOT NULL UNIQUE CHECK (storage_key <> ''),
    uploaded_by uuid NOT NULL REFERENCES users (id),
    created_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX files_uploaded_by ON files (uploaded_by);
