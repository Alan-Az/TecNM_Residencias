-- ==============================================================================
-- Migración 06: Auditoría Activa (Triggers) e Identidad Federada (LoginControl)
-- Segura para despliegue en caliente (idempotente y aditiva, sin pérdida de datos)
-- Requerimientos: Tópicos de Base de Datos (IFF-1026) - Proyecto Integrador VII
-- ==============================================================================

-- 1. Tabla de bitácora activa de auditoría
CREATE TABLE IF NOT EXISTS audit_logs (
    id BIGSERIAL PRIMARY KEY,
    table_name VARCHAR(100) NOT NULL,
    operation VARCHAR(10) NOT NULL CHECK (operation IN ('INSERT', 'UPDATE', 'DELETE')),
    record_id VARCHAR(100),
    db_user VARCHAR(100) NOT NULL DEFAULT current_user,
    app_user_id VARCHAR(100),
    old_data JSONB,
    new_data JSONB,
    changed_fields TEXT[],
    executed_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_audit_logs_table_time
    ON audit_logs (table_name, executed_at DESC);

CREATE INDEX IF NOT EXISTS idx_audit_logs_app_user
    ON audit_logs (app_user_id)
    WHERE app_user_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_audit_logs_record
    ON audit_logs (table_name, record_id);

-- 2. Función de trigger genérica para auditoría de entidades críticas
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
        v_record_id := COALESCE(v_new->>'id', v_new->>'user_id', v_new->>'control_number');
    ELSIF TG_OP = 'UPDATE' THEN
        v_old := to_jsonb(OLD);
        v_new := to_jsonb(NEW);
        v_record_id := COALESCE(v_new->>'id', v_old->>'id', v_new->>'user_id');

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
        v_record_id := COALESCE(v_old->>'id', v_old->>'user_id', v_old->>'control_number');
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

-- 3. Vincular triggers de auditoría de forma idempotente en tablas críticas existentes
DO $$
DECLARE
    v_table TEXT;
    v_tables TEXT[] := ARRAY[
        'users',
        'students',
        'projects',
        'documents',
        'evaluations',
        'companies',
        'company_agreements',
        'advisory_sessions',
        'notifications',
        'official_templates'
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

-- 4. Llaves foráneas lógicas / Identificadores institucionales para desacoplamiento con TecNM_LoginControl
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.tables
        WHERE table_schema = 'public' AND table_name = 'users'
    ) THEN
        ALTER TABLE users ADD COLUMN IF NOT EXISTS sso_subject_id VARCHAR(128);
        ALTER TABLE users ADD COLUMN IF NOT EXISTS institutional_identifier VARCHAR(50);
        ALTER TABLE users ADD COLUMN IF NOT EXISTS auth_provider VARCHAR(30) NOT NULL DEFAULT 'local';

        -- Permitir usuarios federados sin contraseña local sin afectar registros actuales
        IF EXISTS (
            SELECT 1 FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'users'
              AND column_name = 'password_hash'
              AND is_nullable = 'NO'
        ) THEN
            ALTER TABLE users ALTER COLUMN password_hash DROP NOT NULL;
        END IF;
    END IF;
END;
$$;

CREATE UNIQUE INDEX IF NOT EXISTS idx_users_sso_subject_id
    ON users (sso_subject_id)
    WHERE sso_subject_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_users_institutional_identifier
    ON users (institutional_identifier)
    WHERE institutional_identifier IS NOT NULL;
