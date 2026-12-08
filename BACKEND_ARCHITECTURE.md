# TecNM Residencias Profesionales — Backend

## Descripción

API RESTful desarrollada sobre el ecosistema .NET para la gestión integral de Residencias Profesionales del TecNM (autenticación, alumnos, asesores, empresas, proyectos, actividades, evaluaciones, documentos, plantillas oficiales, notificaciones y administración).

---

## Tecnologías Principales (Nivel Raíz)

- **Lenguaje y Runtime:** C# / .NET 10 (`net10.0`)
- **Framework Web:** ASP.NET Core Web API
- **ORM / Persistencia:** Entity Framework Core 10
- **Base de Datos:** PostgreSQL 19 (`postgres:19-alpine`, mediante Npgsql Entity Framework Core Provider)
- **Inyección de Dependencias & Configuración:** Contenedor nativo de .NET (`Microsoft.Extensions.DependencyInjection` / `Microsoft.Extensions.Configuration`)
- **Generación de Documentos:** QuestPDF, DocumentFormat.OpenXml, MiniExcel, Mammoth, MailKit
- **Entorno de Ejecución:** Contenedores Linux / Docker

---

## Arquitectura Estructural (Vertical Slice / Screaming Architecture)

El proyecto organiza su código en función de capacidades y dominios de negocio (*Screaming Architecture*), en lugar de capas técnicas globales. Cada funcionalidad se encapsula en una rebanada vertical (*Vertical Slice*) independiente que incluye sus propias especificaciones bajo el enfoque **SDD (Spec-Driven Development)**.

```text
src/backend/
│
├── Core/                             # Entidades compartidas y primitivos de dominio (BaseEntity, Result, PaginatedResult)
│
├── Data/
│   ├── AppDbContext.cs               # DbContext de escritura y mapeo relacional
│   ├── AppReadDbContext.cs           # DbContext de solo lectura (AsNoTracking)
│   ├── AuditSessionInterceptor.cs    # Auditoría de sesión y campos de BaseEntity
│   └── *Seeder.cs                    # Sembrado inicial de datos y plantillas
│
├── Infrastructure/                   # Servicios transversales (PDF, Excel, correo, usuario actual, configuración)
│
├── Modules/                          # Vertical Slices (Módulos por dominio de negocio)
│   ├── Activities/
│   ├── Admin/
│   ├── Advisors/
│   ├── Auth/
│   ├── Careers/
│   ├── Companies/
│   ├── Documents/
│   ├── Evaluations/
│   ├── Notifications/
│   ├── OfficialTemplates/
│   ├── Projects/
│   ├── Searches/
│   ├── Students/
│   └── [FeatureModule]/              # Rebanada vertical de un dominio específico
│       ├── specs/                    # Especificaciones funcionales, requerimientos y SDD del módulo
│       ├── [Feature]Controller.cs    # Thin Controller: enrutamiento HTTP y códigos de respuesta
│       ├── [UseCase]Service.cs       # Servicios cohesivos (SRP): lógica de negocio y LINQ async
│       ├── [Feature]DTOs.cs          # Contratos de datos (Requests y Responses)
│       └── [Entity]Configuration.cs  # Configuración EF Core (IEntityTypeConfiguration)
│
├── Properties/                       # Perfiles de inicialización y configuración de runtime
├── appsettings.json                  # Configuración de variables de entorno y conexión
├── Program.cs                        # Punto de entrada, configuración de middleware y registro DI
└── TecNM.Residency.csproj            # Proyecto .NET 10
```

### Principios de la Estructura

- **Spec-Driven Development (SDD):** Cada módulo contiene su carpeta `specs/` donde se definen reglas funcionales, contratos y criterios enlazados a [`docs/specs/`](docs/specs/) antes de la codificación o asistencia por IA.
- **Thin Controllers:** Responsabilidad única de transporte HTTP, validación de entrada y códigos de estado; sin lógica de negocio.
- **Servicios Cohesivos (SRP):** Encapsulamiento de reglas de negocio, transacciones y consultas LINQ asíncronas sobre `AppDbContext` / `AppReadDbContext`, sin capas `Repository` redundantes.
- **Cero SQL en Código y Uso de Vistas de BD:** Prohibido escribir sentencias SQL en crudo (`raw SQL`, `FromSqlRaw` o cadenas embebidas) en el código. Las consultas estándar se realizan con LINQ asíncrono sobre EF Core. Las consultas complejas (múltiples joins, agregaciones pesadas, reportes) se encapsulan en **Vistas de Base de Datos** (`CREATE VIEW` en PostgreSQL) mapeadas en EF Core.
- **Prevención de Doble Petición e Idempotencia:** Cualquier acción mutativa (`POST`, `PUT`, `PATCH`, `DELETE`) debe garantizar unicidad de ejecución sin dobles peticiones ni duplicados.
- **DTOs Desacoplados:** Transferencia de datos mediante modelos dedicados por módulo, sin exponer entidades del ORM.
- **Nomenclatura de Base de Datos (`snake_case`):** Todo objeto en PostgreSQL (tablas, columnas, índices, constraints, vistas) usa `snake_case` en minúsculas mediante `UseSnakeCaseNamingConvention()`.
- **Soft Delete y Auditoría (`BaseEntity`):** Todas las entidades heredan de `BaseEntity`. El borrado lógico usa `DELETE /api/v1/{domain}/{id}` y la reactivación `PATCH /api/v1/{domain}/{id}/activate`; nunca se expone `IsActive` en `Update*Dto`.
- **Idioma (Código vs. Usuario):** El código (clases, métodos, variables, DTOs, rutas y nombres de archivo) se escribe en inglés. Los textos dirigidos al usuario final (mensajes de error, validaciones y respuestas legibles) se escriben en español de México (`es-MX`). La API devuelve mensajes de negocio controlados, nunca trazas de excepción.
- **Aislamiento Modular:** Alta cohesión interna por módulo y mínimo acoplamiento transversal.

## Inicialización y Persistencia

El esquema base de PostgreSQL 19 se inicializa con [`database.sql`](database.sql) en la raíz (para entorno local con [`compose.yaml`](compose.yaml)) y se evoluciona en producción mediante [`docs/database/migrations/`](docs/database/migrations/) y los scripts operativos del repositorio.
