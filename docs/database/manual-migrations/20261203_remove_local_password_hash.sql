-- Aplicar tras respaldar y coordinar el despliegue del backend sin credenciales locales.
-- Esta operación elimina los hashes heredados; no modifica la base de LoginControl.
BEGIN;
ALTER TABLE public.users DROP COLUMN IF EXISTS password_hash;
COMMIT;
