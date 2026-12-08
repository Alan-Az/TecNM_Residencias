# Evaluación de normalización y particionamiento

## Alcance y conclusión

Revisión estática del esquema base, de las migraciones listadas en `migrations/current.txt` y de las entidades/configuraciones de EF Core. No se inspeccionó una base institucional ni se confirmaron todas las dependencias funcionales con las áreas académicas. Por ello este documento identifica estructura y riesgos verificables, pero **no certifica en forma absoluta 3FN** para la instalación en producción. La identidad local `users` fue retirada en la migración federada vigente; referencias históricas a `users` describen esquemas anteriores.

3FN requiere, para cada dependencia funcional no trivial `X → A`, que `X` sea superclave o que `A` forme parte de alguna clave candidata. Una clave artificial `id` por sí sola no demuestra 3FN: también se deben identificar claves y dependencias de negocio. Las dependencias de abajo que proceden de `PRIMARY KEY` y `UNIQUE` están respaldadas por las restricciones declaradas; las semánticas son hipótesis por confirmar. Las restricciones únicas con valores nulos no garantizan que haya un único valor nulo en PostgreSQL por defecto.

## Evidencia por entidad

| Tabla / evidencia declarada | Dependencias y evaluación | Pendiente o anomalía posible |
| --- | --- | --- |
| `roles`, `permissions`, `modules`: `id` PK, `code` o `slug` únicos | En cada catálogo, el identificador y la clave única determinan sus atributos. `permissions.module_id` referencia `modules`: el nombre del módulo se consulta por relación, no se duplica en permisos. | Confirmar que los códigos elegidos corresponden a claves de negocio permanentes y las restricciones existen en la instancia. |
| `role_permissions`: único `(role_id, permission_id)` y ambas FK; `user_roles`: único `(user_id, role_id)` | La pareja identifica cada asignación; separa las relaciones muchos a muchos. | Revisar atributos adicionales y semántica histórica del borrado lógico; no eliminar restricciones sin estudiar dependencias. |
| `students`: clave primaria, matrícula única y `login_control_user_id` opcional | La identidad de acceso se resuelve con LoginControl; la base de Residencias mantiene el perfil académico y una referencia lógica al usuario central. | La referencia no es una FK entre bases. La existencia de la cuenta central se valida en el flujo de federación y debe verificarse operativamente. |
| Roles, permisos y asignaciones | `roles`, `permissions`, `modules`, `role_permissions` y `user_roles` separan catálogos de relaciones N:M. | Confirmar que toda asignación activa tenga reglas de unicidad y que los flujos administrativos utilicen la misma fuente de autorización. |
| `projects` y `project_objectives`: FK y único `(project_id, objective_number)` | La pareja de proyecto y número determina el objetivo correspondiente; se evita repetir una lista de objetivos como columnas del proyecto. | Confirmar si el número es permanente y si una actualización lógica debe permitir reutilización; analizar restricciones de cada versión del esquema. |
| `weekly_progress`: FK a actividad y único `(activity_id, week_number)` | La pareja determina un avance por semana de actividad. | Confirmar regla de negocio y comportamiento histórico; el índice único impide dos versiones simultáneas de la misma semana. |
| `agreement_companies`: PK `(agreement_id, company_id)` y dos FK | La pareja determina el ámbito de la relación y evita duplicar una relación N:M. | Validar si se permiten varios periodos o ámbitos para la misma pareja; el diseño actual no permite más de una fila por pareja. |
| `official_template_versions`: índice sobre `(official_template_id, version_number)` | Los archivos distinguen plantilla y versión. | En el SQL revisado ese índice se declara `CREATE INDEX`, **no** `CREATE UNIQUE INDEX`; por sí solo no impide números de versión duplicados. Verificar EF y esquema efectivo antes de proponer unicidad y conciliar datos. |
| `audit_logs`: `old_data`, `new_data` JSONB y `changed_fields` arreglo | Registro de eventos y capturas variables; no son tablas transaccionales normalizadas de cada atributo. | Es una decisión de trazabilidad, no prueba de 3FN del dominio. Puede contener datos personales; revisar permisos, retención, redacción y copias históricas. |

Las tablas anteriores no constituyen un análisis exhaustivo de todas las dependencias funcionales. `database-architecture-and-rationale.md` contiene afirmaciones anteriores de cumplimiento y rendimiento que deben interpretarse junto con esta evaluación y validarse con mediciones.

## Consultas de diagnóstico de solo lectura

Ejecutar únicamente en una copia o con acceso de lectura autorizado; devuelven conteos agregados, sin revelar identidades. No actualizan datos. Requieren que las columnas mencionadas existan en la versión instalada.

