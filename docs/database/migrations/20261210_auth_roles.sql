BEGIN;
LOCK TABLE roles, user_roles IN SHARE ROW EXCLUSIVE MODE;

-- Keep each assignment, profile and permission intact until a human resolves conflicting records.
DO $$
BEGIN
    IF (SELECT count(*) FROM roles WHERE replace(lower(trim(code)), '_', '') IN ('jefecarrera', 'careerhead')) > 1 THEN
        RAISE EXCEPTION 'Multiple career-head role definitions require review before migration';
    END IF;
    IF EXISTS (
        SELECT 1 FROM user_roles u JOIN roles r ON r.id = u.role_id
        WHERE u.is_active GROUP BY lower(trim(u.email))
        HAVING bool_or(replace(lower(trim(r.code)), '_', '') IN ('jefecarrera', 'careerhead'))
           AND (count(*) > 1 OR bool_or(u.is_admin))
    ) OR EXISTS (
        SELECT 1 FROM user_roles u JOIN roles r ON r.id = u.role_id
        WHERE u.is_active AND u.login_control_user_id IS NOT NULL GROUP BY u.login_control_user_id
        HAVING bool_or(replace(lower(trim(r.code)), '_', '') IN ('jefecarrera', 'careerhead'))
           AND (count(*) > 1 OR bool_or(u.is_admin))
    ) THEN
        RAISE EXCEPTION 'Conflicting active career-head assignments require administrative review before migration';
    END IF;
END;
$$;

UPDATE roles SET code = 'jefecarrera'
WHERE replace(lower(trim(code)), '_', '') IN ('jefecarrera', 'careerhead') AND code <> 'jefecarrera';

-- Keep the canonical code stable so the constraint below always denotes the same role.
ALTER TABLE roles DROP CONSTRAINT IF EXISTS ck_roles_canonical_career_head;
ALTER TABLE roles ADD CONSTRAINT ck_roles_canonical_career_head CHECK (
    replace(lower(trim(code)), '_', '') NOT IN ('jefecarrera', 'careerhead') OR code = 'jefecarrera'
);

CREATE EXTENSION IF NOT EXISTS btree_gist;
ALTER TABLE user_roles ADD COLUMN IF NOT EXISTS is_career_head boolean NOT NULL DEFAULT false;
CREATE OR REPLACE FUNCTION set_career_head_assignment() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    SELECT r.code = 'jefecarrera' INTO STRICT NEW.is_career_head FROM roles r WHERE r.id = NEW.role_id FOR SHARE;
    RETURN NEW;
END;
$$;
DROP TRIGGER IF EXISTS tr_set_career_head_assignment ON user_roles;
CREATE TRIGGER tr_set_career_head_assignment BEFORE INSERT OR UPDATE OF role_id, is_career_head ON user_roles
    FOR EACH ROW EXECUTE FUNCTION set_career_head_assignment();
UPDATE user_roles u SET is_career_head = (r.code = 'jefecarrera')
    FROM roles r WHERE r.id = u.role_id AND u.is_career_head IS DISTINCT FROM (r.code = 'jefecarrera');

CREATE OR REPLACE FUNCTION prevent_career_head_code_change() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.code IS DISTINCT FROM NEW.code AND (OLD.code = 'jefecarrera' OR NEW.code = 'jefecarrera') THEN
        RAISE EXCEPTION 'The career-head role code is reserved' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
END;
$$;
DROP TRIGGER IF EXISTS tr_career_head_code_change ON roles;
CREATE TRIGGER tr_career_head_code_change BEFORE UPDATE OF code ON roles FOR EACH ROW
    EXECUTE FUNCTION prevent_career_head_code_change();

ALTER TABLE user_roles DROP CONSTRAINT IF EXISTS ck_career_head_admin;
ALTER TABLE user_roles ADD CONSTRAINT ck_career_head_admin CHECK (NOT (is_active AND is_career_head AND is_admin));
-- The exclusion spans different role kinds; unrelated active role combinations are still supported.
ALTER TABLE user_roles DROP CONSTRAINT IF EXISTS ex_career_head_email;
ALTER TABLE user_roles ADD CONSTRAINT ex_career_head_email EXCLUDE USING gist
    (lower(trim(email)) WITH =, is_career_head WITH <>) WHERE (is_active) DEFERRABLE INITIALLY DEFERRED;
ALTER TABLE user_roles DROP CONSTRAINT IF EXISTS ex_career_head_central_id;
ALTER TABLE user_roles ADD CONSTRAINT ex_career_head_central_id EXCLUDE USING gist
    (login_control_user_id WITH =, is_career_head WITH <>) WHERE (is_active AND login_control_user_id IS NOT NULL)
    DEFERRABLE INITIALLY DEFERRED;
CREATE UNIQUE INDEX IF NOT EXISTS ux_career_head_email ON user_roles (lower(trim(email))) WHERE is_active AND is_career_head;
CREATE UNIQUE INDEX IF NOT EXISTS ux_career_head_central_id ON user_roles (login_control_user_id)
    WHERE is_active AND is_career_head AND login_control_user_id IS NOT NULL;
COMMIT;
