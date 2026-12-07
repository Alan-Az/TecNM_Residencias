# Diccionario de Tablas, Relaciones y Justificación de Diseño (`postgre_recidencias`)

**Fuente verificada:** [`docs/database/01_schema_and_essential_seeds.sql`](01_schema_and_essential_seeds.sql) y [`docs/database/02_views_and_triggers.sql`](02_views_and_triggers.sql)  
**Total:** 30 tablas base, 26 llaves foráneas (`FOREIGN KEY`), 10 vistas `vw_search_*` y 17 tablas auditadas con `trg_audit_*`.

---

## 1. Resumen por tipo de acoplamiento

| Clasificación | Tablas | Motivo principal |
| --- | --- | --- |
| **Sin llaves foráneas ("sueltas")** | `system_settings`, `audit_logs` | Configuración global del portal y bitácora inmutable transversal que debe sobrevivir a borrados. |
| **Identidad federada (sin FK a `users`)** | `user_roles`, `user_careers`, `user_notification_reads`, `advisors`, `career_heads`, `students` | La tabla `users` fue eliminada; la identidad central vive en `TecNM_LoginControl` (`email` / `login_control_user_id`). |
| **Catálogos maestros / pivotes RBAC** | `careers`, `roles`, `modules`, `permissions`, `role_permissions`, `eligibility_requirements` | Control de acceso granular y catálogos académicos/requisitos 3FN. |
| **Núcleo de negocio (1:N / N:M)** | `advisor_departments`, `student_requirement_statuses`, `student_blocks`, `companies`, `company_agreements`, `agreement_companies`, `projects`, `project_objectives`, `weekly_activities`, `weekly_progress`, `documents`, `evaluations`, `advisory_sessions`, `official_templates`, `official_template_versions`, `notifications` | Modelan el proceso de Residencias Profesionales manteniendo 1FN–3FN y trazabilidad histórica. |

---

## 2. Tablas sin relaciones (sueltas) — Por qué no tienen FK

1. **`system_settings`**
   - **Propósito:** Almacena parámetros globales clave-valor (`setting_key`, `setting_value`), como configuración SMTP y opciones operativas del sistema.
   - **Por qué está suelta:** Es configuración de infraestructura/aplicación a nivel de todo el sistema, no pertenece a un alumno, carrera o proyecto.

2. **`audit_logs`**
   - **Propósito:** Registra cada `INSERT`, `UPDATE` y `DELETE` sobre 17 tablas críticas mediante la función `fn_audit_trigger()` (con redacción automática de secretos).
   - **Por qué está suelta:** Una bitácora de auditoría **nunca debe tener llaves foráneas** hacia las tablas auditadas; de lo contrario, eliminar un registro operativo fallaría por integridad referencial o borraría en cascada su propia evidencia histórica (`actor_email`, `table_name`, `action`, `created_at`).

---

## 3. Identidad federada y control de acceso (RBAC)

> [!NOTE]
> Al eliminar la tabla `users`, ninguna tabla tiene FK hacia una tabla local de usuarios. Las tablas de identidad se vinculan por `email` (y `login_control_user_id` cuando el usuario inicia sesión vía `LoginControl`).

3. **`roles`**
   - **Relaciones:** Referenciada por `role_permissions` y `user_roles`.
   - **Función:** Catálogo de los 8 roles del sistema (`admin`, `coordinator`, `career_head`, `advisor`, `academic`, `vinculacion`, `director`, `student`).

4. **`modules`**
   - **Relaciones:** Referenciada por `permissions`.
   - **Función:** Catálogo de los 9 módulos funcionales de la plataforma.

5. **`permissions`**
   - **Relaciones:** `module_id -> modules(id)` (`ON DELETE CASCADE`); referenciada por `role_permissions`.
   - **Por qué solo apunta a `modules`:** Cada permiso pertenece únicamente a un módulo funcional; la asignación hacia roles se resuelve en la tabla pivote `role_permissions`.

6. **`role_permissions`**
   - **Relaciones:** `role_id -> roles(id)` y `permission_id -> permissions(id)` (ambas `ON DELETE CASCADE`).
   - **Función:** Tabla pivote N:M que define qué permisos tiene cada rol.

