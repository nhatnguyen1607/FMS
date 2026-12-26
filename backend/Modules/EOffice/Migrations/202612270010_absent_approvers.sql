-- What the Vice Dean may do in the delegation: decide requests, or everything that the Dean decides.
ALTER TABLE delegations ADD COLUMN covers text NOT NULL DEFAULT 'REQUESTS' CHECK (covers IN ('REQUESTS', 'ALL'));

-- True when the faculty decided a step that the department head left waiting for too long.
ALTER TABLE request_steps ADD COLUMN in_place boolean NOT NULL DEFAULT false;

-- An approved request can be cancelled. It stays approved until the faculty confirms that.
ALTER TABLE requests DROP CONSTRAINT requests_status_check;
ALTER TABLE requests ADD CONSTRAINT requests_status_check
    CHECK (status IN ('DRAFT', 'PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN', 'CANCELLED'));
ALTER TABLE requests ADD COLUMN cancel_requested_at timestamptz;
ALTER TABLE requests ADD COLUMN cancel_reason text CHECK (cancel_reason = btrim(cancel_reason) AND length(cancel_reason) BETWEEN 2 AND 500);
ALTER TABLE requests ADD CONSTRAINT requests_cancel CHECK (
    (cancel_requested_at IS NULL) = (cancel_reason IS NULL)
    AND (cancel_requested_at IS NULL OR status IN ('APPROVED', 'CANCELLED'))
    AND (status <> 'CANCELLED' OR cancel_requested_at IS NOT NULL));

-- A Vice Dean and a Secretary ask for themselves without a department.
ALTER TABLE requests DROP CONSTRAINT requests_department_scope;
ALTER TABLE requests ADD CONSTRAINT requests_department_scope CHECK (kind <> 'REFERRAL' OR department_id IS NULL);

-- Who acts as the Dean today. Messages for the Dean also go to them.
CREATE VIEW acting_deans AS
SELECT d.id AS delegation_id, d.vice_dean_id AS person_id, d.faculty_id AS for_faculty, d.ends_on
FROM delegations d
WHERE d.covers = 'ALL' AND d.ended_at IS NULL
    AND (now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date BETWEEN d.starts_on AND d.ends_on
    AND EXISTS (SELECT 1 FROM assignments a JOIN users u ON u.id = a.user_id
        WHERE a.user_id = d.vice_dean_id AND a.faculty_id = d.faculty_id AND a.role = 'ViceDean' AND u.status = 'ACTIVE');
