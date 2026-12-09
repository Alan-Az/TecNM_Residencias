# Residency Projects (Backend)

## Alcance

Propuestas, revisión, aprobación y ciclo de vida de proyectos de residencia.

## Especificación de referencia

- Especificación central: [docs/specs/04-residency-projects/backend.spec.md](../../../../docs/specs/04-residency-projects/backend.spec.md)
- Estándares generales: [00-architecture-and-standards.md](../../../../docs/specs/00-architecture-and-standards.md)

## Criterios de aceptación

- Endpoints REST bajo `/api/v1/` con DTOs desacoplados y paginación `PaginatedResult<T>` cuando aplique.
- Controllers delgados y servicios cohesivos con LINQ asíncrono sobre `AppDbContext` / `AppReadDbContext` (sin `Repository` ni SQL crudo).
- Herencia de `BaseEntity`, protocolo `IsActive` (soft delete / reactivate) y mensajes de error en `es-MX`.
- Compilación limpia (`dotnet build src/backend/TecNM.Residency.csproj`) y pruebas pasando (`dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj`).
- Las operaciones "mis propuestas" y el acceso a una propuesta resuelven al estudiante por el ID local firmado en la sesión. Para asesores se utiliza el `advisor_id` firmado. Compartir correo con otro expediente no concede acceso.
