# Propuesta Arquitectónica: Identidad Federada, Padrón de Alumnos y Validación de Requisitos Interdepartamental

**Proyecto:** TecNM Campus Monclova — Sistema de Residencias Profesionales (`TecNM_Residencias`)  
**Estado:** Aprobada e implementada (identidad federada sin tabla `users`, requisitos normalizados en 3FN y cliente B2B servidor-a-servidor)

---

## 1. Contexto y Problema

1. **`TecNM_LoginControl` solo gestiona identidad básica:** devuelve UUID (`id`), nombre completo y correo institucional (`googleEmail` / `microsoftEmail`), **sin roles ni tipos de usuario de negocio** para Residencias.
2. **Residencias no debería duplicar una tabla de "cuentas de usuario":** los roles internos (`admin`, `coordinator`, `career_head`, `vinculacion`, `advisor`, `student`), las carreras y los trámites pertenecen exclusivamente a Residencias.
3. **Requisitos académicos previos al trámite:** para iniciar Residencias, el estudiante debe cumplir requisitos que pertenecen a otros departamentos/módulos del ecosistema TecNM:
   - **Servicio Social** (liberado)
   - **Actividades Complementarias / Créditos** (cumplidas)
   - **Sin materias en curso especial** (`NO_SPECIAL_COURSES`)
   - **Semestre / porcentaje de créditos requerido** (`REQUIRED_SEMESTER`)
4. **Limpieza de datos personales innecesarios:** campos como `curp`, `gender` y `phone` de alumnos/asesores no se usan en ningún flujo de negocio ni reporte de Residencias.

---

## 2. Propuesta de Modelo Desacoplado

### 2.1 Eliminación de `users` y uso de identidad federada
- **Eliminar la tabla `users`** como tabla de cuentas/perfiles duplicados.
- Gestionar roles y asignaciones de Residencias mediante `login_control_user_id` (UUID emitido por `TecNM_LoginControl`) y `email` institucional (para poder pre-asignar roles/jefaturas antes del primer inicio de sesión y vincular el UUID al primer login).
- **Identificación por matrícula (`control_number`) / clave de empleado (`employee_code`):** en Residencias, los expedientes y listados usan la matrícula/clave institucional como identificador principal, consultando el nombre al iniciar sesión (`POST /api/modules/exchange`) o mediante un futuro endpoint B2B si el ecosistema lo provee.
  - *Nota técnica sobre `TecNM_LoginControl` (`7f862e4`):* actualmente `LoginControl` **no** almacena `control_number` ni expone un endpoint servidor-a-servidor para consultar nombres de otros usuarios por matrícula o UUID; solo devuelve `{ id, firstNames, paternalLastName, maternalLastName, googleEmail, microsoftEmail }` al momento del `exchange` del usuario que inicia sesión. Para consultar nombres de terceros bajo demanda, se requeriría acordar un endpoint B2B protegido en `LoginControl` o en Control Escolar.

### 2.2 Padrón operativo de alumnos y validación híbrida de requisitos (Hoy Excel / Mañana API B2B)
Para no bloquear la operación mientras existen los módulos externos de Servicio Social y Créditos, manteniendo la seguridad del punto 2:

1. **Modelo normalizado en 3FN:**
   - `eligibility_requirements`: catálogo de requisitos (`SOCIAL_SERVICE`, `COMPLEMENTARY_ACTIVITIES`, `NO_SPECIAL_COURSES`, `REQUIRED_SEMESTER`).
   - `student_requirement_statuses`: estado por alumno (`student_id`, `requirement_id`, `is_met`, `source`, `verified_at`, `verified_by`).
   - El campo **`source`** distingue el origen del dato: `'manual' | 'excel' | 'external_api'`.
2. **Fase actual (sin módulos externos activos):**
   - El coordinador/jefe de carrera carga o actualiza el padrón y cumplimiento mediante importación Excel o captura manual (`source = 'excel' | 'manual'`).
