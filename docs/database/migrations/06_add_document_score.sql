-- Agrega la columna de calificación numérica (0 - 100) a los documentos evaluables (formatos y avances)
ALTER TABLE documents
    ADD COLUMN IF NOT EXISTS score numeric(5,2) NULL;
