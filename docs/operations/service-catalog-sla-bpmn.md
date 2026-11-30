# Catálogo de Servicios de TI, SLA, BPMN y Gestión de Cambios (IFE-1014)

**Institución:** Tecnológico Nacional de México — Campus Monclova  
**Servicio de TI:** Plataforma de Gestión de Residencias Profesionales (Módulo V2)  
**Dominio Institucional Local:** `residencias.tecnm-monclova.local`

---

## 1. Catálogo del Servicio de TI

| Atributo | Descripción |
| --- | --- |
| **Nombre del Servicio** | Sistema de Residencias Profesionales TecNM Monclova |
| **Propietario del Servicio** | Departamento de Gestión Tecnológica y Vinculación / División de Estudios Profesionales |
| **Usuarios Objetivo** | Estudiantes candidatos, Asesores Internos, Jefes de Carrera, Coordinación, Vinculación, Dirección y Administradores |
| **Autenticación** | Delegada a `TecNM_LoginControl` (`/api/v1/auth/sso/config`, `/api/v1/auth/sso/exchange`) |
| **Canales de Acceso** | Proxy inverso Nginx (`residencias.tecnm-monclova.local`), API RESTful (`/api/v1/*`, `/api/v1/openapi.json`) y SignalR (`/hubs/notifications`) |

---

## 2. Acuerdos de Nivel de Servicio (SLA)

| Métrica | Compromiso | Mecanismo de Cumplimiento |
| --- | --- | --- |
| **Disponibilidad** | **99.0%** en horario operativo | Contenedores con `restart: unless-stopped`, límites de CPU/RAM en `docker-compose.yml` y actualización sin caída |
| **Tiempo de Respuesta** | **< 2.0 s** por transacción estándar | Consultas optimizadas EF Core + índices en PostgreSQL + réplica de solo lectura para reportes |
| **RTO (Recovery Time Objective)** | **≤ 15 minutos** | Restauración automatizada con `database/scripts/restore-db.sh` y recreación con `control.sh` |
| **RPO (Recovery Point Objective)** | **≤ 24 horas** (o continuo con WAL) | Respaldos diarios comprimidos (`database/scripts/backup-db.sh`) y replicación streaming (`setup-replication.sh`) |

---

## 3. Modelado de Proceso de Negocio (BPMN Simplificado)

```mermaid
flowchart LR
    S(["Estudiante inicia sesión en TecNM_LoginControl"]) --> A["Valida requisitos académicos y perfil"]
    A --> B["Registra Anteproyecto y Empresa Receptora"]
    B --> C{"Revisión Jefe de Carrera / Academia"}
    C -- "Requiere correcciones" --> B
    C -- "Aprobado" --> D["Asignación de Asesor Interno"]
    D --> E["Seguimiento semanal y sesiones de asesoría"]
    E --> F["Entrega de documentos y evaluaciones parciales/finales"]
    F --> G(["Dictamen y Liberación de Residencia + Notificación SignalR"])
```

---

## 4. Gestión de Incidentes y Plan de Cambios en Caliente (Producción)

### Flujo de Actualización en Caliente (Zero-Downtime / Sin Pérdida de Datos)
1. **Respaldo Preventivo Obligatorio**: `update-server.sh` (o `database/scripts/backup-db.sh`) genera un snapshot `.sql`/`.sql.gz` antes de cualquier cambio.
2. **Pre-compilación Segura**: Se compilan las imágenes de `backend` y `frontend` antes de detener o reemplazar los contenedores activos. Si falla la compilación, producción continúa intacta.
3. **Migraciones Aditivas e Idempotentes**: Solo se ejecutan scripts `CREATE TABLE IF NOT EXISTS` / `ADD COLUMN IF NOT EXISTS` (nunca `DROP` destructivos en caliente).
4. **Intercambio de Contenedores**: `docker compose up -d --no-deps backend frontend` preserva los volúmenes de PostgreSQL y `RTecNM_V2_Backend/uploads`.
5. **Verificación Post-Despliegue**: Comprobación de salud sobre `/api/v1/openapi.json` y el frontend Nginx; en caso de anomalía, rollback restaurando el último snapshot con `database/scripts/restore-db.sh`.
