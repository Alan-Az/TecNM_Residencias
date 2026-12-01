# Evaluación de normalización y particionamiento

## Alcance y conclusión

Revisión estática de `01_schema_and_essential_seeds.sql`, migraciones `03`, `04`, `06`, `07` y `20261201_login_control_identity.sql`, además de configuraciones y servicios del backend. Las migraciones y los cambios automáticos de arranque pueden producir diferencias; **no se inspeccionó la base real**. El esquema contiene separaciones y restricciones útiles, pero todavía no se puede certificar tercera forma normal (3FN) para todo el modelo: faltan dependencias de negocio acordadas, revisión de duplicados y verificación de restricciones realmente aplicadas. El diagrama y la documentación de arquitectura no sustituyen esta comprobación.

3FN requiere, para cada dependencia funcional no trivial `X → A`, que `X` sea superclave o que `A` forme parte de alguna clave candidata. Una clave artificial `id` por sí sola no demuestra 3FN: también se deben identificar claves y dependencias de negocio. Las dependencias de abajo que proceden de `PRIMARY KEY` y `UNIQUE` están respaldadas por las restricciones declaradas; las semánticas son hipótesis por confirmar. Las restricciones únicas con valores nulos no garantizan que haya un único valor nulo en PostgreSQL por defecto.

## Evidencia por entidad

| Tabla / evidencia declarada | Dependencias y evaluación | Pendiente o anomalía posible |
| --- | --- | --- |
| `roles`, `permissions`, `modules`: `id` PK, `code` o `slug` únicos | En cada catálogo, el identificador y la clave única determinan sus atributos. `permissions.module_id` referencia `modules`: el nombre del módulo se consulta por relación, no se duplica en permisos. | Confirmar que los códigos elegidos corresponden a claves de negocio permanentes y las restricciones existen en la instancia. |
| `role_permissions`: único `(role_id, permission_id)` y ambas FK; `user_roles`: único `(user_id, role_id)` | La pareja identifica cada asignación; separa las relaciones muchos a muchos. | Revisar atributos adicionales y semántica histórica del borrado lógico; no eliminar restricciones sin estudiar dependencias. |
| `students`: `id` PK, `user_id` y `control_number` únicos; FK a `users` | `user_id → perfil estudiantil` y `control_number → perfil` por unicidad. El identificador central nullable tiene índice único en la migración correspondiente. | `users` y `students` contienen nombre, teléfono, matrícula y carrera. Si representan el mismo dato vigente, dos tablas pueden discrepar; si tienen significado histórico o distinto, documentarlo. Se requiere una fuente de verdad y un plan de conciliación antes de quitar columnas. |
| `users.role`, `users.is_admin`, `user_roles` | Representaciones distintas de roles y privilegios coexisten en el modelo. | Si ambas representan autorización efectiva pueden contradecirse; definir jerarquía y migrar consumidores antes de retirar cualquiera. El esquema por sí solo no prueba que la discrepancia ocurra. |
| `users.sso_subject_id` y `students.login_control_user_id` | Ambos representan identificadores asociados al sistema central y son únicos donde se crean sus índices. | Determinar si son el mismo identificador y cómo se mantienen coherentes para estudiantes. Son referencias lógicas entre bases, no FK física; una clave lógica no garantiza la existencia del usuario central. |
| `projects` y `project_objectives`: FK y único `(project_id, objective_number)` | La pareja de proyecto y número determina el objetivo correspondiente; se evita repetir una lista de objetivos como columnas del proyecto. | Confirmar si el número es permanente y si una actualización lógica debe permitir reutilización; analizar restricciones de cada versión del esquema. |
| `weekly_progress`: FK a actividad y único `(activity_id, week_number)` | La pareja determina un avance por semana de actividad. | Confirmar regla de negocio y comportamiento histórico; el índice único impide dos versiones simultáneas de la misma semana. |
| `agreement_companies`: PK `(agreement_id, company_id)` y dos FK | La pareja determina el ámbito de la relación y evita duplicar una relación N:M. | Validar si se permiten varios periodos o ámbitos para la misma pareja; el diseño actual no permite más de una fila por pareja. |
| `official_template_versions`: índice sobre `(official_template_id, version_number)` | Los archivos distinguen plantilla y versión. | En el SQL revisado ese índice se declara `CREATE INDEX`, **no** `CREATE UNIQUE INDEX`; por sí solo no impide números de versión duplicados. Verificar EF y esquema efectivo antes de proponer unicidad y conciliar datos. |
| `audit_logs`: `old_data`, `new_data` JSONB y `changed_fields` arreglo | Registro de eventos y capturas variables; no son tablas transaccionales normalizadas de cada atributo. | Es una decisión de trazabilidad, no prueba de 3FN del dominio. Puede contener datos personales; revisar permisos, retención, redacción y copias históricas. |

Las tablas anteriores no constituyen un análisis exhaustivo de todas las dependencias funcionales. `database-architecture-and-rationale.md` contiene afirmaciones anteriores de cumplimiento y rendimiento que deben interpretarse junto con esta evaluación y validarse con mediciones.

## Consultas de diagnóstico de solo lectura

Ejecutar únicamente en una copia o con acceso de lectura autorizado; devuelven conteos agregados, sin revelar identidades. No actualizan datos. Requieren que las columnas mencionadas existan en la versión instalada.