7. **`user_roles`**
   - **Relaciones:** `role_id -> roles(id)` (`ON DELETE CASCADE`). **Sin FK de usuario.**
   - **Por qué solo apunta a `roles`:** Asigna roles administrativos/staff a un `email` (y opcionalmente `login_control_user_id`). Como el usuario maestro reside en `LoginControl`, solo existe FK hacia el catálogo local `roles`.

8. **`user_careers`**
   - **Relaciones:** `career_id -> careers(id)` (`ON DELETE CASCADE`). **Sin FK de usuario.**
   - **Por qué solo apunta a `careers`:** Define el alcance de carreras que puede gestionar un coordinador (`email -> career_id`), sin depender de una tabla `users` local.

---

## 4. Estructura académica, asesores y alumnos

9. **`careers`**
   - **Relaciones:** Referenciada por `user_careers`, `career_heads`, `students` y `notifications`.
   - **Función:** Catálogo de las 7 carreras de TecNM Campus Monclova.

10. **`advisors`**
    - **Relaciones:** Referenciada por `advisor_departments`, `students`, `projects` y `advisory_sessions`.
    - **Función:** Perfil operativo de docentes/asesores internos (`email`, `login_control_user_id`, `employee_code`).

11. **`advisor_departments`**
    - **Relaciones:** `advisor_id -> advisors(id)` (`ON DELETE CASCADE`).
    - **Por qué solo se relaciona con `advisors`:** Evita guardar múltiples departamentos en un campo de texto separado por comas en `advisors` (cumple 1FN). No necesita relación con `projects` ni `students` porque es un atributo multivaluado del asesor.

12. **`career_heads`**
    - **Relaciones:** `career_id -> careers(id)` (`ON DELETE RESTRICT`).
    - **Por qué solo apunta a `careers`:** Cada jefe de carrera administra una carrera específica (`email`, `login_control_user_id`, `employee_code`). `RESTRICT` evita borrar una carrera que aún tenga jefe asignado.

13. **`students`**
    - **Relaciones:** `career_id -> careers(id)` (`ON DELETE RESTRICT`) y `advisor_id -> advisors(id)` (`ON DELETE SET NULL`); referenciada por `student_requirement_statuses`, `student_blocks` y `projects`.
    - **Nota:** `advisor_id` es anulable porque un alumno se registra antes de tener asesor asignado.

14. **`eligibility_requirements`**
    - **Relaciones:** Referenciada por `student_requirement_statuses`.
    - **Función:** Catálogo 3FN de los 4 requisitos de elegibilidad (`ACTIVIDADES_COMPLEMENTARIAS`, `SERVICIO_SOCIAL`, `REQUISITOS_ESPECIALES`, `SEMESTRE_REQUERIDO`).

15. **`student_requirement_statuses`**
    - **Relaciones:** `student_id -> students(id)` y `requirement_id -> eligibility_requirements(id)` (ambas `ON DELETE CASCADE`).
    - **Por qué está separada de `students`:** Normalización 3FN. Permite registrar por cada requisito si se cumplió (`is_met`), cuándo y desde qué origen (`source`: `manual`, `excel` o `external_api` B2B), sin agregar columnas repetitivas en `students`.

16. **`student_blocks`**
    - **Relaciones:** `student_id -> students(id)` (`ON DELETE CASCADE`).
    - **Por qué solo se relaciona con `students`:** Un bloqueo administrativo impide al alumno acceder o iniciar trámites de residencia independientemente de si ya tiene proyecto o no.

---

## 5. Empresas y convenios

17. **`companies`**
    - **Relaciones:** Referenciada por `projects` y `agreement_companies`.
    - **Función:** Catálogo de empresas receptoras (`rfc`, `business_name`, etc.).

18. **`company_agreements`**
    - **Relaciones:** Referenciada por `agreement_companies`.
    - **Función:** Convenios institucionales (`agreement_code`, `process_status`, `pit_code`, `cia_type`).

19. **`agreement_companies`**
    - **Relaciones:** `agreement_id -> company_agreements(id)` y `company_id -> companies(id)` (ambas `ON DELETE CASCADE`).
    - **Por qué existe esta tabla pivote:** Un convenio marco puede cubrir varias empresas (o sucursales/razones sociales) y una empresa puede estar amparada por distintos convenios a lo largo del tiempo (N:M).

