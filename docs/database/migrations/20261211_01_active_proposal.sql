-- Run against the existing Residency database before deploying the API.
BEGIN;

-- Keep conflicting writes out of the preflight/index creation window.
LOCK TABLE projects IN SHARE MODE;
DO $$
DECLARE
    duplicate_student bigint;
BEGIN
    SELECT student_id INTO duplicate_student
    FROM projects
    WHERE is_active AND status IN ('draft', 'pending', 'proposed', 'under_review', 'approved', 'in_progress')
    GROUP BY student_id HAVING count(*) > 1
    ORDER BY student_id LIMIT 1;

    IF FOUND THEN
        RAISE EXCEPTION 'Multiple active proposals for student_id %. Review the records before retrying.', duplicate_student;
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_projects_one_active_per_student ON projects (student_id)
WHERE is_active AND status IN ('draft', 'pending', 'proposed', 'under_review', 'approved', 'in_progress');

COMMIT;
