-- ==============================================================================
-- Script 2: Índices, Vistas de Búsqueda Global (10 vw_search_*) y Auditoría
-- Sistema de Gestión de Residencias Profesionales TecNM v2
-- RDBMS: PostgreSQL 18+ (Idempotente: seguro en instalación limpia o en caliente)
-- Charset: UTF-8
-- ==============================================================================

BEGIN;

-- ==============================================================================
-- 1. ÍNDICES DE RENDIMIENTO E INTEGRIDAD
-- ==============================================================================

-- Catálogos RBAC y Carreras
CREATE UNIQUE INDEX IF NOT EXISTS ix_careers_code ON careers (code);
CREATE UNIQUE INDEX IF NOT EXISTS ix_roles_code ON roles (code);
CREATE UNIQUE INDEX IF NOT EXISTS ix_modules_slug ON modules (slug);
CREATE INDEX IF NOT EXISTS ix_permissions_module_id ON permissions (module_id);
CREATE UNIQUE INDEX IF NOT EXISTS ix_permissions_slug ON permissions (slug);
CREATE INDEX IF NOT EXISTS ix_role_permissions_permission_id ON role_permissions (permission_id);
CREATE UNIQUE INDEX IF NOT EXISTS ix_role_permissions_role_permission ON role_permissions (role_id, permission_id);

-- Identidad Federada (Roles y Carreras)
CREATE INDEX IF NOT EXISTS ix_user_roles_role_id ON user_roles (role_id);
CREATE UNIQUE INDEX IF NOT EXISTS ux_user_roles_email_lower ON user_roles (lower(email));
CREATE INDEX IF NOT EXISTS ix_user_roles_login_control_user_id ON user_roles (login_control_user_id);
CREATE INDEX IF NOT EXISTS ix_user_careers_email ON user_careers (email);
CREATE INDEX IF NOT EXISTS ix_user_careers_career_id ON user_careers (career_id);

-- Asesores, Departamentos y Jefes de Carrera
CREATE UNIQUE INDEX IF NOT EXISTS ix_advisors_email ON advisors (email);
CREATE UNIQUE INDEX IF NOT EXISTS ix_advisors_login_control_user_id
    ON advisors (login_control_user_id) WHERE login_control_user_id IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS ix_advisors_employee_code
    ON advisors (employee_code) WHERE employee_code IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_advisor_departments_advisor_id ON advisor_departments (advisor_id);
CREATE UNIQUE INDEX IF NOT EXISTS ix_career_heads_email ON career_heads (email);
CREATE UNIQUE INDEX IF NOT EXISTS ix_career_heads_login_control_user_id
    ON career_heads (login_control_user_id) WHERE login_control_user_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_career_heads_career_id ON career_heads (career_id);

-- Estudiantes, Requisitos 3FN y Bloqueos
CREATE UNIQUE INDEX IF NOT EXISTS ix_students_email ON students (email);
CREATE UNIQUE INDEX IF NOT EXISTS ix_students_control_number ON students (control_number);
CREATE UNIQUE INDEX IF NOT EXISTS students_login_control_user_id_unique
    ON students (login_control_user_id) WHERE login_control_user_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_students_career_id ON students (career_id);
CREATE INDEX IF NOT EXISTS ix_students_advisor_id ON students (advisor_id);
CREATE INDEX IF NOT EXISTS ix_student_req_student_id ON student_requirement_statuses (student_id);
CREATE INDEX IF NOT EXISTS ix_student_req_requirement_id ON student_requirement_statuses (requirement_id);
CREATE INDEX IF NOT EXISTS ix_student_blocks_student_id ON student_blocks (student_id);

