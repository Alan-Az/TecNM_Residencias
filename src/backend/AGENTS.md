# Reglas de desarrollo backend — TecNM Residencias Profesionales

## Patrones de diseño

- Organizar por vertical slice: cada funcionalidad agrupa controller, servicios, DTOs, configuración EF Core y `specs/` en `Modules/<Feature>/`.
- Mantener controllers delgados: transporte HTTP, validación de entrada y códigos de respuesta. Encapsular reglas y consultas en servicios cohesivos (SRP) registrados mediante inyección de dependencias.
- Exponer DTOs en los contratos de API; no devolver entidades EF Core.
- Usar `Core/` solo para entidades y primitivos realmente compartidos, `Data/` para persistencia (`AppDbContext`, `AppReadDbContext`, interceptores y seeders) y `Infrastructure/` para servicios transversales (PDF, Excel, correo, usuario actual, configuración).
- Mantener alta cohesión dentro de cada módulo y evitar dependencias innecesarias entre módulos.
- El frontend es una SPA independiente en Vue 3 + TypeScript (`src/frontend/`); el backend expone únicamente API REST JSON/archivos.

## Especificaciones y documentación

- Aplicar SDD: actualizar la especificación correspondiente antes de cambiar comportamiento o contratos.
- Documentar requisitos, endpoints y criterios de aceptación en `Modules/<Feature>/specs/`, referenciando las especificaciones centrales en [`docs/specs/`](../docs/specs/).
- Reservar `AGENTS.md` para patrones y reglas de trabajo; no duplicar aquí contratos funcionales ni inventarios exhaustivos de endpoints.
- Consultar la [arquitectura backend](../BACKEND_ARCHITECTURE.md) y la [guía de contribución](../CONTRIBUTING.md) al modificar estructura o persistencia.

## Implementación y persistencia

- Usar C# y .NET 10 (`net10.0`).
- Usar EF Core 10 async (`AppDbContext` / `AppReadDbContext`) y PostgreSQL 19 (`postgres:19-alpine`). No agregar patrones `Repository` sin necesidad real.
- Cero SQL en código (`raw SQL` / `FromSqlRaw`). Usar LINQ asíncrono; consultas complejas mediante vistas SQL mapeadas en EF Core.
- Todas las entidades heredan de `BaseEntity` (`Id`, `IsActive`, `IsVisible`, `DisplayOrder`, `CreatedBy`, `UpdatedBy`, `DeletedBy`, `CreatedAt`, `UpdatedAt`, `DeletedAt`).
- Protocolo `IsActive`: nunca incluir `IsActive` en `Update*Dto`; soft delete en `DELETE /api/v1/{domain}/{id}` y reactivación en `PATCH /api/v1/{domain}/{id}/activate`.
- Paginación server-side estándar con `PaginatedResult<T>` y `QueryableExtensions.ToPaginatedAsync`.
- Acciones mutativas deben prevenir duplicados y aplicar idempotencia cuando corresponda.
- Conservar `ConnectionStrings__DefaultConnection` y secretos JWT fuera de Git.
- Base de datos en `snake_case` (`UseSnakeCaseNamingConvention()`); identificadores, archivos y rutas en inglés.
- Textos dirigidos al usuario en español de México (`es-MX`). No devolver excepciones crudas.

## Validación

```bash
dotnet restore src/backend/TecNM.Residency.csproj
dotnet build src/backend/TecNM.Residency.csproj --no-restore
dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj
```

Verificar los criterios de aceptación de las specs afectadas y confirmar compilación con 0 errores y 0 advertencias.
