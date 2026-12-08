-- Normalización 1 usuario = 1 rol (1 rol -> N usuarios)
-- Elimina posibles duplicados por correo (conservando admin/activo/primero) y fuerza unicidad por email.

WITH ranked AS (
    SELECT id,
           ROW_NUMBER() OVER (
               PARTITION BY lower(email)
               ORDER BY is_admin DESC, is_active DESC, id ASC
           ) AS rn
    FROM user_roles
)
DELETE FROM user_roles
WHERE id IN (SELECT id FROM ranked WHERE rn > 1);

ALTER TABLE user_roles DROP CONSTRAINT IF EXISTS uq_user_roles_email_role;
DROP INDEX IF EXISTS ix_user_roles_email;

CREATE UNIQUE INDEX IF NOT EXISTS ux_user_roles_email_lower ON user_roles (lower(email));