```sql
-- Perfiles con matrícula distinta, ignorando usuarios sin matrícula local.
SELECT count(*) AS matriculas_distintas
FROM students s JOIN users u ON u.id = s.user_id
WHERE u.control_number IS NOT NULL
  AND u.control_number IS DISTINCT FROM s.control_number;

-- Perfiles con carrera distinta, ignorando usuarios sin carrera local.
SELECT count(*) AS carreras_distintas
FROM students s JOIN users u ON u.id = s.user_id
WHERE u.career_id IS NOT NULL
  AND u.career_id IS DISTINCT FROM s.career_id;

-- Pares repetidos que impedirían aplicar unicidad de versión.
SELECT count(*) AS grupos_duplicados
FROM (
  SELECT official_template_id, version_number
  FROM official_template_versions
  GROUP BY official_template_id, version_number HAVING count(*) > 1
) d;

-- Restricciones de las tablas revisadas y si están validadas.
SELECT c.conrelid::regclass AS tabla, c.conname, c.contype, c.convalidated,
       pg_get_constraintdef(c.oid) AS definicion
FROM pg_constraint c
WHERE c.conrelid IN ('public.students'::regclass, 'public.users'::regclass,
                     'public.project_objectives'::regclass,
                     'public.weekly_progress'::regclass,
                     'public.official_template_versions'::regclass)
ORDER BY 1, 2;
```

Un conteo cero detecta ausencia de discrepancias en ese momento, no demuestra una dependencia funcional para todos los estados posibles. Revisar también `pg_indexes`, FK `NOT VALID`, nulabilidad, diferencias de esquema y reglas de escritura en todos los flujos; documentar cada clave candidata y dependencia con el área responsable. No publicar resultados que identifiquen personas.

## Particionamiento propuesto: auditoría por fecha

**No está implementado ni medido.** `audit_logs` es candidata a partición por rango mensual de `executed_at` por su crecimiento temporal y consultas por fecha. La migración `06_audit_and_federated_identity.sql` declara `executed_at TIMESTAMPTZ NOT NULL`, `id BIGSERIAL PRIMARY KEY` y los índices por tabla/fecha, actor y registro. Evaluar primero volumen, crecimiento, consultas y retención; particionar un volumen pequeño podría empeorar la operación sin beneficio.

PostgreSQL exige que las restricciones `PRIMARY KEY` o `UNIQUE` de una tabla particionada incluyan todas las columnas de la clave de partición; por ello, particionar por `executed_at` impediría conservar directamente la PK actual `id` única global. Una PK `(executed_at, id)` **no garantiza por sí sola** que `id` sea único entre fechas: analizar consumidores y FKs y decidir si aceptan clave compuesta o si se necesita un registro separado para unicidad global. Referencia: [PostgreSQL 18, particionamiento declarativo](https://www.postgresql.org/docs/18/ddl-partitioning.html).

Plan de prueba, antes de cualquier migración real:

1. Inventariar FKs, consultas, dependencias de `id`, permisos, triggers, índices y retención legal. Levantar métricas de tamaño y tiempos, con datos sintéticos o copia protegida; definir límites mensuales UTC y política de particiones futuras.
2. En PostgreSQL aislado, crear una tabla nueva particionada por rango, con estructura, permisos, redacción, índices y clave elegida explícitamente; crear particiones para todos los meses presentes y futuros. Una fila fuera de los rangos falla salvo que exista partición por defecto; monitorear y crear particiones con anticipación.
3. Ensayar copia consistente y captura de escrituras concurrentes, comparar cantidades, claves, contenido, secuencia, consultas, triggers y planes `EXPLAIN (ANALYZE, BUFFERS)` en rangos representativos. Verificar que el respaldo y la restauración incluyen todas las particiones.
4. Definir ventana de corte, sincronización final, bloqueo o mecanismo probado de transición, procedimientos para volver a la tabla anterior sin perder escrituras y restauración desde respaldo verificado. Una simple operación de renombrar no actualiza automáticamente todas las dependencias ni demuestra reversibilidad.
5. Solo después de aprobación y prueba, implementar y desplegar la migración. No descartar ni separar particiones de auditoría sin política de retención y validación institucional. Registrar medidas antes/después, fallo de inserciones y tiempo de recuperación.

El requisito curricular menciona particionamiento; esta propuesta documenta una ruta, pero no constituye una implementación ni demuestra mejora de rendimiento.

### Ensayo reproducible en PostgreSQL aislado

`scripts/test-audit-partitioning.py` crea y destruye un clúster temporal, sin conectarse a la base configurada. Requiere `initdb` y `postgres` en `PATH`, y un usuario no privilegiado. Se ejecutó correctamente en PostgreSQL 18.7:

```bash
python3 scripts/test-audit-partitioning.py
```

El ensayo crea la auditoría real de la migración 06 y un evento sintético, copia la tabla hacia una estructura particionada, compara todas sus columnas, ajusta la secuencia y conserva las definiciones equivalentes de índices, comprobando que el trigger siga redactando datos sensibles. Verifica los límites UTC de enero y febrero, el destino de reserva, y mediante `EXPLAIN (FORMAT JSON)` que una consulta mensual excluya las demás particiones. Comprueba además que una FK por `id` aislado falla y que el mismo `id` puede insertarse en fechas diferentes con la PK compuesta.

Esta prueba demuestra funcionalidad en laboratorio, **no una migración apta para la base real**. La partición por defecto evita rechazar escrituras fuera de rango pero requiere vigilancia y vaciado controlado antes de crear nuevas particiones; no sustituye la creación anticipada. No se ha probado concurrencia, permisos, copia bajo escrituras, respaldo/restauración ni rendimiento. La unicidad global y las dependencias por `id` siguen pendientes; no se dispone de un procedimiento de corte y reversión comprobado. No ejecutar este ensayo sobre datos reales ni usar su SQL como migración.
