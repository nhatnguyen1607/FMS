-- Null until somebody changes the plan. Whoever changed it last does not review it.
ALTER TABLE conferences ADD COLUMN edited_by uuid REFERENCES users (id);
