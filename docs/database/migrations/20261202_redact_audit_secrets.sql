-- Evita copiar secretos a nuevas entradas de auditoría; no modifica el historial.
BEGIN;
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
COMMIT;
