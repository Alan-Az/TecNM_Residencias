using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Documents;
using TecNM.Residency.Notifications;
using TecNM.Residency.Projects;

namespace TecNM.Residency.Evaluations;

public class EvaluationService : IEvaluationService
{
    private readonly IEvaluationRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IAdvisorRepository _advisorRepository;
    private readonly IProjectRepository _projectRepository;
    private readonly INotificationService _notificationService;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly AppDbContext _context;

    public EvaluationService(
        IEvaluationRepository repository,
        ICurrentUserService currentUser,
        IAdvisorRepository advisorRepository,
        IProjectRepository projectRepository,
        INotificationService notificationService,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService,
        AppDbContext context)
    {
        _repository = repository;
        _currentUser = currentUser;
        _advisorRepository = advisorRepository;
        _projectRepository = projectRepository;
        _notificationService = notificationService;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
        _context = context;
    }

    private async Task<long?> GetSessionAdvisorIdAsync()
    {
        if (!_currentUser.IsInRole(UserRole.Advisor) && !_currentUser.IsInRole(UserRole.CareerHead)) return null;
        var advisor = await _advisorRepository.GetByUserIdAsync(_currentUser.UserId);
        return advisor?.Id;
    }

    private bool IsStaff() =>
        _currentUser.IsInRole(UserRole.Admin) ||
        _currentUser.IsInRole(UserRole.Academic) ||
        _currentUser.IsInRole(UserRole.Vinculacion) ||
        _currentUser.IsInRole(UserRole.Director) ||
        _currentUser.IsInRole(UserRole.DepartmentHead) ||
        _currentUser.IsInRole(UserRole.CareerHead) ||
        _currentUser.IsInRole(UserRole.Coordinator);

    private bool IsAuthorizedForTimeline() =>
        _currentUser.IsInRole(UserRole.Admin) ||
        _currentUser.IsInRole(UserRole.DepartmentHead) ||
        _currentUser.IsInRole(UserRole.CareerHead) ||
        _currentUser.IsInRole(UserRole.Academic) ||
        _currentUser.IsInRole(UserRole.Director) ||
        _currentUser.IsInRole(UserRole.Coordinator);

    public async Task<Result<EvaluationResponseDto>> GradeEvaluationAsync(GradeEvaluationDto dto)
    {
        if (dto.Score < 0 || dto.Score > 100)
            return Result<EvaluationResponseDto>.Failure("La calificación debe estar comprendida entre 0 y 100.");

        var project = await _projectRepository.GetByIdAsync(dto.ProjectId);
        if (project is null)
            return Result<EvaluationResponseDto>.Failure("El anteproyecto especificado no existe.", 404);

        if (_currentUser.IsInRole(UserRole.Advisor) && !IsStaff())
        {
            var advisorId = await GetSessionAdvisorIdAsync();
            if (!advisorId.HasValue)
                return Result<EvaluationResponseDto>.Failure("No se encontró un perfil de asesor asociado a tu cuenta.", 403);

            bool isAssigned = project.AdvisorId == advisorId.Value ||
                              (project.Student != null && project.Student.AdvisorId == advisorId.Value);

            if (!isAssigned)
                return Result<EvaluationResponseDto>.Failure("Solo puedes calificar a tus alumnos asignados.", 403);

            if (!project.AdvisorId.HasValue)
            {
                project.AdvisorId = advisorId.Value;
                await _projectRepository.UpdateAsync(project);
            }
        }

        var normalizedPeriod = dto.EvaluationPeriod.ToLowerInvariant() switch
        {
            "partial_1" or "parcial_1" or "parcial 1" or "primer reporte parcial" => "partial_1",
            "partial_2" or "parcial_2" or "parcial 2" or "segundo reporte parcial" => "partial_2",
            "final" or "reporte final" => "final",
            _ => dto.EvaluationPeriod.ToLowerInvariant()
        };

        var validPeriods = new[] { "partial_1", "partial_2", "final" };
        if (!validPeriods.Contains(normalizedPeriod))
            return Result<EvaluationResponseDto>.Failure($"Período de evaluación '{dto.EvaluationPeriod}' no es válido.");

        // Atribución inmutable: el evaluador se deriva de la sesión activa.
        long evaluatorId;
        if (_currentUser.IsInRole(UserRole.Advisor) || _currentUser.IsInRole(UserRole.CareerHead))
        {
            var advisorId = await GetSessionAdvisorIdAsync();
            if (advisorId.HasValue)
            {
                evaluatorId = advisorId.Value;
            }
            else if (IsStaff())
            {
                evaluatorId = dto.EvaluatorId > 0 ? dto.EvaluatorId : _currentUser.UserId;
            }
            else
            {
                return Result<EvaluationResponseDto>.Failure("No se encontró un perfil de asesor asociado a tu cuenta.", 403);
            }
        }
        else if (IsStaff())
        {
            evaluatorId = dto.EvaluatorId > 0 ? dto.EvaluatorId : _currentUser.UserId;
        }
        else
        {
            return Result<EvaluationResponseDto>.Failure("No tiene permisos para calificar.", 403);
        }

        var eval = new Evaluation
        {
            ProjectId = dto.ProjectId,
            EvaluatorId = evaluatorId,
            EvaluationPeriod = normalizedPeriod,
            Score = dto.Score,
            Feedback = dto.Feedback?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.UserId
        };

        var saved = await _repository.SaveEvaluationAsync(eval);
        return Result<EvaluationResponseDto>.Success(MapEvaluationToDto(saved));
    }

