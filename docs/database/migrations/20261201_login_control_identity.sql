-- Migración aditiva. Aplicar explícitamente después de respaldar y probar en una copia.
BEGIN;

ALTER TABLE students ADD COLUMN IF NOT EXISTS login_control_user_id uuid;
ALTER TABLE students ADD COLUMN IF NOT EXISTS has_required_semester boolean NOT NULL DEFAULT false;

CREATE UNIQUE INDEX IF NOT EXISTS students_login_control_user_id_unique
    ON students (login_control_user_id) WHERE login_control_user_id IS NOT NULL;

COMMIT;