```sql
-- Relaciones estudiante-requisito duplicadas (debería devolver cero filas).
SELECT student_id, requirement_id, count(*)
FROM student_requirement_statuses
GROUP BY student_id, requirement_id
HAVING count(*) > 1;

-- Pares repetidos que impedirían aplicar unicidad de versión.
SELECT count(*) AS grupos_duplicados
FROM (
  SELECT official_template_id, version_number
  FROM official_template_versions
  GROUP BY official_template_id, version_number HAVING count(*) > 1
) d;

-- Restricciones de relaciones y de versiones.
SELECT c.conrelid::regclass AS tabla, c.conname, c.contype, c.convalidated,
       pg_get_constraintdef(c.oid) AS definicion
FROM pg_constraint c
WHERE c.conrelid IN ('public.students'::regclass,
                     'public.student_requirement_statuses'::regclass,
                     'public.project_objectives'::regclass,
                     'public.weekly_progress'::regclass,
                     'public.official_template_versions'::regclass)
ORDER BY 1, 2;
```

Si la versión de esquema no tiene una de las tablas consultadas, omite esa consulta y compara primero con la lista de migraciones aplicada. Un resultado sin filas detecta ausencia de duplicados en ese momento, no demuestra una dependencia funcional en todos los estados posibles. Revisar también `pg_indexes`, FK `NOT VALID`, nulabilidad, diferencias de esquema y reglas de escritura en todos los flujos; documentar cada clave candidata y dependencia con el área responsable. No publicar resultados que identifiquen personas.

## Particionamiento mensual de auditoría

La migración `20261212_01_audit_partitioning.sql` implementa particiones mensuales UTC de `audit_logs`, una PK compuesta `(executed_at, id)`, partición `DEFAULT`, índices locales equivalentes y `ensure_audit_log_partitions(months_ahead)`. La migración conserva las filas existentes y reconstruye la secuencia de identidad. El esquema base nuevo crea directamente una tabla particionada. El mantenimiento mensual se puede instalar con `scripts/install-backup-cron.sh`.

PostgreSQL exige que las restricciones `PRIMARY KEY` o `UNIQUE` de una tabla particionada incluyan todas las columnas de la clave de partición; por ello, particionar por `executed_at` impediría conservar directamente la PK actual `id` única global. Una PK `(executed_at, id)` **no garantiza por sí sola** que `id` sea único entre fechas: analizar consumidores y FKs y decidir si aceptan clave compuesta o si se necesita un registro separado para unicidad global. Referencia: [PostgreSQL 18, particionamiento declarativo](https://www.postgresql.org/docs/18/ddl-partitioning.html).

Antes de aplicar la migración a una base existente:

1. Inventariar FKs, consultas, dependencias de `id`, permisos, triggers, índices y retención legal. Levantar métricas de tamaño y tiempos, con datos sintéticos o copia protegida; definir límites mensuales UTC y política de particiones futuras.
2. En PostgreSQL aislado, crear una tabla nueva particionada por rango, con estructura, permisos, redacción, índices y clave elegida explícitamente; crear particiones para todos los meses presentes y futuros. Una fila fuera de los rangos falla salvo que exista partición por defecto; monitorear y crear particiones con anticipación.
3. Ensayar copia consistente y captura de escrituras concurrentes, comparar cantidades, claves, contenido, secuencia, consultas, triggers y planes `EXPLAIN (ANALYZE, BUFFERS)` en rangos representativos. Verificar que el respaldo y la restauración incluyen todas las particiones.
4. Definir ventana de corte, sincronización final, bloqueo o mecanismo probado de transición, procedimientos para volver a la tabla anterior sin perder escrituras y restauración desde respaldo verificado. Una simple operación de renombrar no actualiza automáticamente todas las dependencias ni demuestra reversibilidad.
5. Tomar y validar respaldo, medir tiempo/volumen y definir ventana de mantenimiento con el responsable institucional. No descartar particiones ni fijar retención sin aprobación formal.

La implementación resuelve el requisito estructural en el repositorio y se probó en un clúster aislado. No demuestra mejora de rendimiento ni autoriza aplicarla a una base productiva sin validar la copia y el plan de reversión.

### Ensayo reproducible en PostgreSQL aislado

`scripts/test-audit-partitioning.py` crea y destruye un clúster temporal, sin conectarse a la base configurada. Requiere `initdb` y `postgres` en `PATH`, y un usuario no privilegiado. Se ejecutó correctamente en PostgreSQL 18.7:

```bash
python3 scripts/test-audit-partitioning.py
```

El ensayo crea la auditoría de la migración 06, siembra datos sintéticos y ejecuta la migración vigente. Compara filas antes y después, valida la secuencia, límites UTC, partición de reserva, creación/movimiento de eventos futuros, pruning con `EXPLAIN (FORMAT JSON)` y redacción/atribución del trigger.

Esta prueba demuestra comportamiento funcional aislado, no una migración ya ejecutada sobre producción. La PK compuesta no garantiza unicidad global de `id` por sí sola; consumidores que dependan de `id` deben confirmarse y ajustarse si requieren esa garantía. No se ha medido rendimiento ni probado migración concurrente, recuperación productiva, retención o reversión. El script usa exclusivamente un clúster temporal; no ejecutarlo sobre datos reales.
