using System.Text.Json;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Companies;
using TecNM.Residency.Documents;
using TecNM.Residency.Evaluations;
using TecNM.Residency.Students;

namespace TecNM.Residency.Projects;

public class ProjectService : IProjectService
{
    private readonly IProjectRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly AppDbContext _context;
    private readonly IAdvisorRepository _advisorRepository;
    private readonly ICompanyRepository _companyRepository;
    private readonly IDocumentRepository _documentRepository;
    private readonly IProjectQueryService _queryService;
    private readonly IProjectAccreditationService _accreditationService;

    public ProjectService(
        IProjectRepository repository,
        ICurrentUserService currentUser,
        AppDbContext context,
        IAdvisorRepository advisorRepository,
        ICompanyRepository companyRepository,
        IDocumentRepository documentRepository,
        IProjectQueryService? queryService = null,
        IProjectAccreditationService? accreditationService = null)
    {
        _repository = repository;
        _currentUser = currentUser;
        _context = context;
        _advisorRepository = advisorRepository;
        _companyRepository = companyRepository;
        _documentRepository = documentRepository;
        _queryService = queryService ?? new ProjectQueryService(repository, currentUser, context, advisorRepository);
        _accreditationService = accreditationService ?? new ProjectAccreditationService(repository, currentUser, context, advisorRepository, companyRepository, documentRepository);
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

    private async Task<Student?> GetSessionStudentAsync()
    {
        if (!_currentUser.IsInRole(UserRole.Student)) return null;
        return await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
    }

    private async Task<Advisor?> GetSessionAdvisorAsync()
    {
        if (!_currentUser.IsInRole(UserRole.Advisor) && !_currentUser.IsInRole(UserRole.CareerHead)) return null;
        return await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
    }

    public async Task<Result<ProjectResponseDto>> CreateProjectAsync(CreateProjectDto dto)
    {
        if (dto is null)
            return Result<ProjectResponseDto>.Failure("El anteproyecto no puede ser nulo.");

        if (string.IsNullOrWhiteSpace(dto.Title))
            return Result<ProjectResponseDto>.Failure("El título del anteproyecto es obligatorio.");

        if (string.IsNullOrWhiteSpace(dto.ProblemStatement))
            return Result<ProjectResponseDto>.Failure("El planteamiento del problema es obligatorio.");

        if (string.IsNullOrWhiteSpace(dto.Justification))
            return Result<ProjectResponseDto>.Failure("La justificación es obligatoria.");

        if (string.IsNullOrWhiteSpace(dto.GeneralObjective))
            return Result<ProjectResponseDto>.Failure("El objetivo general es obligatorio.");

        if (dto.CompanyId <= 0)
            return Result<ProjectResponseDto>.Failure("Debe seleccionar una empresa receptora vinculada obligatoriamente al anteproyecto.");

        var company = await _companyRepository.GetByIdAsync(dto.CompanyId);
        if (company is null)
            return Result<ProjectResponseDto>.Failure("La empresa receptora seleccionada no existe o no está registrada.");

        // Resolver la atribución del anteproyecto desde la sesión activa.
        long studentId;
        long? advisorId = null;
        Student? targetStudent = null;

        if (_currentUser.IsInRole(UserRole.Student))
        {
            targetStudent = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
            if (targetStudent is null)
                return Result<ProjectResponseDto>.Failure("No se encontró un perfil de estudiante asociado a tu cuenta.", 403);

            studentId = targetStudent.Id;
        }
        else if (_currentUser.IsInRole(UserRole.Admin))
        {
            if (!dto.StudentId.HasValue || dto.StudentId.Value <= 0)
                return Result<ProjectResponseDto>.Failure("Los administradores no pueden registrar anteproyectos a nombre propio. Debe seleccionar obligatoriamente al estudiante destinatario.");

            targetStudent = await _context.FindAccessibleStudentByIdAsync(_currentUser, dto.StudentId.Value);
            if (targetStudent is null)
                return Result<ProjectResponseDto>.Failure("El estudiante especificado no existe o no está registrado en el sistema.", 404);

            studentId = targetStudent.Id;
        }
        else
        {
            return Result<ProjectResponseDto>.Failure("No tiene permisos para registrar anteproyectos. Esta acción solo la realizan los estudiantes o el Administrador asignado a un residente.", 403);
        }

        if (targetStudent.RequirementStatuses.Count > 0)
        {
            var pendingRequirements = new List<string>();
            if (!targetStudent.HasComplementaryActivities) pendingRequirements.Add("Actividades Complementarias");
            if (!targetStudent.HasSocialService) pendingRequirements.Add("Servicio Social");
            if (!targetStudent.HasSpecialRequirements) pendingRequirements.Add("Especiales");
            if (!targetStudent.HasRequiredSemester) pendingRequirements.Add("Semestre requerido");
            if (pendingRequirements.Count > 0)
                return Result<ProjectResponseDto>.Failure(
                    $"El estudiante tiene requisitos de elegibilidad pendientes ({string.Join(", ", pendingRequirements)}) y no puede registrar un anteproyecto.",
                    403);
        }

        // Regla de negocio: El anteproyecto se puede crear sin un asesor asignado previamente.
        long? targetAdvisorId = dto.AdvisorId > 0 ? dto.AdvisorId : targetStudent?.AdvisorId;
        if (targetAdvisorId.HasValue && targetAdvisorId.Value > 0)
        {
            var assignedAdvisor = await _advisorRepository.GetByIdAsync(targetAdvisorId.Value);
            if (assignedAdvisor is null)
                return Result<ProjectResponseDto>.Failure("El asesor asignado especificado no existe o no está registrado.", 404);

            advisorId = assignedAdvisor.Id;
        }

        // Regla de negocio: un estudiante solo puede tener un proyecto vigente a la vez.
        var activeProject = await _repository.GetActiveByStudentIdAsync(studentId);
        if (activeProject is not null)
            return Result<ProjectResponseDto>.Failure(
                $"Ya cuentas con un anteproyecto vigente (#{activeProject.Id} — {activeProject.Title}). No puedes registrar una nueva solicitud hasta que sea dictaminado o cancelado.",
                409);

        var project = new Project
        {
            StudentId = studentId,
            AdvisorId = advisorId,
            CompanyId = dto.CompanyId,
            Title = dto.Title.Trim(),
            ProjectType = dto.ProjectType?.Trim(),
            ProblemStatement = dto.ProblemStatement.Trim(),
            Justification = dto.Justification.Trim(),
            GeneralObjective = dto.GeneralObjective.Trim(),
            Status = ProjectStatus.Draft,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        var normalizedObjs = dto.GetNormalizedObjectives();
        if (normalizedObjs.Count > 0)
        {
            int number = 1;
            foreach (var objText in normalizedObjs)
            {
                project.Objectives.Add(new ProjectObjective
                {
                    ObjectiveNumber = number++,
                    Description = objText,
                    Status = "pending",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        var created = await _repository.CreateAsync(project);
        return Result<ProjectResponseDto>.Success(MapToDto(created));
    }

    public async Task<Result<ProjectResponseDto>> UpdateProjectAsync(long id, UpdateProjectDto dto)
    {
        var access = await CanAccessProjectAsync(id);
        if (!access.IsSuccess)
            return Result<ProjectResponseDto>.Failure(access.ErrorMessage!, access.StatusCode ?? 403);

        if (!IsStaff() && !_currentUser.IsInRole(UserRole.Student))
            return Result<ProjectResponseDto>.Failure("No tiene permisos para editar este anteproyecto.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project is null)
            return Result<ProjectResponseDto>.Failure("Anteproyecto no encontrado.", 404);

        // Los anteproyectos aprobados, en progreso, completados o cancelados no se pueden modificar.
        if (project.Status is ProjectStatus.Approved or ProjectStatus.InProgress or ProjectStatus.Completed or ProjectStatus.Cancelled)
            return Result<ProjectResponseDto>.Failure("No se pueden modificar anteproyectos aprobados, en progreso, completados o cancelados.", 400);

        // Los estudiantes solo pueden editar mientras el anteproyecto es borrador o fue devuelto con correcciones.
        if (!IsStaff() && project.Status is not (ProjectStatus.Draft or ProjectStatus.Rejected))
            return Result<ProjectResponseDto>.Failure("Solo puedes editar anteproyectos en estado de borrador. Envíalo a revisión para que la División lo dictamine.", 403);

        if (string.IsNullOrWhiteSpace(dto.Title))
            return Result<ProjectResponseDto>.Failure("El título del proyecto es obligatorio.");
        if (string.IsNullOrWhiteSpace(dto.ProblemStatement))
            return Result<ProjectResponseDto>.Failure("El planteamiento del problema es obligatorio.");
        if (string.IsNullOrWhiteSpace(dto.Justification))
            return Result<ProjectResponseDto>.Failure("La justificación es obligatoria.");
        if (string.IsNullOrWhiteSpace(dto.GeneralObjective))
            return Result<ProjectResponseDto>.Failure("El objetivo general es obligatorio.");

        project.Title = dto.Title.Trim();
        project.ProjectType = dto.ProjectType?.Trim();
        project.ProblemStatement = dto.ProblemStatement.Trim();
        project.Justification = dto.Justification.Trim();
        project.GeneralObjective = dto.GeneralObjective.Trim();
        if (dto.CompanyId.HasValue && dto.CompanyId.Value > 0)
        {
            project.CompanyId = dto.CompanyId.Value;
        }
        if (dto.AdvisorId.HasValue)
        {
            project.AdvisorId = dto.AdvisorId.Value > 0 ? dto.AdvisorId.Value : null;
        }
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        // Solo actualizar objetivos si fueron proporcionados explícitamente en el payload
        bool hasObjectivesInPayload = (dto.SpecificObjectives != null && dto.SpecificObjectives.Count > 0) ||
                                      (dto.Objectives.HasValue && dto.Objectives.Value.ValueKind == JsonValueKind.Array);

        if (hasObjectivesInPayload)
        {
            project.Objectives.Clear();
            var updateObjs = dto.GetNormalizedObjectives();
            if (updateObjs.Count > 0)
            {
                int number = 1;
                foreach (var objText in updateObjs)
                {
                    project.Objectives.Add(new ProjectObjective
                    {
                        ProjectId = project.Id,
                        ObjectiveNumber = number++,
                        Description = objText,
                        Status = "pending",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
            }

            await _repository.UpdateWithObjectivesAsync(project);
        }
        else
        {
            await _repository.UpdateAsync(project);
        }

        return Result<ProjectResponseDto>.Success(MapToDto(project));
    }

    public async Task<Result<ProjectResponseDto>> SendToReviewAsync(long id)
    {
        var access = await CanAccessProjectAsync(id);
        if (!access.IsSuccess)
            return Result<ProjectResponseDto>.Failure(access.ErrorMessage!, access.StatusCode ?? 403);

        if (!IsStaff() && !_currentUser.IsInRole(UserRole.Student))
            return Result<ProjectResponseDto>.Failure("No tiene permisos para enviar este anteproyecto a revisión.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project is null)
            return Result<ProjectResponseDto>.Failure("Anteproyecto no encontrado.", 404);

        if (project.Status is not (ProjectStatus.Draft or ProjectStatus.Rejected))
            return Result<ProjectResponseDto>.Failure("Solo se pueden enviar a revisión anteproyectos en estado de borrador o devueltos con correcciones.", 400);

        bool wasRejected = project.Status == ProjectStatus.Rejected;
        project.Status = ProjectStatus.UnderReview;
        if (wasRejected)
        {
            project.ReviewComments = !string.IsNullOrWhiteSpace(project.ReviewComments)
                ? $"[Observaciones atendidas por el estudiante]:\n{project.ReviewComments}"
                : "Observaciones atendidas por el estudiante. Pendiente de dictamen.";
        }
        project.UpdatedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(project);

        // Asegurar que la solicitud oficial quede registrada y confirmada en el expediente
        var activeDocs = await _documentRepository.GetActiveByProjectIdAsync(project.Id);
        var existingSolicitud = activeDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Solicitud, StringComparison.OrdinalIgnoreCase));
        if (existingSolicitud == null)
        {
            await _documentRepository.AddAsync(new Document
            {
                ProjectId = project.Id,
                DocumentType = DocumentType.Solicitud,
                FileName = $"Solicitud_Anteproyecto_{project.Id}.pdf",
                FilePath = $"uploads/generated/solicitud_{project.Id}.pdf",
                FileSize = 125_000,
                ContentType = "application/pdf",
                Status = DocumentStatus.Approved,
                IsActive = true,
                IsVisible = true,
                DisplayOrder = 1,
                UploadedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.Email
            });
            await _documentRepository.SaveChangesAsync();
        }
        else if (existingSolicitud.Status != DocumentStatus.Approved)
        {
            existingSolicitud.Status = DocumentStatus.Approved;
            existingSolicitud.UpdatedAt = DateTime.UtcNow;
            await _documentRepository.UpdateAsync(existingSolicitud);
            await _documentRepository.SaveChangesAsync();
        }

        return Result<ProjectResponseDto>.Success(MapToDto(project));
    }

    public Task<Result<ProjectResponseDto>> GetProjectByIdAsync(long id) =>
        _queryService.GetProjectByIdAsync(id);

    public Task<Result<ProjectResponseDto>> GetProjectByStudentIdAsync(long studentId) =>
        _queryService.GetProjectByStudentIdAsync(studentId);

    public Task<Result<ProjectResponseDto>> GetMyCurrentProjectAsync() =>
        _queryService.GetMyCurrentProjectAsync();

    public Task<Result<PaginatedResult<ProjectResponseDto>>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, long? careerId = null, bool includeCancelled = false, long? advisorId = null) =>
        _queryService.GetPagedAsync(query, status, includeInactive, careerId, includeCancelled, advisorId);

    public Task<Result<byte[]>> ExportPdfAsync(string? status, string? search, string? sortBy, string? sortDir, bool includeInactive = false, long? careerId = null, bool includeCancelled = false, long? advisorId = null) =>
        _queryService.ExportPdfAsync(status, search, sortBy, sortDir, includeInactive, careerId, includeCancelled, advisorId);

    public Task<Result<byte[]>> GetProjectPdfAsync(long id) =>
        _queryService.GetProjectPdfAsync(id);

    public Task<Result<PaginatedResult<ProjectResponseDto>>> GetProjectsByStudentIdPagedAsync(long studentId, PaginationQuery query) =>
        _queryService.GetProjectsByStudentIdPagedAsync(studentId, query);

    public Task<Result<PaginatedResult<ProjectResponseDto>>> GetMyProjectsPagedAsync(PaginationQuery query, bool includeInactive = false, bool includeCancelled = false) =>
        _queryService.GetMyProjectsPagedAsync(query, includeInactive, includeCancelled);

    public Task<Result<PaginatedResult<ProjectResponseDto>>> GetAdvisorProjectsPagedAsync(PaginationQuery query) =>
        _queryService.GetAdvisorProjectsPagedAsync(query);

    public Task<Result<List<ProjectOptionDto>>> GetOptionsAsync() =>
        _queryService.GetOptionsAsync();

    public Task<Result<bool>> CanAccessProjectAsync(long projectId) =>
        _queryService.CanAccessProjectAsync(projectId);

    public async Task<Result<ProjectResponseDto>> UpdateStatusAsync(long id, UpdateProjectStatusDto dto)
    {
        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("Anteproyecto no encontrado.", 404);

        if (_currentUser.Role != UserRole.CareerHead && !_currentUser.IsInRole(UserRole.CareerHead) && _currentUser.Role != UserRole.Admin && !_currentUser.IsInRole(UserRole.Admin))
        {
            return Result<ProjectResponseDto>.Failure("Únicamente el Jefe de Carrera puede dictaminar y validar anteproyectos.", 403);
        }

        if (_currentUser.IsInRole(UserRole.CareerHead) && !_currentUser.IsInRole(UserRole.Admin))
        {
            if (_currentUser.CareerId.HasValue && project.Student != null && project.Student.CareerId != _currentUser.CareerId.Value)
            {
                return Result<ProjectResponseDto>.Failure("No tiene permisos para dictaminar anteproyectos de otra carrera.", 403);
            }
        }

        if (project.Status == ProjectStatus.Completed)
            return Result<ProjectResponseDto>.Failure("El proyecto ya se encuentra completado y no se puede modificar su dictamen.", 400);

        if (project.Status == ProjectStatus.Cancelled)
            return Result<ProjectResponseDto>.Failure("El proyecto está cancelado y no se puede modificar su dictamen.", 400);

        if (!Enum.TryParse<ProjectStatus>(dto.Status, true, out var newStatus))
        {
            // Try mapping legacy, snake_case or Spanish strings
            newStatus = (dto.Status ?? "").ToLowerInvariant() switch
            {
                "approved" or "aprobado" => ProjectStatus.Approved,
                "rejected" or "rechazado" => ProjectStatus.Rejected,
                "under_review" or "underreview" or "en revision" or "en revisión" => ProjectStatus.UnderReview,
                "draft" or "borrador" => ProjectStatus.Draft,
                "pending" or "pendiente" => ProjectStatus.Pending,
                "proposed" or "propuesto" => ProjectStatus.Proposed,
                "in_progress" or "inprogress" or "en progreso" => ProjectStatus.InProgress,
                "completed" or "completado" => ProjectStatus.Completed,
                "cancelled" or "cancelado" => ProjectStatus.Cancelled,
                _ => (ProjectStatus)(-1)
            };

            if ((int)newStatus == -1)
                return Result<ProjectResponseDto>.Failure($"Estado '{dto.Status}' no es válido.");
        }

        // La División no puede dictaminar un anteproyecto que sigue en borrador (no enviado a revisión), salvo para pasarlo a revisión.
        if (project.Status == ProjectStatus.Draft && newStatus != ProjectStatus.UnderReview)
            return Result<ProjectResponseDto>.Failure("El anteproyecto está en borrador. Debe enviarse a revisión antes de ser dictaminado.", 400);

        // Permitir desaprobar o pasar a Rejected o UnderReview desde Approved, InProgress, Completed, Rejected o Draft
        if ((project.Status is ProjectStatus.Approved or ProjectStatus.InProgress or ProjectStatus.Completed or ProjectStatus.Rejected or ProjectStatus.Draft) && (newStatus is ProjectStatus.Rejected or ProjectStatus.UnderReview))
        {
            if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.CareerHead) && !_currentUser.IsInRole(UserRole.Coordinator))
            {
                return Result<ProjectResponseDto>.Failure("Solo el Administrador, Jefe de Carrera o Coordinador pueden modificar el estado del anteproyecto a revisión u observaciones.", 403);
            }
        }
        else if (project.Status == ProjectStatus.InProgress && newStatus is ProjectStatus.Draft or ProjectStatus.Pending or ProjectStatus.Approved)
        {
            return Result<ProjectResponseDto>.Failure("Un proyecto en progreso no puede ser retornado a borrador ni re-aprobado directamente.", 400);
        }

        if (newStatus == ProjectStatus.Approved)
        {
            if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.CareerHead))
            {
                return Result<ProjectResponseDto>.Failure("Solo el Administrador y el Jefe de Carrera tienen permiso para aprobar anteproyectos.", 403);
            }

            // Validar existencia de Carta de Aceptación o constancia de acreditación
            var activeDocs = await _documentRepository.GetActiveByProjectIdAsync(project.Id);
            var docTypes = activeDocs.Select(d => (d.DocumentType ?? "").ToLowerInvariant()).ToHashSet();

            bool isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";
            bool hasAcceptanceLetter = docTypes.Contains(DocumentType.CartaAceptacion.ToLowerInvariant()) ||
                                      docTypes.Contains(DocumentType.CartaAprobacion.ToLowerInvariant());

            if (isAccreditation)
            {
                hasAcceptanceLetter = hasAcceptanceLetter || docTypes.Contains(DocumentType.ConstanciaAcreditacion.ToLowerInvariant());
            }

            if (!hasAcceptanceLetter)
            {
                return Result<ProjectResponseDto>.Failure("No se puede aprobar el anteproyecto sin contar con la Carta de Aceptación oficial (o constancia de acreditación en proyectos especiales) registrada en el sistema.", 400);
            }

            // Auto-aprobar documentos de aceptación o constancia al dictaminar anteproyecto
            var acceptanceDocs = activeDocs.Where(d =>
                d.DocumentType.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase) ||
                d.DocumentType.Equals(DocumentType.CartaAprobacion, StringComparison.OrdinalIgnoreCase) ||
                (isAccreditation && d.DocumentType.Equals(DocumentType.ConstanciaAcreditacion, StringComparison.OrdinalIgnoreCase))
            ).ToList();

            foreach (var doc in acceptanceDocs)
            {
                if (!string.Equals(doc.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase))
                {
                    doc.Status = DocumentStatus.Approved;
                    doc.UpdatedAt = DateTime.UtcNow;
                    doc.UpdatedBy = _currentUser.Email;
                    await _documentRepository.UpdateAsync(doc);
                }
            }
        }

        project.Status = newStatus;
        if (dto.Comments != null)
        {
            project.ReviewComments = dto.Comments.Trim();
        }
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        await _repository.UpdateAsync(project);
        return Result<ProjectResponseDto>.Success(MapToDto(project));
    }

    public async Task<Result<ProjectResponseDto>> CancelProjectAsync(long id)
    {
        var access = await CanAccessProjectAsync(id);
        if (!access.IsSuccess)
            return Result<ProjectResponseDto>.Failure(access.ErrorMessage!, access.StatusCode ?? 403);

        if (!IsStaff() && !_currentUser.IsInRole(UserRole.Student))
            return Result<ProjectResponseDto>.Failure("No tiene permisos para cancelar este anteproyecto.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project is null)
            return Result<ProjectResponseDto>.Failure("Anteproyecto no encontrado.", 404);

        // Regla institucional: Los estudiantes solo pueden cancelar su solicitud antes de que sea aprobada (Borrador, En Revisión o Rechazado).
        // Una vez aprobado, en curso o concluido, la baja requiere autorización y gestión de la División Académica (Staff).
        if (!IsStaff())
        {
            if (project.Status is ProjectStatus.Approved or ProjectStatus.InProgress or ProjectStatus.Completed)
            {
                return Result<ProjectResponseDto>.Failure(
                    "No puedes cancelar una solicitud de residencia que ya ha sido aprobada o está en curso. Para tramitar una baja, comunícate con la División de Estudios Profesionales.",
                    403
                );
            }

            var student = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
            if (student is null)
                return Result<ProjectResponseDto>.Failure("No se encontró un perfil de estudiante asociado a tu cuenta.", 404);
        }

        var cancellableStatuses = new[]
        {
            ProjectStatus.Draft,
            ProjectStatus.Pending,
            ProjectStatus.Proposed,
            ProjectStatus.UnderReview,
            ProjectStatus.Approved,
            ProjectStatus.InProgress,
            ProjectStatus.Rejected
        };

        if (!cancellableStatuses.Contains(project.Status))
            return Result<ProjectResponseDto>.Failure("Solo se pueden cancelar solicitudes vigentes o con observaciones.", 400);

        project.Status = ProjectStatus.Cancelled;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        await _repository.UpdateAsync(project);
        return Result<ProjectResponseDto>.Success(MapToDto(project));
    }

    public async Task<Result<bool>> SoftDeleteAsync(long id)
    {
        if (!_currentUser.IsInRole(UserRole.Admin))
            return Result<bool>.Failure("Solo el Administrador puede dar de baja lógica anteproyectos.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<bool>.Failure("Anteproyecto no encontrado.", 404);

        project.IsActive = false;
        project.Status = ProjectStatus.Cancelled;
        project.DeletedAt = DateTime.UtcNow;
        project.DeletedBy = _currentUser.Email;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        await _repository.UpdateAsync(project);

        // Reiniciar el proceso del alumno: desvincular asesor si coincide y soft-delete de documentos del proyecto
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId);
        if (student != null && student.AdvisorId == project.AdvisorId)
        {
            student.AdvisorId = null;
            student.AdvisorAssignedAt = null;
            _context.Students.Update(student);
            await _context.SaveChangesAsync();
        }

        try
        {
            var docs = await _documentRepository.GetPagedByProjectIdAsync(project.Id, new PaginationQuery { PageNumber = 1, PageSize = 100 });
            if (docs?.Items != null)
            {
                foreach (var doc in docs.Items.Where(d => d.IsActive))
                {
                    doc.IsActive = false;
                    doc.DeletedAt = DateTime.UtcNow;
                    doc.DeletedBy = _currentUser.Email;
                    await _documentRepository.UpdateAsync(doc);
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ProjectService] Error al limpiar documentos tras cancelar anteproyecto {id}: {ex.Message}");
        }

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ActivateAsync(long id)
    {
        if (!_currentUser.IsInRole(UserRole.Admin))
            return Result<bool>.Failure("Solo el Administrador puede reactivar un anteproyecto cancelado o inactivo.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<bool>.Failure("Anteproyecto no encontrado.", 404);

        project.IsActive = true;
        project.DeletedAt = null;
        project.DeletedBy = null;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        // Al reactivar un anteproyecto cancelado, se revierte a "pendiente de revisión".
        if (project.Status == ProjectStatus.Cancelled)
            project.Status = ProjectStatus.Pending;

        await _repository.UpdateAsync(project);
        return Result<bool>.Success(true);
    }

    public async Task<Result<ProjectResponseDto>> ResetToDraftAsync(long id)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.CareerHead) && !_currentUser.IsInRole(UserRole.Coordinator))
            return Result<ProjectResponseDto>.Failure("Solo el Administrador, Jefe de Carrera o Coordinador pueden regresar un anteproyecto a revisión.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("Anteproyecto no encontrado.", 404);

        project.Status = ProjectStatus.UnderReview;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        await _repository.UpdateAsync(project);
        return Result<ProjectResponseDto>.Success(MapToDto(project));
    }

    internal static PaginatedResult<ProjectResponseDto> MapPaged(PaginatedResult<Project> paged)
    {
        var dtos = paged.Items.Select(MapToDto);
        return PaginatedResult<ProjectResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    internal static ProjectResponseDto MapToDto(Project p)
    {
        var objectives = p.Objectives
            .Where(o => o.IsActive)
            .OrderBy(o => o.ObjectiveNumber)
            .Select(o => new ProjectObjectiveDto(
                o.Id,
                o.ObjectiveNumber,
                o.Description,
                o.Status,
                o.Notes
            ))
            .ToList();

        var studentName = p.Student is null
            ? $"Estudiante #{p.StudentId}"
            : $"{p.Student.FirstName} {p.Student.LastName}".Trim();
        var studentControlNumber = p.Student?.ControlNumber ?? string.Empty;
        var studentEmail = p.Student?.Email ?? string.Empty;
        var advisorName = p.Advisor?.FullName ?? string.Empty;
        var companyName = p.Company?.Name ?? string.Empty;

        var isCompleted = p.Status == ProjectStatus.Completed;
        var isReadOnly = p.Status is ProjectStatus.Completed
            or ProjectStatus.Cancelled
            or ProjectStatus.Rejected
            or ProjectStatus.Pending
            or ProjectStatus.Proposed
            or ProjectStatus.UnderReview;
        var canManageActivities = p.Status is ProjectStatus.Approved or ProjectStatus.InProgress;
        var canUploadDocuments = p.Status is ProjectStatus.Approved or ProjectStatus.InProgress;
        var careerId = p.Student?.CareerId;
        var careerName = careerId switch
        {
            1 => "Ing. Informática",
            2 => "Ing. Industrial",
            3 => "Ing. Mecatrónica",
            4 => "Ing. en Energías Renovables",
            5 => "Ing. Electrónica",
            6 => "Ing. en Gestión Empresarial",
            7 => "Ing. Mecánica",
            _ => null
        };

        return new ProjectResponseDto(
            p.Id,
            p.StudentId,
            p.AdvisorId,
            p.CompanyId,
            companyName,
            p.Title,
            p.ProjectType,
            p.ProblemStatement,
            p.Justification,
            p.GeneralObjective,
            p.Status.ToString().ToLowerInvariant(),
            p.StartDate,
            p.EndDate,
            p.IsActive,
            p.CreatedAt,
            objectives,
            studentName,
            studentControlNumber,
            studentEmail,
            advisorName,
            p.IsVisible,
            p.DisplayOrder,
            p.UpdatedAt,
            p.CreatedBy,
            p.UpdatedBy,
            p.DeletedBy,
            p.DeletedAt,
            isCompleted,
            isReadOnly,
            canManageActivities,
            canUploadDocuments,
            p.ReviewComments,
            careerId,
            careerName,
            p.AdvisorAssignedStudentsCount,
            p.AlphabeticalIndex
        );
    }

    public Task<Result<ProjectResponseDto>> CreateAccreditationProjectAsync(CreateAccreditationDto dto, string uploadsRootPath) =>
        _accreditationService.CreateAccreditationProjectAsync(dto, uploadsRootPath);

    public Task<Result<ProjectResponseDto>> ReviewAccreditationAsync(long id, ReviewAccreditationDto dto) =>
        _accreditationService.ReviewAccreditationAsync(id, dto);

    public Task<Result<ProjectResponseDto>> ResubmitAccreditationAsync(long id, ResubmitAccreditationDto dto, string uploadsRootPath) =>
        _accreditationService.ResubmitAccreditationAsync(id, dto, uploadsRootPath);
}
