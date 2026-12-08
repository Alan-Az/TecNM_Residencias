using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Students;

namespace TecNM.Residency.Projects;

public interface IProjectQueryService
{
    Task<Result<ProjectResponseDto>> GetProjectByIdAsync(long id);
    Task<Result<ProjectResponseDto>> GetProjectByStudentIdAsync(long studentId);
    Task<Result<ProjectResponseDto>> GetMyCurrentProjectAsync();
    Task<Result<PaginatedResult<ProjectResponseDto>>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, long? careerId = null, bool includeCancelled = false, long? advisorId = null);
    Task<Result<byte[]>> ExportPdfAsync(string? status, string? search, string? sortBy, string? sortDir, bool includeInactive = false, long? careerId = null, bool includeCancelled = false, long? advisorId = null);
    Task<Result<byte[]>> GetProjectPdfAsync(long id);
    Task<Result<PaginatedResult<ProjectResponseDto>>> GetProjectsByStudentIdPagedAsync(long studentId, PaginationQuery query);
    Task<Result<PaginatedResult<ProjectResponseDto>>> GetMyProjectsPagedAsync(PaginationQuery query, bool includeInactive = false, bool includeCancelled = false);
    Task<Result<PaginatedResult<ProjectResponseDto>>> GetAdvisorProjectsPagedAsync(PaginationQuery query);
    Task<Result<List<ProjectOptionDto>>> GetOptionsAsync();
    Task<Result<bool>> CanAccessProjectAsync(long projectId);
}

public class ProjectQueryService : IProjectQueryService
{
    private readonly IProjectRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly AppDbContext _context;
    private readonly IAdvisorRepository _advisorRepository;

    public ProjectQueryService(
        IProjectRepository repository,
        ICurrentUserService currentUser,
        AppDbContext context,
        IAdvisorRepository advisorRepository)
    {
        _repository = repository;
        _currentUser = currentUser;
        _context = context;
        _advisorRepository = advisorRepository;
    }

    private bool IsStaff() =>
        _currentUser.IsInRole(UserRole.Admin) ||
        _currentUser.IsInRole(UserRole.Academic) ||
        _currentUser.IsInRole(UserRole.Vinculacion) ||
        _currentUser.IsInRole(UserRole.Director) ||
        _currentUser.IsInRole(UserRole.DepartmentHead) ||
        _currentUser.IsInRole(UserRole.CareerHead) ||
        _currentUser.IsInRole(UserRole.Coordinator);

    private bool IsGlobalStaff() =>
        _currentUser.IsInRole(UserRole.Admin) ||
        _currentUser.IsInRole(UserRole.Academic) ||
        _currentUser.IsInRole(UserRole.Vinculacion) ||
        _currentUser.IsInRole(UserRole.Director) ||
        _currentUser.IsInRole(UserRole.DepartmentHead);

    public async Task<Result<ProjectResponseDto>> GetProjectByIdAsync(long id)
    {
        var access = await CanAccessProjectAsync(id);
        if (!access.IsSuccess)
            return Result<ProjectResponseDto>.Failure(access.ErrorMessage!, access.StatusCode ?? 403);

        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("Anteproyecto no encontrado.", 404);

        return Result<ProjectResponseDto>.Success(ProjectService.MapToDto(project));
    }

    public async Task<Result<ProjectResponseDto>> GetProjectByStudentIdAsync(long studentId)
    {
        var project = await _repository.GetByStudentIdAsync(studentId);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("No se encontró ningún anteproyecto para este estudiante.", 404);

        return Result<ProjectResponseDto>.Success(ProjectService.MapToDto(project));
    }

    public async Task<Result<ProjectResponseDto>> GetMyCurrentProjectAsync()
    {
        if (!_currentUser.IsInRole(UserRole.Student))
            return Result<ProjectResponseDto>.Failure("Este recurso es exclusivo para estudiantes.", 403);

        var student = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
        if (student is null)
            return Result<ProjectResponseDto>.Failure("Este recurso es exclusivo para estudiantes.", 403);

        var project = await _repository.GetPrimaryProjectByStudentIdAsync(student.Id);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("No se encontró ningún anteproyecto o residencia registrada para tu cuenta.", 404);

        return Result<ProjectResponseDto>.Success(ProjectService.MapToDto(project));
    }

