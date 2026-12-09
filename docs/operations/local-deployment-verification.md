# Verificación local del despliegue

Use una base de datos, red, contenedores y archivos temporales desechables; no reutilice volúmenes ni respaldos de producción. La actualización puede ejecutar migraciones y recrear servicios. Revise [el contrato del actualizador](../specs/11-production-update.md) antes de ejecutarlo.

## Verificaciones realizadas el 9 de diciembre de 2026

- `dotnet test --no-restore` con SDK 10.0.405: 50 pruebas del backend aprobadas; avisos de vulnerabilidades de dependencias y referencias nulas.
- `pnpm test` en `RTecNM_V2_Frontend.Tests`: 49 pruebas aprobadas.
- `docker build` de ambos Dockerfiles: completados. `npm ci` informó seis vulnerabilidades altas. `npm audit --omit=dev --audit-level=high` informó cinco paquetes con avisos altos, incluidos Vue y Axios; no se corrigieron en esta verificación.
- `docker compose config --quiet`, `bash -n update-server.sh scripts/test-update-server.sh` y `git diff --check`: aprobados.
- `scripts/test-update-server.sh`: aprobados los escenarios simulados de éxito, fallo del respaldo, fallo de migración, esquema legado y fallo de salud.
- PostgreSQL 18 desechable: esquema inicial cargado, backend iniciado, migraciones del actualizador aplicadas dos veces y respaldo restaurado en otra base. El archivo de notificaciones falló antes de la inicialización del backend porque no existía `careers`; tras esa inicialización las migraciones pasaron ambas veces.
- Contenedores desechables: API `/api/v1/roles` HTTP 401, frontend `/` HTTP 200 y proxy `/api/v1/roles` HTTP 401. Esto comprueba respuesta HTTP y enrutamiento, no todos los flujos de negocio ni la compatibilidad con los datos o configuración reales de producción.

## Límite para producción

La prueba anterior no demuestra conservación de los datos existentes. `DbSeeder.BootstrapSystemAsync` ejecuta en cada inicio SQL que puede eliminar perfiles de `advisors` y `students` según el rol del usuario, y elimina vistas de búsqueda con `CASCADE`. `AccreditationRemediation` puede eliminar evaluaciones automáticas y cambiar estados de proyectos. El actualizador también ejecuta scripts que cambian estados y tipos de documentos, y el archivo de notificaciones elimina vistas con `CASCADE`. Un respaldo exitoso y una respuesta HTTP no verifican que se conserven los datos ni que todas las tareas de inicialización hayan terminado correctamente. No se debe afirmar que el actualizador no elimina o modifica datos sin resolver estos comportamientos y probar contra una copia aislada y autorizada del esquema y los datos de producción.

## Simulación con expedientes, 9 de diciembre de 2026

Se tomaron 40 identificadores del PDF facilitado por el usuario y se anonimizaron para crear un entorno aislado: 40 estudiantes, 6 asesores (incluido un perfil con rol de jefe de carrera), 40 proyectos, 92 documentos, 20 actividades, 15 asesorías y 10 evaluaciones. Se creó un archivo de prueba de 1.024 bytes y una vista dependiente de la búsqueda de estudiantes. El PDF y los datos individuales no se guardaron en el repositorio.

Se ejecutó `update-server.sh -y` sobre una copia temporal del proyecto con contenedores, puertos, almacenamiento y respaldo propios. Se ejecutó otra actualización con una imagen de backend distinta para forzar la recreación. Ambas devolvieron código 0; aun así, al comparar los registros iniciales con los finales:

- El perfil de asesor asociado al rol de jefe de carrera fue eliminado: 6 perfiles pasaron a 5.
- Dos documentos cambiaron: uno de estado y otro de tipo; se añadieron 29 solicitudes.
- La vista dependiente de prueba desapareció. El archivo adjunto conservó su hash y tamaño.
- Los 40 estudiantes, 40 proyectos, 20 actividades, 15 asesorías y 10 evaluaciones de prueba conservaron sus registros y valores previos.
- Se restauró el respaldo anterior a la primera actualización en otra base desechable y el estado comparado de las tablas y la vista coincidió con el inicial.

Este resultado impide certificar la actualización como no destructiva. La simulación no representa todos los datos ni las configuraciones de producción. La copia de seguridad no incluye los archivos adjuntos.

## Simulación posterior a la corrección

Con 40 estudiantes anonimizados del mismo listado, seis asesores, 40 proyectos, 92 documentos, 20 actividades, 15 asesorías, 10 evaluaciones, un archivo sintético de 1.024 bytes y una vista dependiente, se ejecutó el actualizador corregido en contenedores y almacenamiento desechables. La configuración del backend cambió de mantenimiento habilitado para la preparación inicial a `StartupMaintenance__Enabled=false`, lo que forzó su recreación al actualizar.

- El volcado completo de esquema y datos antes y después de actualizar coincidió, exceptuando los identificadores aleatorios de `pg_dump`. También coincidió después de reiniciar otra vez el backend. Permanecieron los seis asesores, los 92 documentos y la vista dependiente; el archivo conservó su hash.
- El inicio de sesión y la consulta autenticada de alumnos respondieron HTTP 200, con 40 alumnos de prueba.
- El respaldo se restauró en otra base desechable: los datos y secuencias coincidieron con los anteriores y la vista dependiente existía. La representación textual de dos definiciones de vistas difirió tras la restauración; no se afirma identidad textual del esquema restaurado.
- `scripts/test-update-server.sh` comprueba el éxito, fallos de respaldo, indisponibilidad de PostgreSQL y de salud, y que no se invoque `psql` ni se recree PostgreSQL.

El mantenimiento automático queda deshabilitado en el Compose de producción. Una instalación nueva requiere preparación explícita del esquema y catálogos; el archivo SQL inicial por sí solo no prepara todo el sistema. La actualización se probó con esta muestra, no con una copia de la base real de producción.

## Comprobación preventiva de esquema

Se ejecutó el actualizador con PostgreSQL desechable y consultas de solo lectura. Con columnas antiguas de convenios y `--yes`, mostró el aviso, continuó y el volcado de esquema y datos coincidió antes y después. Al retirar `documents.score` únicamente de la base desechable, mostró la columna faltante, devolvió código 1 y no recreó el backend. `scripts/test-update-server.sh` también verificó cancelación ante configuración de mantenimiento insegura y ausencia de confirmación no interactiva. La comprobación cubre únicamente las columnas enumeradas en el script, no garantiza compatibilidad completa del esquema ni comportamiento de todos los módulos.
