-- Alinear empresas existentes con CompanyConfiguration y el esquema inicial.
-- Aditiva e idempotente; conserva todas las filas y valores existentes.
ALTER TABLE companies ADD COLUMN IF NOT EXISTS company_size VARCHAR(50) NULL;