    public async Task<Result<bool>> DeleteEvaluationAsync(long id)
    {
        if (!IsStaff())
            return Result<bool>.Failure("No tiene permisos para eliminar calificaciones.", 403);

        var deleted = await _repository.SoftDeleteEvaluationAsync(id, _currentUser.UserId);
        if (!deleted)
            return Result<bool>.Failure("Calificación no encontrada o ya fue eliminada.", 404);

        return Result<bool>.Success(true);
    }

    public async Task<Result<PaginatedResult<EvaluationResponseDto>>> GetEvaluationsByProjectIdPagedAsync(long projectId, PaginationQuery query)
    {
        var paged = await _repository.GetEvaluationsByProjectIdPagedAsync(projectId, query);
        var dtos = paged.Items.Select(MapEvaluationToDto);
        var result = PaginatedResult<EvaluationResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<EvaluationResponseDto>>.Success(result);
    }

    public async Task<Result<AdvisorySessionResponseDto>> RecordAdvisorySessionAsync(CreateAdvisorySessionDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.TopicsCovered))
            return Result<AdvisorySessionResponseDto>.Failure("Debe especificar los temas o avances abordados en la asesoría.");

        var project = await _projectRepository.GetByIdAsync(dto.ProjectId);
        if (project is null)
            return Result<AdvisorySessionResponseDto>.Failure("El anteproyecto especificado no existe.", 404);

        // Atribución inmutable: el asesor registra sus asesorías; administradores supervisan; académicos son solo lectura.
        long advisorId;
        if (_currentUser.IsInRole(UserRole.Advisor) || _currentUser.IsInRole(UserRole.CareerHead))
        {
            var sessionAdvisorId = await GetSessionAdvisorIdAsync();
            if (!sessionAdvisorId.HasValue)
                return Result<AdvisorySessionResponseDto>.Failure("No se encontró un perfil de asesor asociado a tu cuenta.", 403);

            bool isAssigned = project.AdvisorId == sessionAdvisorId.Value ||
                              (project.Student != null && project.Student.AdvisorId == sessionAdvisorId.Value);

            if (!isAssigned && !_currentUser.IsInRole(UserRole.Admin))
                return Result<AdvisorySessionResponseDto>.Failure("Solo puedes registrar asesorías a tus alumnos asignados.", 403);

            if (!project.AdvisorId.HasValue)
            {
                project.AdvisorId = sessionAdvisorId.Value;
                await _projectRepository.UpdateAsync(project);
            }

            advisorId = sessionAdvisorId.Value;
        }
        else if (_currentUser.IsInRole(UserRole.Admin))
        {
            advisorId = dto.AdvisorId;
        }
        else
        {
            return Result<AdvisorySessionResponseDto>.Failure("Las fechas y sesiones de asesoría son registradas exclusivamente por el asesor asignado.", 403);
        }

        var session = new AdvisorySession
        {
            ProjectId = dto.ProjectId,
            AdvisorId = advisorId,
            SessionDate = dto.SessionDate ?? DateTime.UtcNow,
            TopicsCovered = dto.TopicsCovered.Trim(),
            StudentAgreements = dto.StudentAgreements?.Trim(),
            StudentAttended = dto.StudentAttended,
            DocumentId = dto.DocumentId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.UserId
        };

        var created = await _repository.CreateAdvisorySessionAsync(session);

        // Notificación in-app y correo electrónico al estudiante
        try
        {
            var student = await _context.Students
                .Include(st => st.User)
                .FirstOrDefaultAsync(st => st.Id == project.StudentId);

            var advisor = await _advisorRepository.GetByIdAsync(advisorId);
            var advisorName = advisor?.FullName ?? "Asesor Académico";

            if (student != null)
            {
                // 1. Notificación In-App en la plataforma
                await _notificationService.CreateNotificationAsync(new CreateNotificationDto
                {
                    Title = "Sesión de Asesoría Registrada",
                    Description = $"Tu asesor académico {advisorName} registró la asesoría del {session.SessionDate:dd/MM/yyyy}. Asistencia: {(session.StudentAttended ? "Confirmada / Asistió" : "No asistió")}. Temas: {session.TopicsCovered}",
                    TargetUserId = student.UserId,
                    ExpiresAt = DateTime.UtcNow.AddMonths(3),
                    TargetRoles = new List<string> { "student" }
                });

                // 2. Correo electrónico al alumno
                if (student.User != null && !string.IsNullOrWhiteSpace(student.User.Email))
                {
                    var studentFullName = $"{student.FirstName} {student.LastName}".Trim();
                    var emailMsg = _emailTemplateService.BuildAdvisorySessionEmail(
                        studentFullName,
                        student.User.Email,
                        advisorName,
                        session.SessionDate,
                        session.TopicsCovered,
                        session.StudentAttended,
                        session.StudentAgreements
                    );
                    _emailQueue.Enqueue(emailMsg);
                }
            }
        }
        catch
        {
            // Manejo resiliente
        }

        return Result<AdvisorySessionResponseDto>.Success(MapSessionToDto(created));
    }

    public async Task<Result<AdvisorySessionResponseDto>> UpdateAdvisorySessionAsync(long id, UpdateAdvisorySessionDto dto)
    {
        var session = await _repository.GetSessionByIdAsync(id);
        if (session == null || !session.IsActive)
            return Result<AdvisorySessionResponseDto>.Failure("Sesión de asesoría no encontrada.", 404);

        if (_currentUser.IsInRole(UserRole.Advisor) || _currentUser.IsInRole(UserRole.CareerHead))
        {
            var sessionAdvisorId = await GetSessionAdvisorIdAsync();
            if (session.AdvisorId != sessionAdvisorId && !_currentUser.IsInRole(UserRole.Admin))
                return Result<AdvisorySessionResponseDto>.Failure("Solo puedes modificar tus propias sesiones de asesoría.", 403);
        }
        else if (!_currentUser.IsInRole(UserRole.Admin))
        {
            return Result<AdvisorySessionResponseDto>.Failure("No tiene permisos para editar sesiones de asesoría. Esta función es exclusiva del asesor.", 403);
        }

        if (string.IsNullOrWhiteSpace(dto.TopicsCovered))
            return Result<AdvisorySessionResponseDto>.Failure("Debe especificar los temas o avances abordados en la asesoría.");

        session.AdvisorId = dto.AdvisorId != 0 ? dto.AdvisorId : session.AdvisorId;
        session.SessionDate = dto.SessionDate ?? session.SessionDate;
        session.TopicsCovered = dto.TopicsCovered.Trim();
        session.StudentAgreements = dto.StudentAgreements?.Trim();
        session.StudentAttended = dto.StudentAttended;
        session.DocumentId = dto.DocumentId ?? session.DocumentId;
        session.UpdatedAt = DateTime.UtcNow;
        session.UpdatedBy = _currentUser.UserId;

        await _repository.UpdateSessionAsync(session);
        return Result<AdvisorySessionResponseDto>.Success(MapSessionToDto(session));
    }

    public async Task<Result<bool>> DeleteAdvisorySessionAsync(long id)
    {
        var session = await _repository.GetSessionByIdAsync(id);
        if (session == null || !session.IsActive)
            return Result<bool>.Failure("Sesión de asesoría no encontrada o ya fue eliminada.", 404);

        if (_currentUser.IsInRole(UserRole.Advisor) || _currentUser.IsInRole(UserRole.CareerHead))
        {
            var sessionAdvisorId = await GetSessionAdvisorIdAsync();
            if (session.AdvisorId != sessionAdvisorId && !_currentUser.IsInRole(UserRole.Admin))
                return Result<bool>.Failure("Solo puedes eliminar tus propias sesiones de asesoría.", 403);
        }
        else if (!_currentUser.IsInRole(UserRole.Admin))
        {
            return Result<bool>.Failure("No tiene permisos para eliminar sesiones de asesoría.", 403);
        }

        var deleted = await _repository.SoftDeleteSessionAsync(id, _currentUser.UserId);
        if (!deleted)
            return Result<bool>.Failure("Sesión de asesoría no encontrada o ya fue eliminada.", 404);

        return Result<bool>.Success(true);
    }

    public async Task<Result<PaginatedResult<AdvisorySessionResponseDto>>> GetAdvisorySessionsByProjectIdPagedAsync(long projectId, PaginationQuery query, bool includeInactive = false)
    {
        var paged = await _repository.GetAdvisorySessionsByProjectIdPagedAsync(projectId, query, includeInactive);
        var dtos = paged.Items.Select(MapSessionToDto);
        var result = PaginatedResult<AdvisorySessionResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<AdvisorySessionResponseDto>>.Success(result);
    }

    public async Task<Result<PaginatedResult<AdvisorySessionResponseDto>>> GetAllAdvisorySessionsPagedAsync(PaginationQuery query, long? projectId, bool includeInactive = false)
    {
        if (!IsStaff())
            return Result<PaginatedResult<AdvisorySessionResponseDto>>.Failure("No tiene permisos para consultar todas las asesorías del sistema.", 403);

        var paged = await _repository.GetAdvisorySessionsPagedAsync(query, projectId, includeInactive);
        var dtos = paged.Items.Select(MapSessionToDto);
        var result = PaginatedResult<AdvisorySessionResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<AdvisorySessionResponseDto>>.Success(result);
    }

    public async Task<Result<byte[]>> ExportSessionsPdfAsync(long? projectId, string? search, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        if (!IsStaff())
            return Result<byte[]>.Failure("No tiene permisos para exportar asesorías.", 403);

        var sessions = await _repository.GetAllSessionsForExportAsync(projectId, search, sortBy, sortDir, includeInactive);
        var definition = new PdfTableDefinition
        {
            Title = "Bitácora de Asesorías - TecNM Campus Monclova",
            Headers = new List<string> { "ID", "Proyecto", "Fecha", "Estudiante", "Asesor", "Temas Abordados", "Acuerdos" },
            Rows = sessions.Select(s => new List<string>
            {
                s.Id.ToString(),
                s.Project?.Title ?? $"#{s.ProjectId}",
                s.SessionDate.ToString("dd/MM/yyyy"),
                s.Project?.Student is null ? $"#{s.Project?.StudentId}" : $"{s.Project.Student.FirstName} {s.Project.Student.LastName}".Trim(),
                s.Advisor?.FullName ?? $"#{s.AdvisorId}",
                s.TopicsCovered,
                s.StudentAgreements ?? string.Empty
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    private static EvaluationResponseDto MapEvaluationToDto(Evaluation e)
    {
        var student = e.Project?.Student;
        var studentName = student is null
            ? $"Estudiante #{e.Project?.StudentId}"
            : $"{student.FirstName} {student.LastName}".Trim();

        return new EvaluationResponseDto(
            e.Id,
            e.ProjectId,
            e.EvaluatorId,
            e.EvaluationPeriod,
            e.Score,
            e.Feedback,
            e.CreatedAt,
            e.Project?.Title ?? string.Empty,
            studentName,
            e.IsVisible,
            e.DisplayOrder,
            e.UpdatedAt,
            e.CreatedBy,
            e.UpdatedBy,
            e.DeletedBy,
            e.DeletedAt
        );
    }

    private static AdvisorySessionResponseDto MapSessionToDto(AdvisorySession s)
    {
        var student = s.Project?.Student;
        var studentName = student is null
            ? $"Estudiante #{s.Project?.StudentId}"
            : $"{student.FirstName} {student.LastName}".Trim();

        return new AdvisorySessionResponseDto(
            s.Id,
            s.ProjectId,
            s.AdvisorId,
            s.SessionDate,
            s.TopicsCovered,
            s.StudentAgreements,
            s.CreatedAt,
            s.Project?.Title ?? string.Empty,
            studentName,
            s.Advisor?.FullName ?? string.Empty,
            s.IsVisible,
            s.DisplayOrder,
            s.UpdatedAt,
            s.CreatedBy,
            s.UpdatedBy,
            s.DeletedBy,
            s.DeletedAt,
            s.ReviewStatus ?? "pending",
            s.ReviewNotes,
            s.ReviewedAt,
            s.ReviewedBy,
            s.StudentAttended,
            s.DocumentId
        );
    }

    public async Task<Result<PaginatedResult<AdvisoryTimelineItemDto>>> GetAdvisoryTimelinePagedAsync(AdvisoryTimelineQuery query)
    {
        if (!IsAuthorizedForTimeline())
            return Result<PaginatedResult<AdvisoryTimelineItemDto>>.Failure("No tiene permisos para consultar el timeline de seguimiento.", 403);

        var paged = await _repository.GetAdvisoryTimelinePagedAsync(query);
        var dtos = paged.Items.Select(MapTimelineItem);
        var result = PaginatedResult<AdvisoryTimelineItemDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);

        return Result<PaginatedResult<AdvisoryTimelineItemDto>>.Success(result);
    }

    public async Task<Result<AdvisoryTimelineSummaryDto>> GetAdvisorsHealthStatusAsync(long? careerId)
    {
        if (!IsAuthorizedForTimeline())
            return Result<AdvisoryTimelineSummaryDto>.Failure("No tiene permisos para consultar el estado de salud de los asesores.", 403);

        var summary = await _repository.GetAdvisorsHealthStatusAsync(careerId);
        return Result<AdvisoryTimelineSummaryDto>.Success(summary);
    }

    public async Task<Result<bool>> SaveSupervisionNoteAsync(long id, SaveSupervisionNoteDto dto)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.DepartmentHead) && !_currentUser.IsInRole(UserRole.CareerHead))
            return Result<bool>.Failure("Solo el Jefe de Carrera o personal directivo pueden registrar notas de supervisión.", 403);

        var ok = await _repository.SaveSupervisionNoteAsync(id, dto.Notes, _currentUser.UserId);
        if (!ok)
            return Result<bool>.Failure("No se encontró la asesoría o no pertenece a su carrera asignada.", 404);

        return Result<bool>.Success(true);
    }

    public async Task<Result<byte[]>> ExportTimelinePdfAsync(AdvisoryTimelineQuery query)
    {
        if (!IsAuthorizedForTimeline())
            return Result<byte[]>.Failure("No tiene permisos para exportar el timeline de seguimiento.", 403);

        query.PageSize = 1000;
        var paged = await _repository.GetAdvisoryTimelinePagedAsync(query);

        var definition = new PdfTableDefinition
        {
            Title = "Timeline de Seguimiento de Asesorías - TecNM Campus Monclova",
            Headers = new List<string> { "ID", "Fecha", "Asesor", "Estudiante", "Proyecto", "Temas Abordados", "Nota Jefatura" },
            Rows = paged.Items.Select(s => new List<string>
            {
                s.Id.ToString(),
                s.SessionDate.ToString("dd/MM/yyyy"),
                s.Advisor?.FullName ?? $"#{s.AdvisorId}",
                s.Project?.Student != null ? $"{s.Project.Student.FirstName} {s.Project.Student.LastName}".Trim() : $"#{s.Project?.StudentId}",
                s.Project?.Title ?? $"#{s.ProjectId}",
                s.TopicsCovered,
                !string.IsNullOrWhiteSpace(s.ReviewNotes) ? s.ReviewNotes : "Sin observaciones"
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    private static AdvisoryTimelineItemDto MapTimelineItem(AdvisorySession s)
    {
        var student = s.Project?.Student;
        var studentName = student is null
            ? $"Estudiante #{s.Project?.StudentId}"
            : $"{student.FirstName} {student.LastName}".Trim();

        var careerId = student?.CareerId ?? 0;
        var careerName = careerId switch
        {
            1 => "Ing. Informática",
            2 => "Ing. Industrial",
            3 => "Ing. Mecatrónica",
            4 => "Ing. en Energías Renovables",
            5 => "Ing. Electrónica",
            6 => "Ing. en Gestión Empresarial",
            7 => "Ing. Mecánica",
            _ => "Ingeniería"
        };

        return new AdvisoryTimelineItemDto
        {
            Id = s.Id,
            ProjectId = s.ProjectId,
            ProjectTitle = s.Project?.Title ?? $"Proyecto #{s.ProjectId}",
            ProjectStatus = s.Project?.Status.ToString() ?? string.Empty,
            AdvisorId = s.AdvisorId,
            AdvisorName = s.Advisor?.FullName ?? $"Asesor #{s.AdvisorId}",
            AdvisorTitle = s.Advisor?.Title,
            AdvisorEmail = s.Advisor?.User?.Email,
            StudentId = student?.Id ?? 0,
            StudentName = studentName,
            StudentControlNumber = student?.ControlNumber ?? string.Empty,
            CareerId = careerId,
            CareerName = careerName,
            SessionDate = s.SessionDate,
            TopicsCovered = s.TopicsCovered,
            StudentAgreements = s.StudentAgreements,
            SupervisionNotes = s.ReviewNotes,
            SupervisedAt = s.ReviewedAt,
            SupervisedBy = s.ReviewedBy,
            CreatedAt = s.CreatedAt,
            UpdatedAt = s.UpdatedAt,
            IsActive = s.IsActive
        };
    }

    public async Task<Result<ProjectDocumentEvaluationSummaryDto>> GetProjectDocumentEvaluationSummaryAsync(long projectId)
    {
        var project = await _context.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId && p.IsActive);

        if (project is null)
            return Result<ProjectDocumentEvaluationSummaryDto>.Failure("El anteproyecto especificado no existe.", 404);

        var isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";

        var activeDocs = await _context.Documents
            .AsNoTracking()
            .Where(d => d.ProjectId == projectId && d.IsActive)
            .OrderBy(d => d.UploadedAt)
            .ThenBy(d => d.Id)
            .ToListAsync();

        var gradableDocs = activeDocs
            .Where(d => DocumentType.IsGradableType(d.DocumentType))
            .ToList();

        (string Type, string Label)[] essentialFormats = isAccreditation
            ? Array.Empty<(string Type, string Label)>()
            : new (string Type, string Label)[]
            {
                (DocumentType.Formato29, "Formato 29 (Parcial 1)"),
                (DocumentType.Formato29V2, "Formato 29 (Parcial 2)"),
                (DocumentType.Formato30, "Formato 30 (Evaluación Final)"),
                (DocumentType.ProyectoFinal, "Reporte de Proyecto Final")
            };

        const int minimumAdvancesRequired = 2;
        var missingEssentials = new List<string>();

        if (!isAccreditation)
        {
            foreach (var (type, label) in essentialFormats)
            {
                var doc = gradableDocs
                    .Where(d => string.Equals(d.DocumentType, type, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(d => d.Id)
                    .FirstOrDefault();

                if (doc is null ||
                    !string.Equals(doc.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase) ||
                    !doc.Score.HasValue)
                {
                    missingEssentials.Add(label);
                }
            }

            var approvedGradedAdvances = gradableDocs
                .Where(d => DocumentType.IsAdvanceType(d.DocumentType) &&
                            string.Equals(d.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase) &&
                            d.Score.HasValue)
                .Select(d => d.DocumentType.ToLowerInvariant())
                .Distinct()
                .Count();

            if (approvedGradedAdvances < minimumAdvancesRequired)
            {
                missingEssentials.Add($"Mínimo {minimumAdvancesRequired} avances aprobados y calificados ({approvedGradedAdvances}/{minimumAdvancesRequired})");
            }
        }

        var essentialTypeSet = essentialFormats
            .Select(e => e.Type.ToLowerInvariant())
            .ToHashSet();

        var items = gradableDocs.Select(d =>
        {
            var advNum = DocumentType.GetAdvanceNumber(d.DocumentType);
            var isEssential = essentialTypeSet.Contains(d.DocumentType.ToLowerInvariant()) ||
                              (advNum.HasValue && advNum.Value <= minimumAdvancesRequired);

            return new EvaluatedDocumentItemDto
            {
                Id = d.Id,
                DocumentType = d.DocumentType,
                DisplayName = GetDocumentDisplayName(d.DocumentType),
                FileName = d.FileName,
                Status = d.Status,
                Score = d.Score,
                RejectionReason = d.RejectionReason,
                IsEssential = isEssential,
                UploadedAt = d.UploadedAt,
                UpdatedAt = d.UpdatedAt
            };
        }).ToList();

        var approvedAndGraded = items
            .Where(d => string.Equals(d.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase) && d.Score.HasValue)
            .ToList();

        var totalUploadedCount = items.Count;
        var approvedAndGradedCount = approvedAndGraded.Count;
        var pendingEvaluationCount = totalUploadedCount - approvedAndGradedCount;
        var meetsMinimumRequirements = missingEssentials.Count == 0;
        var allUploadedApprovedAndGraded = totalUploadedCount > 0 && pendingEvaluationCount == 0;
        var isFinalGradeReady = meetsMinimumRequirements && allUploadedApprovedAndGraded;

        decimal? partialAverageScore = approvedAndGradedCount > 0
            ? Math.Round(approvedAndGraded.Average(d => d.Score!.Value), 2)
            : null;

        decimal? finalCalculatedScore = isFinalGradeReady ? partialAverageScore : null;

        string statusMessage;
        if (totalUploadedCount == 0)
        {
            statusMessage = "El alumno aún no ha subido formatos o reportes evaluables.";
        }
        else if (!meetsMinimumRequirements)
        {
            statusMessage = $"Pendiente de requisitos mínimos aprobados y calificados: {string.Join(", ", missingEssentials)}.";
        }
        else if (!allUploadedApprovedAndGraded)
        {
            statusMessage = $"Cumple con los mínimos requeridos, pero faltan {pendingEvaluationCount} documento(s) por aprobar y calificar para generar la calificación final.";
        }
        else
        {
            statusMessage = $"Calificación final calculada sobre {totalUploadedCount} documento(s) aprobado(s) y calificado(s).";
        }

        return Result<ProjectDocumentEvaluationSummaryDto>.Success(new ProjectDocumentEvaluationSummaryDto
        {
            ProjectId = projectId,
            ProjectType = project.ProjectType,
            IsAccreditation = isAccreditation,
            MinimumAdvancesRequired = isAccreditation ? 0 : minimumAdvancesRequired,
            MissingEssentials = missingEssentials,
            MeetsMinimumRequirements = meetsMinimumRequirements,
            TotalUploadedCount = totalUploadedCount,
            ApprovedAndGradedCount = approvedAndGradedCount,
            PendingEvaluationCount = pendingEvaluationCount,
            AllUploadedApprovedAndGraded = allUploadedApprovedAndGraded,
            IsFinalGradeReady = isFinalGradeReady,
            PartialAverageScore = partialAverageScore,
            FinalCalculatedScore = finalCalculatedScore,
            StatusMessage = statusMessage,
            Documents = items
        });
    }

    private static string GetDocumentDisplayName(string type)
    {
        var advNum = DocumentType.GetAdvanceNumber(type);
        if (advNum.HasValue) return $"Avance #{advNum.Value}";

        return type.ToLowerInvariant() switch
        {
            "formato_29" => "Formato 29 (Parcial 1)",
            "formato_29v2" => "Formato 29 (Parcial 2)",
            "formato_30" => "Formato 30 (Evaluación Final)",
            "proyecto_final" => "Reporte de Proyecto Final",
            _ => type
        };
    }
}