    public async Task<Result<PaginatedResult<ProjectResponseDto>>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, long? careerId = null, bool includeCancelled = false, long? advisorId = null)
    {
        if (_currentUser.IsInRole(UserRole.Student))
            return await GetMyProjectsPagedAsync(query, includeInactive, includeCancelled);

        if (_currentUser.IsInRole(UserRole.Admin) ||
            _currentUser.IsInRole(UserRole.Vinculacion) ||
            _currentUser.IsInRole(UserRole.DepartmentHead) ||
            _currentUser.IsInRole(UserRole.Director))
        {
            var pagedAll = await _repository.GetPagedAsync(query, status, includeInactive, careerId, includeCancelled, advisorId);
            return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(pagedAll));
        }

        if (_currentUser.IsInRole(UserRole.Advisor))
            return await GetAdvisorProjectsPagedAsync(query);

        var paged = await _repository.GetPagedAsync(query, status, includeInactive, careerId, includeCancelled, advisorId);
        return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(paged));
    }

    public async Task<Result<byte[]>> ExportPdfAsync(string? status, string? search, string? sortBy, string? sortDir, bool includeInactive = false, long? careerId = null, bool includeCancelled = false, long? advisorId = null)
    {
        if (!IsStaff())
            return Result<byte[]>.Failure("No tiene permisos para exportar anteproyectos.", 403);

        var projects = await _repository.GetAllForExportAsync(status, search, sortBy, sortDir, includeInactive, careerId, includeCancelled, advisorId);
        var definition = new PdfTableDefinition
        {
            Title = "Anteproyectos de Residencia Profesional - TecNM Campus Monclova",
            Headers = new List<string> { "ID", "Título", "Estudiante", "No. Control", "Asesor", "Estado", "Creado el" },
            Rows = projects.Select(p => new List<string>
            {
                p.Id.ToString(),
                p.Title,
                p.Student is null ? $"#{p.StudentId}" : $"{p.Student.FirstName} {p.Student.LastName}".Trim(),
                p.Student?.ControlNumber ?? string.Empty,
                p.Advisor?.FullName ?? string.Empty,
                p.Status.ToString(),
                p.CreatedAt.ToString("dd/MM/yyyy")
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    public async Task<Result<byte[]>> GetProjectPdfAsync(long id)
    {
        var access = await CanAccessProjectAsync(id);
        if (!access.IsSuccess)
            return Result<byte[]>.Failure(access.ErrorMessage!, access.StatusCode ?? 403);

        var project = await _repository.GetByIdAsync(id);
        if (project is null)
            return Result<byte[]>.Failure("Anteproyecto no encontrado.", 404);

        if (project.Status is not (ProjectStatus.Approved or ProjectStatus.InProgress))
            return Result<byte[]>.Failure("El anteproyecto no está aprobado o verificado para su realización; por lo tanto, aún no puede imprimirse.", 409);

        var studentName = project.Student is null
            ? string.Empty
            : $"{project.Student.FirstName} {project.Student.LastName}".Trim();

        var pdfData = new ProjectPdfData(
            studentName,
            project.Company?.Name ?? string.Empty,
            project.Company?.Rfc ?? string.Empty,
            project.Company?.Sector,
            project.Company?.Address,
            project.Company?.ContactName ?? string.Empty,
            project.Company?.ContactEmail ?? string.Empty,
            project.Company?.ContactPhone,
            project.Advisor?.FullName ?? string.Empty,
            project.Title,
            project.ProjectType,
            project.ProblemStatement,
            project.Justification,
            project.GeneralObjective,
            project.Objectives
                .Where(o => o.IsActive)
                .OrderBy(o => o.ObjectiveNumber)
                .Select(o => o.Description)
                .ToList()
        );

        return Result<byte[]>.Success(ProjectPdfService.GenerateProjectPdf(pdfData));
    }

    public async Task<Result<PaginatedResult<ProjectResponseDto>>> GetProjectsByStudentIdPagedAsync(long studentId, PaginationQuery query)
    {
        var paged = await _repository.GetPagedByStudentIdAsync(studentId, query);
        return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(paged));
    }

    public async Task<Result<PaginatedResult<ProjectResponseDto>>> GetMyProjectsPagedAsync(PaginationQuery query, bool includeInactive = false, bool includeCancelled = false)
    {
        if (IsStaff())
        {
            var all = await _repository.GetPagedAsync(query, "all", includeInactive, null, includeCancelled);
            return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(all));
        }

        if (!_currentUser.IsInRole(UserRole.Student))
            return Result<PaginatedResult<ProjectResponseDto>>.Failure("No se encontró un perfil de estudiante asociado a tu cuenta.", 404);

        var student = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
        if (student is null)
            return Result<PaginatedResult<ProjectResponseDto>>.Failure("No se encontró un perfil de estudiante asociado a tu cuenta.", 404);

        var paged = await _repository.GetPagedByStudentIdAsync(student.Id, query, includeInactive, includeCancelled);
        return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(paged));
    }

    public async Task<Result<PaginatedResult<ProjectResponseDto>>> GetAdvisorProjectsPagedAsync(PaginationQuery query)
    {
        if (_currentUser.IsInRole(UserRole.Advisor) || _currentUser.IsInRole(UserRole.CareerHead))
        {
            var advisor = await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
            if (advisor is not null)
            {
                var paged = await _repository.GetPagedByAdvisorIdAsync(advisor.Id, query);
                return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(paged));
            }
        }

        if (IsStaff())
        {
            var all = await _repository.GetPagedAsync(query, "all");
            return Result<PaginatedResult<ProjectResponseDto>>.Success(ProjectService.MapPaged(all));
        }

        return Result<PaginatedResult<ProjectResponseDto>>.Failure("No se encontró un perfil de asesor asociado a tu cuenta.", 404);
    }

    public async Task<Result<List<ProjectOptionDto>>> GetOptionsAsync()
    {
        long? studentId = null;
        long? advisorId = null;

        if (_currentUser.IsInRole(UserRole.Student))
        {
            var student = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
            if (student is null)
                return Result<List<ProjectOptionDto>>.Failure("No se encontró un perfil de estudiante asociado a tu cuenta.", 404);
            studentId = student.Id;
        }
        else if (_currentUser.IsInRole(UserRole.Advisor))
        {
            var advisor = await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
            if (advisor is null)
                return Result<List<ProjectOptionDto>>.Failure("No se encontró un perfil de asesor asociado a tu cuenta.", 404);
            advisorId = advisor.Id;
        }

        var projects = await _repository.GetOptionsAsync(studentId, advisorId);
        return Result<List<ProjectOptionDto>>.Success(
            projects.Select(p => new ProjectOptionDto { Id = p.Id, Title = p.Title }).ToList());
    }

    public async Task<Result<bool>> CanAccessProjectAsync(long projectId)
    {
        var project = await _repository.GetByIdAsync(projectId);
        if (project is null)
            return Result<bool>.Failure("Anteproyecto no encontrado.", 404);

        if (IsGlobalStaff())
            return Result<bool>.Success(true);

        if (_currentUser.IsInRole(UserRole.Student))
        {
            var student = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
            if ((student is not null && project.StudentId == student.Id) || (project.Student is not null && string.Equals(project.Student.Email, _currentUser.Email, StringComparison.OrdinalIgnoreCase)))
                return Result<bool>.Success(true);

            return Result<bool>.Failure("No tiene acceso a este anteproyecto.", 403);
        }

        if (_currentUser.IsInRole(UserRole.Advisor))
        {
            var advisor = await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
            if (advisor is not null)
            {
                if (project.AdvisorId == advisor.Id || (project.Advisor is not null && string.Equals(project.Advisor.Email, _currentUser.Email, StringComparison.OrdinalIgnoreCase)))
                    return Result<bool>.Success(true);

                var studentAdvisorId = project.Student?.AdvisorId;
                if (!studentAdvisorId.HasValue && project.StudentId > 0)
                    studentAdvisorId = (await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId))?.AdvisorId;

                if (studentAdvisorId.HasValue && studentAdvisorId.Value == advisor.Id)
                {
                    if (!project.AdvisorId.HasValue)
                    {
                        project.AdvisorId = advisor.Id;
                        project.UpdatedAt = DateTime.UtcNow;
                        await _repository.UpdateAsync(project);
                    }
                    return Result<bool>.Success(true);
                }
            }

            return Result<bool>.Failure("No tiene acceso a este anteproyecto.", 403);
        }

        if (_currentUser.IsInRole(UserRole.CareerHead))
        {
            var advisor = await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
            if (advisor is not null)
            {
                if (project.AdvisorId == advisor.Id || (project.Advisor is not null && string.Equals(project.Advisor.Email, _currentUser.Email, StringComparison.OrdinalIgnoreCase)))
                    return Result<bool>.Success(true);

                var studentAdvisorId = project.Student?.AdvisorId;
                if (!studentAdvisorId.HasValue && project.StudentId > 0)
                    studentAdvisorId = (await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId))?.AdvisorId;

                if (studentAdvisorId.HasValue && studentAdvisorId.Value == advisor.Id)
                    return Result<bool>.Success(true);
            }

            var careerId = project.Student?.CareerId ?? (await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId))?.CareerId;
            if (_currentUser.CareerId.HasValue && careerId.HasValue && careerId.Value == _currentUser.CareerId.Value)
                return Result<bool>.Success(true);

            return Result<bool>.Failure("No tiene acceso a este anteproyecto de otra carrera.", 403);
        }

        if (_currentUser.IsInRole(UserRole.Coordinator))
        {
            var careerId = project.Student?.CareerId ?? (await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId))?.CareerId;
            if (careerId.HasValue && _currentUser.CareerIds.Contains(careerId.Value))
                return Result<bool>.Success(true);

            return Result<bool>.Failure("No tiene acceso a este anteproyecto de otra carrera.", 403);
        }

        return Result<bool>.Failure("No autorizado.", 403);
    }
}
