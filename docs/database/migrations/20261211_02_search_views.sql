-- Refresh all ten EF-mapped search views without dropping dependent objects.
BEGIN;

CREATE OR REPLACE VIEW vw_search_students AS
SELECT
    s.id AS id,
    s.id AS user_id,
    s.control_number AS control_number,
    CONCAT(s.first_name, ' ', s.last_name_1, COALESCE(' ' || s.last_name_2, '')) AS full_name,
    s.email AS email,
    s.career_id AS career_id,
    s.is_active AS is_active
FROM students s;

CREATE OR REPLACE VIEW vw_search_users AS
SELECT
    MIN(ur.id) AS id,
    MIN(ur.id) AS user_id,
    COALESCE(MAX(s.control_number), MAX(a.employee_code), MAX(ch.employee_code), '') AS control_number,
    COALESCE(
        NULLIF(MAX(CONCAT(s.first_name, ' ', s.last_name_1, COALESCE(' ' || s.last_name_2, ''))), ''),
        NULLIF(MAX(a.full_name), ''),
        NULLIF(MAX(ch.full_name), ''),
        ur.email
    ) AS full_name,
    ur.email AS email,
    STRING_AGG(DISTINCT r.code, ',') AS role,
    COALESCE(MAX(c.name), '') AS career_name,
    BOOL_OR(ur.is_active) AS is_active
FROM user_roles ur
JOIN roles r ON ur.role_id = r.id
LEFT JOIN students s ON LOWER(s.email) = LOWER(ur.email)
LEFT JOIN advisors a ON LOWER(a.email) = LOWER(ur.email)
LEFT JOIN career_heads ch ON LOWER(ch.email) = LOWER(ur.email)
LEFT JOIN careers c ON c.id = COALESCE(s.career_id, ch.career_id, a.department_id)
GROUP BY ur.email;

CREATE OR REPLACE VIEW vw_search_advisors AS
SELECT
    a.id AS id,
    a.full_name AS full_name,
    COALESCE(a.title, '') AS title,
    COALESCE(a.employee_code, '') AS employee_code,
    a.type::text AS advisor_type,
    a.department_id AS department_id,
    a.email AS email,
    (SELECT COUNT(*)::int FROM students s WHERE s.advisor_id = a.id AND s.is_active = true) AS assigned_students_count,
    a.is_active AS is_active
FROM advisors a;

CREATE OR REPLACE VIEW vw_search_projects AS
SELECT
    p.id AS id,
    p.title AS title,
    COALESCE(p.type, '') AS project_type,
    p.status::text AS status,
    CONCAT(s.first_name, ' ', s.last_name_1) AS student_name,
    COALESCE(a.full_name, 'Sin Asignar') AS advisor_name,
    COALESCE(c.name, 'Sin Empresa') AS company_name,
    COALESCE(p.advisor_id, s.advisor_id) AS advisor_id,
    s.career_id AS career_id,
    p.is_active AS is_active
FROM projects p
LEFT JOIN students s ON p.student_id = s.id
LEFT JOIN advisors a ON COALESCE(p.advisor_id, s.advisor_id) = a.id
LEFT JOIN companies c ON p.company_id = c.id
WHERE p.status::text <> 'draft';

CREATE OR REPLACE VIEW vw_search_companies AS
SELECT
    c.id AS id,
    c.name AS name,
    COALESCE(c.rfc, '') AS rfc,
    COALESCE(c.sector, '') AS sector,
    COALESCE(c.contact_name, '') AS contact_name,
    COALESCE(c.contact_email, '') AS contact_email,
    c.is_active AS is_active
FROM companies c;

CREATE OR REPLACE VIEW vw_search_careers AS
SELECT
    c.id AS id,
    c.code AS code,
    COALESCE(c.acronym, '') AS acronym,
    c.name AS name,
    c.is_active AS is_active
FROM careers c;

CREATE OR REPLACE VIEW vw_search_roles AS
SELECT
    r.id AS id,
    r.code AS code,
    r.name AS name,
    COALESCE(r.description, '') AS description,
    r.is_active AS is_active
FROM roles r;

CREATE OR REPLACE VIEW vw_search_official_templates AS
SELECT
    t.id AS id,
    t.code AS code,
    t.name AS name,
    COALESCE(t.category, '') AS category,
    COALESCE(t.description, '') AS description,
    t.is_active AS is_active
FROM official_templates t;

CREATE OR REPLACE VIEW vw_search_documents AS
SELECT
    d.id AS id,
    d.file_name AS file_name,
    d.type::text AS document_type,
    d.status::text AS status,
    CONCAT(s.first_name, ' ', s.last_name_1) AS student_name,
    COALESCE(s.control_number, '') AS control_number,
    COALESCE(p.advisor_id, s.advisor_id) AS advisor_id,
    s.career_id AS career_id,
    d.is_active AS is_active
FROM documents d
LEFT JOIN projects p ON d.project_id = p.id
LEFT JOIN students s ON p.student_id = s.id;

CREATE OR REPLACE VIEW vw_search_notifications AS
SELECT
    n.id AS id,
    n.title AS title,
    COALESCE(n.description, '') AS description,
    COALESCE(n.target_roles, '') AS target_roles,
    n.type::text AS type,
    n.career_id AS career_id,
    n.is_active AS is_active
FROM notifications n;

COMMIT;
