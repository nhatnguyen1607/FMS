-- Lets one exclusion constraint compare a uuid and a range.
CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE lab_rooms (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    faculty_id uuid NOT NULL REFERENCES faculties (id),
    -- The same code as the room of a class in the timetable.
    code text NOT NULL CHECK (code = btrim(code) AND length(code) BETWEEN 1 AND 50),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 150),
    capacity integer NOT NULL CHECK (capacity > 0),
    in_use boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX lab_rooms_code ON lab_rooms (lower(code));
CREATE INDEX lab_rooms_faculty ON lab_rooms (faculty_id);

CREATE TABLE lab_equipment (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    room_id uuid NOT NULL REFERENCES lab_rooms (id),
    code text NOT NULL CHECK (code = btrim(code) AND length(code) BETWEEN 1 AND 50),
    name text NOT NULL CHECK (name = btrim(name) AND length(name) BETWEEN 2 AND 150),
    quantity integer NOT NULL CHECK (quantity > 0),
    condition text NOT NULL DEFAULT 'WORKING' CHECK (condition IN ('WORKING', 'BROKEN')),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX lab_equipment_code ON lab_equipment (lower(code));
CREATE INDEX lab_equipment_room ON lab_equipment (room_id);

CREATE TABLE lab_bookings (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    room_id uuid NOT NULL REFERENCES lab_rooms (id),
    used_on date NOT NULL,
    first_period smallint NOT NULL CHECK (first_period BETWEEN 1 AND 20),
    last_period smallint NOT NULL CHECK (last_period BETWEEN 1 AND 20),
    booked_by uuid NOT NULL REFERENCES users (id),
    -- Empty when the Secretary books for the faculty.
    department_id uuid REFERENCES departments (id),
    purpose text NOT NULL CHECK (purpose = btrim(purpose) AND length(purpose) BETWEEN 2 AND 500),
    people_count integer NOT NULL CHECK (people_count > 0),
    status text NOT NULL DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED', 'CANCELLED')),
    reviewed_by uuid REFERENCES users (id),
    reviewed_at timestamptz,
    review_note text CHECK (btrim(review_note) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT lab_bookings_periods CHECK (last_period >= first_period),
    CONSTRAINT lab_bookings_review CHECK ((reviewed_by IS NULL) = (reviewed_at IS NULL)),
    CONSTRAINT lab_bookings_reviewed CHECK (status IN ('PENDING', 'CANCELLED') OR reviewed_at IS NOT NULL),
    CONSTRAINT lab_bookings_reason CHECK (status <> 'REJECTED' OR review_note IS NOT NULL),
    -- Waiting bookings may overlap. The approver chooses one.
    CONSTRAINT lab_bookings_no_overlap EXCLUDE USING gist (room_id WITH =, used_on WITH =,
        int4range(first_period, last_period, '[]') WITH &&) WHERE (status = 'APPROVED')
);
CREATE INDEX lab_bookings_day ON lab_bookings (room_id, used_on);
CREATE INDEX lab_bookings_booked_by ON lab_bookings (booked_by);

CREATE TABLE equipment_reports (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    equipment_id uuid NOT NULL REFERENCES lab_equipment (id),
    reported_by uuid NOT NULL REFERENCES users (id),
    description text NOT NULL CHECK (description = btrim(description) AND length(description) BETWEEN 2 AND 2000),
    status text NOT NULL DEFAULT 'NEW' CHECK (status IN ('NEW', 'IN_PROGRESS', 'DONE')),
    handled_by uuid REFERENCES users (id),
    outcome text CHECK (btrim(outcome) <> ''),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT equipment_reports_handled CHECK ((status = 'NEW') = (handled_by IS NULL)),
    CONSTRAINT equipment_reports_outcome CHECK ((status = 'DONE') = (outcome IS NOT NULL))
);
CREATE INDEX equipment_reports_equipment ON equipment_reports (equipment_id);
