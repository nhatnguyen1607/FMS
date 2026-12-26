-- The last time the personnel office named this person. Everybody of one delivery gets the same time,
-- so an older time than the newest one means that the person is no longer sent.
ALTER TABLE users ADD COLUMN last_received_at timestamptz;