-- Empresas y Convenios
CREATE INDEX IF NOT EXISTS ix_companies_rfc ON companies (rfc);
CREATE INDEX IF NOT EXISTS ix_company_agreements_expiration_date ON company_agreements (expiration_date);
CREATE INDEX IF NOT EXISTS ix_company_agreements_process_status ON company_agreements (process_status);
CREATE INDEX IF NOT EXISTS ix_company_agreements_archive_id ON company_agreements (archive_id);
CREATE INDEX IF NOT EXISTS ix_agreement_companies_company_id ON agreement_companies (company_id);
CREATE INDEX IF NOT EXISTS ix_agreement_companies_agreement_id ON agreement_companies (agreement_id);

-- Anteproyectos, Cronograma, Documentos, Evaluaciones y Asesorías
CREATE INDEX IF NOT EXISTS ix_projects_student_id ON projects (student_id);
CREATE UNIQUE INDEX IF NOT EXISTS ux_projects_one_active_per_student ON projects (student_id)
WHERE is_active AND status IN ('draft', 'pending', 'proposed', 'under_review', 'approved', 'in_progress');
CREATE INDEX IF NOT EXISTS ix_projects_advisor_id ON projects (advisor_id);
CREATE INDEX IF NOT EXISTS ix_projects_company_id ON projects (company_id);
CREATE UNIQUE INDEX IF NOT EXISTS ix_project_objectives_project_number ON project_objectives (project_id, number) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_weekly_activities_project_id ON weekly_activities (project_id);
CREATE UNIQUE INDEX IF NOT EXISTS ix_weekly_progress_activity_week ON weekly_progress (activity_id, week) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_documents_project_id ON documents (project_id);
CREATE INDEX IF NOT EXISTS ix_evaluations_project_id ON evaluations (project_id);
CREATE INDEX IF NOT EXISTS ix_advisory_sessions_project_id ON advisory_sessions (project_id);
CREATE INDEX IF NOT EXISTS ix_advisory_sessions_advisor_id ON advisory_sessions (advisor_id);
CREATE INDEX IF NOT EXISTS ix_advisory_sessions_document_id ON advisory_sessions (document_id);

-- Plantillas Oficiales
CREATE INDEX IF NOT EXISTS ix_official_templates_code ON official_templates (code);
CREATE INDEX IF NOT EXISTS ix_official_templates_is_active ON official_templates (is_active);
CREATE INDEX IF NOT EXISTS ix_official_templates_category ON official_templates (category);
CREATE INDEX IF NOT EXISTS ix_official_template_versions_template_id ON official_template_versions (official_template_id);
CREATE INDEX IF NOT EXISTS ix_official_template_versions_version ON official_template_versions (official_template_id, version);

-- Notificaciones
CREATE INDEX IF NOT EXISTS ix_notifications_expires_at ON notifications (expires_at);
CREATE INDEX IF NOT EXISTS ix_notifications_type ON notifications (type);
CREATE INDEX IF NOT EXISTS ix_notifications_target_email ON notifications (target_email);
CREATE INDEX IF NOT EXISTS ix_user_notification_reads_user_email ON user_notification_reads (email);

-- Auditoría
CREATE INDEX IF NOT EXISTS idx_audit_logs_table_time ON audit_logs (table_name, executed_at DESC);
CREATE INDEX IF NOT EXISTS idx_audit_logs_app_user ON audit_logs (app_user_id) WHERE app_user_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS idx_audit_logs_record ON audit_logs (table_name, record_id);

-- ==============================================================================
-- 2. VISTAS DE BÚSQUEDA GLOBAL (10 VISTAS vw_search_*)
-- ==============================================================================

DROP VIEW IF EXISTS vw_search_students CASCADE;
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

DROP VIEW IF EXISTS vw_search_users CASCADE;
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

DROP VIEW IF EXISTS vw_search_advisors CASCADE;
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

DROP VIEW IF EXISTS vw_search_projects CASCADE;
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

DROP VIEW IF EXISTS vw_search_companies CASCADE;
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

-- ==============================================================================
-- 3. FUNCIÓN Y TRIGGERS DE AUDITORÍA ACTIVA (Con redacción de secretos)
-- ==============================================================================

