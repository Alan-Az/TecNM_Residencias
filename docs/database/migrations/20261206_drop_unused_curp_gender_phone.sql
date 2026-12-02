-- Eliminación de columnas personales sin uso en flujos de negocio (curp, gender, phone)
-- Conserva companies.contact_phone (contacto de empresa receptora externa).
BEGIN;

DROP VIEW IF EXISTS vw_search_students CASCADE;
DROP VIEW IF EXISTS vw_search_advisors CASCADE;

ALTER TABLE users DROP COLUMN IF EXISTS phone;
ALTER TABLE students DROP COLUMN IF EXISTS curp;
ALTER TABLE students DROP COLUMN IF EXISTS gender;
ALTER TABLE students DROP COLUMN IF EXISTS phone;
ALTER TABLE advisors DROP COLUMN IF EXISTS phone;
ALTER TABLE career_heads DROP COLUMN IF EXISTS phone;

CREATE OR REPLACE VIEW vw_search_students AS
SELECT
    s.id AS id,
    s.user_id AS user_id,
    s.control_number AS control_number,
    CONCAT(s.first_name, ' ', s.last_name_1, COALESCE(' ' || s.last_name_2, '')) AS full_name,
    COALESCE(u.email, '') AS email,
    s.career_id AS career_id,
    s.is_active AS is_active
FROM students s
LEFT JOIN users u ON s.user_id = u.id;

CREATE OR REPLACE VIEW vw_search_advisors AS
SELECT
    a.id AS id,
    a.full_name AS full_name,
    COALESCE(a.title, '') AS title,
    a.advisor_type::text AS advisor_type,
    a.department_id AS department_id,
    COALESCE(u.email, '') AS email,
    (SELECT COUNT(*)::int FROM students s WHERE s.advisor_id = a.id AND s.is_active = true) AS assigned_students_count,
    a.is_active AS is_active
FROM advisors a
LEFT JOIN users u ON a.user_id = u.id
WHERE u.role IS NULL OR u.role IN ('advisor', 'academico', 'Advisor', 'Academic');

COMMIT;