---

## 6. Núcleo de Residencias: proyectos, seguimiento, documentos y evaluaciones

20. **`projects`**
    - **Relaciones:** `student_id -> students(id)` (`CASCADE`), `advisor_id -> advisors(id)` (`NO ACTION`), `company_id -> companies(id)` (`RESTRICT`). Referenciada por `project_objectives`, `weekly_activities`, `documents`, `evaluations` y `advisory_sessions`.
    - **Función:** Entidad central del expediente de residencia profesional.

21. **`project_objectives`**
    - **Relaciones:** `project_id -> projects(id)` (`ON DELETE CASCADE`).
    - **Por qué solo apunta a `projects`:** Los objetivos específicos pertenecen exclusivamente al anteproyecto/proyecto; un alumno no tiene objetivos sin proyecto.

22. **`weekly_activities`**
    - **Relaciones:** `project_id -> projects(id)` (`ON DELETE CASCADE`); referenciada por `weekly_progress`.
    - **Por qué solo apunta a `projects`:** Representa el cronograma planificado (`start_week`, `estimated_weeks`, `estimated_days`) del proyecto.

23. **`weekly_progress`**
    - **Relaciones:** `activity_id -> weekly_activities(id)` (`ON DELETE CASCADE`).
    - **Por qué solo apunta a `weekly_activities` y no a `projects`:** Cada avance semanal (`review_status`, `review_notes`, `reviewed_at`, `reviewed_by`) corresponde a una actividad específica del cronograma; su relación con `projects` es transitiva vía `weekly_activities` (evita redundancia 3FN).

24. **`documents`**
    - **Relaciones:** `project_id -> projects(id)` (`ON DELETE CASCADE`); referenciada opcionalmente por `advisory_sessions`.
    - **Por qué apunta a `projects`:** Los entregables oficiales (solicitud, carta de aceptación, reportes, formatos) están ligados al proyecto activo.

25. **`evaluations`**
    - **Relaciones:** `project_id -> projects(id)` (`ON DELETE CASCADE`).
    - **Por qué solo apunta a `projects`:** Las calificaciones y comentarios evalúan el desempeño del proyecto (el asesor y alumno ya están identificados en `projects`).

26. **`advisory_sessions`**
    - **Relaciones:** `project_id -> projects(id)` (`CASCADE`), `advisor_id -> advisors(id)` (`NO ACTION`), `document_id -> documents(id)` (`SET NULL`).
    - **Por qué tiene esas 3 FK:** Registra quién impartió la asesoría (`advisor_id`), sobre qué proyecto (`project_id`) y, opcionalmente, qué documento respalda la sesión (`document_id`, anulable si la asesoría aún no adjunta evidencia o si el documento se reemplaza).

---

## 7. Plantillas oficiales y notificaciones

27. **`official_templates`**
    - **Relaciones:** Referenciada por `official_template_versions`.
    - **Por qué no se relaciona con `projects` ni `documents`:** Son formatos institucionales maestros (plantillas base descargables). Si una plantilla cambia en el semestre siguiente, no debe alterar los documentos históricos ya entregados por proyectos pasados.

28. **`official_template_versions`**
    - **Relaciones:** `official_template_id -> official_templates(id)` (`ON DELETE CASCADE`).
    - **Por qué solo apunta a `official_templates`:** Mantiene el historial de versiones de cada formato oficial sin duplicar metadatos en `official_templates`.

29. **`notifications`**
    - **Relaciones:** `career_id -> careers(id)` (`ON DELETE SET NULL`); referenciada por `user_notification_reads`.
    - **Por qué `career_id` es anulable:** Permite avisos globales para todo el campus (`career_id IS NULL`) o segmentados por carrera (`career_id IS NOT NULL`). Si se elimina una carrera, el aviso histórico no se pierde (`SET NULL`).

30. **`user_notification_reads`**
    - **Relaciones:** `notification_id -> notifications(id)` (`ON DELETE CASCADE`). **Sin FK de usuario.**
    - **Por qué solo apunta a `notifications`:** Registra qué `email` marcó como leída cada notificación; como la tabla `users` no existe localmente, el usuario se identifica por `email`.
