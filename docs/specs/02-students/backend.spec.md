# 02 - Students Domain Specification (Backend C# .NET 10 + EF Core 10)

Module: `src/backend/Modules/Students/`
Domain: Student Registration, Profile & Academic Management  
Tech Stack: **C# .NET 10** (ASP.NET Core Web API), **Entity Framework Core 10**, **PostgreSQL 19**

---

## 1. Colocated Files (Vertical Slice C#)

- `src/backend/Modules/Students/StudentsController.cs`
- `src/backend/Modules/Students/StudentService.cs`
- `src/backend/Modules/Students/CreateStudentDto.cs`
- `src/backend/Modules/Students/UpdateStudentDto.cs`
- `src/backend/Modules/Students/StudentResponseDto.cs`
- `src/backend/Modules/Students/StudentConfiguration.cs` (EF Core `IEntityTypeConfiguration<Student>`)
- `src/backend/Modules/Students/Student.cs`

---

## 2. API Endpoints

### 2.1 List Students
- **Endpoint**: `GET /api/v1/students`
- **Controller Action**: `[HttpGet] public async Task<ActionResult<IEnumerable<StudentResponseDto>>> GetAll()`

### 2.2 Create Student
- **Endpoint**: `POST /api/v1/students`
- **Request Body (`CreateStudentDto`)**:
  ```json
  {
    "controlNumber": "20680123",
    "firstName": "Juan",
    "lastName": "Pérez López",
    "careerId": 1,
    "email": "20680123@cdserdan.tecnm.mx",
    "gpa": 92.5
  }
  ```

### 2.3 Soft-Delete Student (Deactivate)
- **Endpoint**: `DELETE /api/v1/students/{id}`
- **Behavior**: Sets `IsActive = false`, `DeletedAt = DateTime.UtcNow`, `DeletedBy = currentUserId` via EF Core.

### 2.4 Reactivate Student
- **Endpoint**: `PATCH /api/v1/students/{id}/activate`
- **Behavior**: Sets `IsActive = true`, `DeletedAt = null`, `DeletedBy = null` via EF Core.

---

## 3. Business Rules & EF Core PostgreSQL 19 Mapping

1. **Protocol (`IsActive`)**: `IsActive` must never appear in `UpdateStudentDto`. State toggling is handled exclusively via `DELETE` and `PATCH /activate`.
2. **Database Schema (PostgreSQL 19 `students` table)**:
   - `id` (`BIGINT`, PK, identity-generated)
   - `login_control_user_id` (`UUID`, nullable, unique when present; logical cross-database reference, no FK)
   - `email` (`VARCHAR(150)`, unique, NOT NULL)
   - `control_number` (`VARCHAR(20)`, unique, NOT NULL)
   - `first_name`, `last_name_1`, `last_name_2`, `career_id`, `academic_period_id`, `advisor_id`, `gpa` and presentation letter/deadline fields.
   - Audit columns (`is_active`, `is_visible`, `display_order`, `created_by`, `updated_by`, `deleted_by`, `created_at`, `updated_at`, `deleted_at`).

### 3.1 External eligibility checks

`POST /api/v1/students/{id}/sync-requirements` checks `SOCIAL_SERVICE`, `COMPLEMENTARY_ACTIVITIES`, `NO_SPECIAL_COURSES` and `REQUIRED_SEMESTER` through `ExternalRequirementsService`. Each module uses an optional `BaseUrl` and `ApiKey` under `ExternalModules`; Compose maps these to the `EXTERNAL_*` settings in `.env.example`. Responses use `{ "met": boolean, "updatedAt": "ISO-8601 or null" }` and Bearer authentication. A missing setting, HTTP error, timeout or network failure keeps the latest locally recorded value. Automated tests use an in-memory HTTP handler and must not call institutional services.
