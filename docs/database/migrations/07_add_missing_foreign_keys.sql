-- ==============================================================================
-- Migración 07: Llaves Foráneas Faltantes (Integridad Referencial Completa)
-- Segura para despliegue en caliente (idempotente, verifica existencia previa)
-- Nota: audit_logs y system_settings permanecen sin FK por diseño arquitectónico.
-- ==============================================================================

DO $$
BEGIN
    -- 1. students.career_id -> careers(id)
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'careers')
       AND EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'students')
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_students_careers') THEN
        -- Solo validar si no hay career_id huérfanos
        IF NOT EXISTS (SELECT 1 FROM students s LEFT JOIN careers c ON s.career_id = c.id WHERE c.id IS NULL) THEN
            ALTER TABLE students
                ADD CONSTRAINT fk_students_careers
                FOREIGN KEY (career_id) REFERENCES careers(id) ON DELETE RESTRICT;
        END IF;
    END IF;

    -- 2. career_heads.career_id -> careers(id)
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'careers')
       AND EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'career_heads')
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_career_heads_careers') THEN
        IF NOT EXISTS (SELECT 1 FROM career_heads ch LEFT JOIN careers c ON ch.career_id = c.id WHERE c.id IS NULL) THEN
            ALTER TABLE career_heads
                ADD CONSTRAINT fk_career_heads_careers
                FOREIGN KEY (career_id) REFERENCES careers(id) ON DELETE RESTRICT;
        END IF;
    END IF;

    -- 3. official_templates.created_by -> users(id)
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'official_templates' AND column_name = 'created_by')
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_official_templates_created_by') THEN
        ALTER TABLE official_templates
            ADD CONSTRAINT fk_official_templates_created_by
            FOREIGN KEY (created_by) REFERENCES users(id) ON DELETE SET NULL NOT VALID;
        ALTER TABLE official_templates VALIDATE CONSTRAINT fk_official_templates_created_by;
    END IF;

    -- 4. official_template_versions.uploaded_by -> users(id)
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'official_template_versions' AND column_name = 'uploaded_by')
       AND NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_official_template_versions_uploaded_by') THEN
        ALTER TABLE official_template_versions
            ADD CONSTRAINT fk_official_template_versions_uploaded_by
            FOREIGN KEY (uploaded_by) REFERENCES users(id) ON DELETE SET NULL NOT VALID;
        ALTER TABLE official_template_versions VALIDATE CONSTRAINT fk_official_template_versions_uploaded_by;
    END IF;
END;
$$;