CREATE OR REPLACE FUNCTION fn_audit_trigger()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_old JSONB := NULL;
    v_new JSONB := NULL;
    v_record_id VARCHAR(100) := NULL;
    v_app_user VARCHAR(100) := NULL;
    v_changed TEXT[] := NULL;
BEGIN
    v_app_user := NULLIF(current_setting('app.current_user_id', true), '');

    IF TG_OP = 'INSERT' THEN
        v_new := to_jsonb(NEW);
        v_record_id := COALESCE(v_new->>'id', v_new->>'user_id', v_new->>'control_number', v_new->>'key');
    ELSIF TG_OP = 'UPDATE' THEN
        v_old := to_jsonb(OLD);
        v_new := to_jsonb(NEW);
        v_record_id := COALESCE(v_new->>'id', v_old->>'id', v_new->>'user_id', v_new->>'key');

        -- Evitar registrar updates vacíos sin cambios reales
        IF v_old = v_new THEN
            RETURN NEW;
        END IF;

        SELECT ARRAY_AGG(k)
        INTO v_changed
        FROM (
            SELECT key AS k
            FROM jsonb_each(v_new)
            WHERE v_old -> key IS DISTINCT FROM v_new -> key
        ) diff;
    ELSIF TG_OP = 'DELETE' THEN
        v_old := to_jsonb(OLD);
        v_record_id := COALESCE(v_old->>'id', v_old->>'user_id', v_old->>'control_number', v_old->>'key');
    END IF;

    -- Mantener los nombres de campos modificados, pero nunca sus secretos.
    IF v_old IS NOT NULL THEN
        SELECT COALESCE(jsonb_object_agg(key, CASE WHEN key ~* '(password|passwd|secret|token|credential|api_key)' THEN '"[REDACTADO]"'::jsonb ELSE value END), '{}'::jsonb)
        INTO v_old FROM jsonb_each(v_old);
    END IF;
    IF v_new IS NOT NULL THEN
        SELECT COALESCE(jsonb_object_agg(key, CASE WHEN key ~* '(password|passwd|secret|token|credential|api_key)' THEN '"[REDACTADO]"'::jsonb ELSE value END), '{}'::jsonb)
        INTO v_new FROM jsonb_each(v_new);
    END IF;

    INSERT INTO audit_logs (
        table_name,
        operation,
        record_id,
        db_user,
        app_user_id,
        old_data,
        new_data,
        changed_fields,
        executed_at
    ) VALUES (
        TG_TABLE_NAME,
        TG_OP,
        v_record_id,
        current_user,
        v_app_user,
        v_old,
        v_new,
        v_changed,
        NOW()
    );

    IF TG_OP = 'DELETE' THEN
        RETURN OLD;
    END IF;
    RETURN NEW;
END;
$$;

DO $$
DECLARE
    v_table TEXT;
    v_tables TEXT[] := ARRAY[
        'students',
        'advisors',
        'career_heads',
        'user_roles',
        'user_careers',
        'student_blocks',
        'student_requirement_statuses',
        'projects',
        'documents',
        'evaluations',
        'companies',
        'company_agreements',
        'advisory_sessions',
        'notifications',
        'official_templates',
        'official_template_versions',
        'system_settings'
    ];
    v_trg_name TEXT;
BEGIN
    FOREACH v_table IN ARRAY v_tables LOOP
        IF EXISTS (
            SELECT 1
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_name = v_table
        ) THEN
            v_trg_name := 'trg_audit_' || v_table;
            EXECUTE format('DROP TRIGGER IF EXISTS %I ON public.%I', v_trg_name, v_table);
            EXECUTE format(
                'CREATE TRIGGER %I AFTER INSERT OR UPDATE OR DELETE ON public.%I FOR EACH ROW EXECUTE FUNCTION fn_audit_trigger()',
                v_trg_name,
                v_table
            );
        END IF;
    END LOOP;
END;
$$;

COMMIT;
