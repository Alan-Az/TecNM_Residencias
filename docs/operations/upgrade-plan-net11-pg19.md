# Plan de Actualización Tecnológica (.NET 11, PostgreSQL 19 y Stack Frontend)

> **Estado:** Documentado para ejecución futura (**NO ejecutado**).  
> **Restricción Operativa:** El sistema se encuentra en producción (TecNM Campus Monclova). Toda actualización debe ejecutarse con respaldo preventivo previo, validación en pruebas y plan de rollback inmediato.

---

## 1. Requisitos Previos y Respaldo Obligatorio
1. Generar snapshot completo de la base de datos antes de cualquier cambio:
   ```bash
   ./database/scripts/backup-db.sh --local   # o --docker según entorno
   ```
2. Verificar espacio en disco y respaldar la carpeta de archivos adjuntos `RTecNM_V2_Backend/uploads/`.
3. Crear una rama dedicada desde `main` (o tag de respaldo en producción) antes de modificar archivos de versión.

---

## 2. Fase 1 — Migración del Backend a .NET 11 (`net11.0`)

### 2.1 Archivos a actualizar
- `RTecNM_V2_Backend/TecNM.Residency.csproj`:
  - Cambiar `<TargetFramework>net10.0</TargetFramework>` → `<TargetFramework>net11.0</TargetFramework>`.
  - Actualizar paquetes NuGet a sus versiones compatibles con .NET 11:
    - `Microsoft.AspNetCore.Authentication.JwtBearer` → `11.x`
    - `Microsoft.EntityFrameworkCore.Design` → `11.x`
    - `Npgsql.EntityFrameworkCore.PostgreSQL` → `11.x`
    - `MailKit` y `MimeKit` → última versión estable (para mitigar advertencias de seguridad `NU1902`/`NU1903`).
- `RTecNM_V2_Backend.Tests/RTecNM_V2_Backend.Tests.csproj`:
  - Cambiar `<TargetFramework>net10.0</TargetFramework>` → `<TargetFramework>net11.0</TargetFramework>`.
  - Actualizar `Microsoft.EntityFrameworkCore.InMemory` a `11.x`.
- `RTecNM_V2_Backend/Dockerfile`:
  - Cambiar `mcr.microsoft.com/dotnet/sdk:10.0` → `mcr.microsoft.com/dotnet/sdk:11.0`.
  - Cambiar `mcr.microsoft.com/dotnet/aspnet:10.0` → `mcr.microsoft.com/dotnet/aspnet:11.0`.
- `control.sh` / `control.ps1` / `scripts/lib/deps.sh`:
  - Una vez compilado nativamente para `net11.0`, se puede retirar `DOTNET_ROLL_FORWARD=Major` en `control.sh` y actualizar la etiqueta de dependencia a `.NET 11 SDK`.

### 2.2 Validación de Fase 1
```bash
dotnet restore RTecNM_V2_Backend/TecNM.Residency.csproj
dotnet build RTecNM_V2_Backend/TecNM.Residency.csproj -c Release
dotnet test RTecNM_V2_Backend.Tests/RTecNM_V2_Backend.Tests.csproj
```

---

## 3. Fase 2 — Migración de PostgreSQL a PostgreSQL 19

> **Importante:** Los archivos físicos de datos (`PG_VERSION` 18) **no** son compatibles directamente con binarios de PostgreSQL 19 sin `pg_upgrade` o respaldo/restauración lógica.

### 3.1 Escenario A: PostgreSQL Nativo en el SO (Producción / Local)
1. Tomar respaldo lógico completo (`.sql.gz`) con `./database/scripts/backup-db.sh --local`.
2. Actualizar el paquete `postgresql` del sistema (`apt` en Debian/Ubuntu o `pacman` en Arch/CachyOS) a PostgreSQL 19.
3. Ejecutar `pg_upgrade` (o inicializar el nuevo clúster 19, configurar puerto `5439`, `listen_addresses = '*'`, `pg_hba.conf` con `./database/scripts/setup-local-postgres.sh` y restaurar con `./database/scripts/restore-db.sh`).
4. Si existe réplica streaming (`setup-replication.sh`), regenerar el nodo réplica con `pg_basebackup` sobre PostgreSQL 19.

### 3.2 Escenario B: PostgreSQL Contenerizado (Docker)
1. En `docker-compose.yml`, actualizar `image: postgres:18-alpine` → `image: postgres:19-alpine`.
2. Usar `./control.sh` → **Opción 6 (Recrear Base de Datos)** → **Docker** → **1) Mantener la información existente** (respalda antes de eliminar el volumen 18, levanta el volumen 19 limpio, restaura datos y reaplica migraciones).

### 3.3 Validación de Fase 2
- Verificar triggers de auditoría en `audit_logs` tras un `INSERT`/`UPDATE` de prueba.
- Verificar que todas las tablas, vistas de búsqueda y secuencias (`SERIAL`/`BIGSERIAL`) mantengan sus valores actuales.

---

## 4. Fase 3 — Actualización de Frontend, Node.js y Proxy Nginx

1. En `RTecNM_V2_Frontend/Dockerfile`:
   - Actualizar `FROM node:20-alpine AS build` → `FROM node:22-alpine AS build` (o LTS vigente).
2. En `RTecNM_V2_Frontend/package.json` y `RTecNM_V2_Frontend.Tests/package.json`:
   - Revisar y actualizar dependencias (`vue`, `pinia`, `vue-router`, `axios`, `vite`, `vitest`) en una ventana controlada con acceso a npm.
   - Regenerar `package-lock.json` / `pnpm-lock.yaml` y validar `pnpm build` y `pnpm test`.
3. En `docker-compose.yml`:
   - Fijar versión estable de `nginx:alpine` si se requiere reproducibilidad estricta.

---

## 5. Fase 4 — Conectividad Docker ↔ BD Nativa y Despliegue en Caliente

1. **Firewall del Host (cuando el Backend corre en Docker y la BD es Nativa en puerto `5439`)**:
   - **Ubuntu/Debian (`ufw`)**:
     ```bash
     sudo ufw allow from 172.16.0.0/12 to any port 5439 proto tcp
     ```
   - **CachyOS/Fedora (`firewalld`)**:
     ```bash
     sudo firewall-cmd --zone=trusted --add-source=172.16.0.0/12 --permanent
     sudo firewall-cmd --reload
     ```
2. **Despliegue en Caliente en Servidor**:
   - Ejecutar `./update-server.sh` (compila imágenes antes de sustituir contenedores, aplica migraciones idempotentes y valida salud de endpoints).

---

## 6. Plan de Rollback (Contingencia)
1. Si falla la API en .NET 11: revertir la imagen Docker anterior o `git checkout` al tag previo y levantar con `./control.sh`.
2. Si falla la migración a PostgreSQL 19: restaurar el snapshot previo con `./database/scripts/restore-db.sh <respaldo.sql.gz>`.
