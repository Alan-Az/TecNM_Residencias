# Activities & Schedule (Backend)

## Alcance

Gestión de cronograma de actividades, avances semanales y seguimiento de residencia.

## Especificación de referencia

- Especificación central: [docs/specs/05-activities-schedule/backend.spec.md](../../../../docs/specs/05-activities-schedule/backend.spec.md)
- Estándares generales: [00-architecture-and-standards.md](../../../../docs/specs/00-architecture-and-standards.md)

## Criterios de aceptación

- Endpoints REST bajo `/api/v1/` con DTOs desacoplados y paginación `PaginatedResult<T>` cuando aplique.
- Controllers delgados y servicios cohesivos con LINQ asíncrono sobre `AppDbContext` / `AppReadDbContext` (sin `Repository` ni SQL crudo).
- Herencia de `BaseEntity`, protocolo `IsActive` (soft delete / reactivate) y mensajes de error en `es-MX`.
- Compilación limpia (`dotnet build src/backend/TecNM.Residency.csproj`) y pruebas pasando (`dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj`).
