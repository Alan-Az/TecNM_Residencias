-- Nuevas vistas SQL para unificar todas las búsquedas de tablas en el módulo de Búsquedas Global
BEGIN;

DROP VIEW IF EXISTS vw_search_careers CASCADE;
CREATE OR REPLACE VIEW vw_search_careers AS
SELECT
    c.id AS id,
    c.code AS code,
    COALESCE(c.acronym, '') AS acronym,
    c.name AS name,
    c.is_active AS is_active
FROM careers c;

DROP VIEW IF EXISTS vw_search_roles CASCADE;
CREATE OR REPLACE VIEW vw_search_roles AS
SELECT
    r.id AS id,
    r.code AS code,
    r.name AS name,
    COALESCE(r.description, '') AS description,
    r.is_active AS is_active
FROM roles r;

DROP VIEW IF EXISTS vw_search_official_templates CASCADE;
CREATE OR REPLACE VIEW vw_search_official_templates AS
SELECT
    t.id AS id,
    t.code AS code,
    t.name AS name,
    COALESCE(t.category, '') AS category,
    COALESCE(t.description, '') AS description,
    t.is_active AS is_active
FROM official_templates t;

DROP VIEW IF EXISTS vw_search_documents CASCADE;
CREATE OR REPLACE VIEW vw_search_documents AS
SELECT
    d.id AS id,
    d.file_name AS file_name,
    d.document_type::text AS document_type,
    d.status::text AS status,
    CONCAT(s.first_name, ' ', s.last_name_1) AS student_name,
    COALESCE(s.control_number, '') AS control_number,
    COALESCE(p.advisor_id, s.advisor_id) AS advisor_id,
    s.career_id AS career_id,
    d.is_active AS is_active
FROM documents d
LEFT JOIN projects p ON d.project_id = p.id
LEFT JOIN students s ON p.student_id = s.id;

DROP VIEW IF EXISTS vw_search_notifications CASCADE;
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