3. **Fase futura (interoperabilidad segura Backend-to-Backend):**
   - Al existir los módulos de **Servicio Social**, **Créditos/Complementarias** o **Control Escolar**, el backend de Residencias consulta sus endpoints **únicamente servidor-a-servidor** usando `Authorization: Bearer <API_KEY>` y enviando `control_number`, nunca desde el navegador del alumno ni con endpoints públicos abiertos. El resultado actualiza `student_requirement_statuses` con `source = 'external_api'`.

---

## 3. Objeciones Técnicas y Riesgos a Resolver

| Tema | Riesgo / Objeción | Mitigación Propuesta |
| :--- | :--- | :--- |
| **Nombre en listas y PDFs antes del primer login** | Si se elimina por completo el nombre en `students`/`advisors`, al cargar un Excel o asignar un asesor que aún no ha entrado a `LoginControl`, las tablas y cartas de presentación mostrarían solo un número de control/clave. | Conservar nombre operativo mínimo (`first_name`, `last_name_1`, `last_name_2` / `full_name`) en `students` y `advisors`, **sincronizándolo automáticamente** al iniciar sesión en `LoginControl`. |
| **Permisos al consultar otros módulos** | Si un alumno consulta Residencias y Residencias consulta a Servicio Social usando la sesión del navegador, un usuario podría intentar manipular la petición; por otro lado, dejar un endpoint público expondría datos del alumno. | Usar **comunicación servidor-a-servidor (Backend-to-Backend)** con **API Key / secreto de servicio** (mismo esquema `Authorization: Bearer` de `LoginControl`), enviando solo `control_number` y recibiendo únicamente `{ met: boolean, updatedAt }`. |
| **Disponibilidad si cae otro módulo** | Si el módulo de Servicio Social está caído cuando el alumno intenta iniciar Residencias, una consulta síncrona obligatoria bloquearía el portal. | Guardar el último resultado verificado en `student_requirement_statuses` (`verified_at`) y permitir respaldo manual/Excel por contingencia con auditoría. |
| **Pre-registro de alumnos vs auto-alta** | Si un alumno nuevo entra con su correo institucional `@itsmva.edu.mx` desde `LoginControl` pero no está en el padrón de Residencias, ¿puede entrar o solo ver aviso? | Permitir acceso autenticado en modo solo lectura ("Expediente pendiente de habilitación por Coordinación") sin permitir crear proyecto hasta estar habilitado. |

---

## 4. Preguntas Concretas para Aprobación / Acuerdo

1. **Padrón inicial de alumnos:** ¿Se aprueba que Residencias mantenga su propia carga inicial por Excel/manual mientras los demás módulos (Servicio Social, Créditos) están en desarrollo, dejando lista la tabla `student_requirement_statuses` con `source = 'external_api'`?
2. **Contrato entre módulos (permisos):** ¿Qué mecanismo oficial usaremos para que Residencias consulte a Servicio Social / Créditos / Control Escolar?
   - ¿API Key por módulo (`Authorization: Bearer <token>`) servidor-a-servidor?
   - ¿O un token de servicio emitido por un gateway/LoginControl?
3. **Llave lógica institucional:** ¿Confirmamos `control_number` (número de control) como identificador único estándar para consultar alumnos entre todos los módulos del campus, y `employee_code` (clave de empleado) para docentes/asesores?
4. **Fuente de verdad y contingencia:** Cuando los módulos externos estén en línea, ¿Residencias debe consultar en cada apertura de trámite o sincronizar periódicamente? En caso de caída del módulo externo, ¿el coordinador podrá autorizar manualmente dejando registro en `audit_logs`?
5. **Política para alumnos no cargados en el padrón:** Si un estudiante válido en `LoginControl` aún no aparece en la carga de Residencias, ¿se le muestra pantalla informativa de "no habilitado" o se crea un pre-expediente pendiente de validación?
