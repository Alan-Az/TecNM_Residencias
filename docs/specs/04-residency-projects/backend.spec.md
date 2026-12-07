# 04 - Residency Projects Domain Specification (Backend C# .NET 10 + EF Core 10)

Module: `src/Projects/`  
Domain: Residency Proposals, Objectives & Department Approvals  
Tech Stack: **C# .NET 10** (ASP.NET Core Web API), **Entity Framework Core 10**, **PostgreSQL 18**

---

## 1. Colocated Files (Vertical Slice C#)

- `src/Projects/ProjectsController.cs`
- `src/Projects/ProjectService.cs`
- `src/Projects/IProjectRepository.cs`
- `src/Projects/ProjectRepository.cs`
- `src/Projects/CreateProjectDto.cs`
- `src/Projects/ProjectResponseDto.cs`
- `src/Projects/ProjectConfiguration.cs` (EF Core `IEntityTypeConfiguration<Project>`)
- `src/Projects/Project.cs`
- `src/Projects/ProjectObjective.cs`

---

## 2. API Endpoints

### 2.1 Submit Residency Proposal
- **Endpoint**: `POST /api/v1/projects`

### 2.2 Department Review & Dictamen
- **Endpoint**: `PATCH /api/v1/projects/{id}/status`
- **Request Body**:
  ```json
  {
    "status": "approved",
    "comments": "Anteproyecto cumple con los requisitos técnicos de la división."
  }
  ```

---

## 3. Business Rules & EF Core PostgreSQL 18 Mapping

1. **Status Enum**: `pending`, `under_review`, `approved`, `rejected`.
2. **Database Schema (PostgreSQL 18 `projects` table)**:
   - `id` (`BIGSERIAL`, PK)
   - `student_id` (`BIGINT`, FK `students.id`, NOT NULL)
   - `company_id` (`BIGINT`, FK `companies.id`, NOT NULL)
   - `title` (`VARCHAR(255)`, NOT NULL)
   - `problem_statement` (`TEXT`, NOT NULL)
   - `justification` (`TEXT`, NOT NULL)
   - `general_objective` (`TEXT`, NOT NULL)
   - `status` (`VARCHAR(30)`, DEFAULT 'pending', NOT NULL)
   - Audit columns (`is_active`, `is_visible`, `display_order`, `created_by`, `updated_by`, `deleted_by`, `created_at`, `updated_at`, `deleted_at`).


## Database setup and active proposals

For an empty database, apply `docs/database/01_schema_and_essential_seeds.sql` followed by `docs/database/02_views_and_triggers.sql`. The first script replaces existing tables and belongs only to fresh installations. The API reads the ten `vw_search_*` views through EF Core. The operator installs or updates their definitions before starting the API. Development demo records require explicit `Seed:Enabled=true`.

The clean-install baseline incorporates or supersedes migrations through `20261208_federated_identity_3fn_requirements.sql`. Apply the incremental migrations dated after that baseline. Do not replay earlier migrations on this schema. They refer to removed `users` and renamed columns or can restore obsolete schema objects.

For an existing database on the federated schema, apply the following scripts with `psql -X -v ON_ERROR_STOP=1` in order before deploying the API. Neither script requires running the clean-install schema.

1. `docs/database/migrations/20261211_01_active_proposal.sql` checks for duplicates and installs the partial unique index. A student may have one active project in `draft`, `pending`, `proposed`, `under_review`, `approved`, or `in_progress`. The preflight stops on a duplicate and reports a student ID. An operator must review the affected records before retrying. Archived, completed, rejected, and cancelled projects remain available as history. A conflicting concurrent proposal, resubmission, or reactivation returns HTTP 409 through the projects API.
2. `docs/database/migrations/20261211_02_search_views.sql` refreshes the ten search views, preserving dependent objects.

The audit interceptor uses PostgreSQL's parameterized, transaction-local `set_config` to attribute writes to the current application user. Search, deadline propagation, and application startup use no handwritten SQL.

Run the PostgreSQL integration tests against a disposable database with `RESIDENCY_TEST_POSTGRES` set to its connection string. The test role must be allowed to create temporary tables, views and a test schema.
