using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Notifications;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Evaluations;

public class EvaluationService : IEvaluationService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAdvisorRepository _advisorRepository;
    private readonly IProjectRepository _projectRepository;
    private readonly INotificationService _notificationService;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;

    public EvaluationService(
        AppDbContext context,
        ICurrentUserService currentUser,
        IAdvisorRepository advisorRepository,
        IProjectRepository projectRepository,
        INotificationService notificationService,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService)
    {
        _context = context;
        _currentUser = currentUser;
        _advisorRepository = advisorRepository;
        _projectRepository = projectRepository;
        _notificationService = notificationService;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
    }

    private async Task<long?> GetSessionAdvisorIdAsync()
    {
        if (!_currentUser.IsInRole(UserRole.Advisor) && !_currentUser.IsInRole(UserRole.CareerHead)) return null;
        var advisor = await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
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
            CreatedBy = _currentUser.Email
        };

        var saved = await SaveEvaluationAsync(eval);
        return Result<EvaluationResponseDto>.Success(MapEvaluationToDto(saved));
    }

    public async Task<Result<bool>> DeleteEvaluationAsync(long id)
    {
        if (!IsStaff())
            return Result<bool>.Failure("No tiene permisos para eliminar calificaciones.", 403);

        var deleted = await SoftDeleteEvaluationAsync(id, _currentUser.UserId);
        if (!deleted)
            return Result<bool>.Failure("Calificación no encontrada o ya fue eliminada.", 404);

        return Result<bool>.Success(true);
    }

    public async Task<Result<PaginatedResult<EvaluationResponseDto>>> GetEvaluationsByProjectIdPagedAsync(long projectId, PaginationQuery query)
    {
        var paged = await QueryEvaluationsByProjectIdPagedAsync(projectId, query);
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
            CreatedBy = _currentUser.Email
        };

        _context.AdvisorySessions.Add(session);
        await _context.SaveChangesAsync();
        var created = session;

        // Notificación in-app y correo electrónico al estudiante
        try
        {
            var student = await _context.Students.FirstOrDefaultAsync(st => st.Id == project.StudentId);

            var advisor = await _advisorRepository.GetByIdAsync(advisorId);
            var advisorName = advisor?.FullName ?? "Asesor Académico";

            if (student != null)
            {
                // 1. Notificación In-App en la plataforma
                await _notificationService.CreateNotificationAsync(new CreateNotificationDto
                {
                    Title = "Sesión de Asesoría Registrada",
                    Description = $"Tu asesor académico {advisorName} registró la asesoría del {session.SessionDate:dd/MM/yyyy}. Asistencia: {(session.StudentAttended ? "Confirmada / Asistió" : "No asistió")}. Temas: {session.TopicsCovered}",
                    TargetEmail = student.Email,
                    ExpiresAt = DateTime.UtcNow.AddMonths(3),
                    TargetRoles = new List<string> { "student" }
                });

                // 2. Correo electrónico al alumno
                if (!string.IsNullOrWhiteSpace(student.Email))
                {
                    var studentFullName = $"{student.FirstName} {student.LastName}".Trim();
                    var emailMsg = _emailTemplateService.BuildAdvisorySessionEmail(
                        studentFullName,
                        student.Email,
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
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[EvaluationService] Error no crítico al encolar notificación de asesoría: {ex.Message}");
        }

        return Result<AdvisorySessionResponseDto>.Success(MapSessionToDto(created));
    }

    public async Task<Result<AdvisorySessionResponseDto>> UpdateAdvisorySessionAsync(long id, UpdateAdvisorySessionDto dto)
    {
        var session = await GetSessionByIdAsync(id);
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
        session.UpdatedBy = _currentUser.Email;

        _context.AdvisorySessions.Update(session);
        await _context.SaveChangesAsync();
        return Result<AdvisorySessionResponseDto>.Success(MapSessionToDto(session));
    }

    public async Task<Result<bool>> DeleteAdvisorySessionAsync(long id)
    {
        var session = await GetSessionByIdAsync(id);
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

        var deleted = await SoftDeleteSessionAsync(id, _currentUser.UserId);
        if (!deleted)
            return Result<bool>.Failure("Sesión de asesoría no encontrada o ya fue eliminada.", 404);

        return Result<bool>.Success(true);
    }

    public async Task<Result<PaginatedResult<AdvisorySessionResponseDto>>> GetAdvisorySessionsByProjectIdPagedAsync(long projectId, PaginationQuery query, bool includeInactive = false)
    {
        var paged = await QueryAdvisorySessionsPagedAsync(query, projectId, includeInactive);
        var dtos = paged.Items.Select(MapSessionToDto);
        var result = PaginatedResult<AdvisorySessionResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<AdvisorySessionResponseDto>>.Success(result);
    }

    public async Task<Result<PaginatedResult<AdvisorySessionResponseDto>>> GetAllAdvisorySessionsPagedAsync(PaginationQuery query, long? projectId, bool includeInactive = false)
    {
        if (!IsStaff())
            return Result<PaginatedResult<AdvisorySessionResponseDto>>.Failure("No tiene permisos para consultar todas las asesorías del sistema.", 403);

        var paged = await QueryAdvisorySessionsPagedAsync(query, projectId, includeInactive);
        var dtos = paged.Items.Select(MapSessionToDto);
        var result = PaginatedResult<AdvisorySessionResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<AdvisorySessionResponseDto>>.Success(result);
    }

    public async Task<Result<byte[]>> ExportSessionsPdfAsync(long? projectId, string? search, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        if (!IsStaff())
            return Result<byte[]>.Failure("No tiene permisos para exportar asesorías.", 403);

        var sessions = await GetAllSessionsForExportAsync(projectId, search, sortBy, sortDir, includeInactive);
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

        var paged = await QueryAdvisoryTimelinePagedAsync(query);
        var dtos = paged.Items.Select(MapTimelineItem);
        var result = PaginatedResult<AdvisoryTimelineItemDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);

        return Result<PaginatedResult<AdvisoryTimelineItemDto>>.Success(result);
    }

    public async Task<Result<AdvisoryTimelineSummaryDto>> GetAdvisorsHealthStatusAsync(long? careerId)
    {
        if (!IsAuthorizedForTimeline())
            return Result<AdvisoryTimelineSummaryDto>.Failure("No tiene permisos para consultar el estado de salud de los asesores.", 403);

        var summary = await BuildAdvisorsHealthStatusAsync(careerId);
        return Result<AdvisoryTimelineSummaryDto>.Success(summary);
    }

    public async Task<Result<bool>> SaveSupervisionNoteAsync(long id, SaveSupervisionNoteDto dto)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.DepartmentHead) && !_currentUser.IsInRole(UserRole.CareerHead))
            return Result<bool>.Failure("Solo el Jefe de Carrera o personal directivo pueden registrar notas de supervisión.", 403);

        var ok = await PersistSupervisionNoteAsync(id, dto.Notes, _currentUser.UserId);
        if (!ok)
            return Result<bool>.Failure("No se encontró la asesoría o no pertenece a su carrera asignada.", 404);

        return Result<bool>.Success(true);
    }

    public async Task<Result<byte[]>> ExportTimelinePdfAsync(AdvisoryTimelineQuery query)
    {
        if (!IsAuthorizedForTimeline())
            return Result<byte[]>.Failure("No tiene permisos para exportar el timeline de seguimiento.", 403);

        query.PageSize = 1000;
        var paged = await QueryAdvisoryTimelinePagedAsync(query);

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
            AdvisorEmail = s.Advisor?.Email,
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

    private IQueryable<AdvisorySession> ApplySessionCareerScope(IQueryable<AdvisorySession> q)
    {
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
            return q.Where(s => s.Project != null && s.Project.Student != null && s.Project.Student.CareerId == _currentUser.CareerId.Value);
        if (_currentUser.Role == UserRole.Coordinator)
            return q.Where(s => s.Project != null && s.Project.Student != null && _currentUser.CareerIds.Contains(s.Project.Student.CareerId));
        return q;
    }

    private async Task<Evaluation> SaveEvaluationAsync(Evaluation evaluation)
    {
        var existing = await _context.Evaluations
            .FirstOrDefaultAsync(e => e.ProjectId == evaluation.ProjectId
                                   && e.EvaluationPeriod == evaluation.EvaluationPeriod
                                   && e.IsActive);

        if (existing != null)
        {
            existing.Score = evaluation.Score;
            existing.Feedback = evaluation.Feedback;
            existing.EvaluatorId = evaluation.EvaluatorId;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = evaluation.UpdatedBy;
            _context.Evaluations.Update(existing);
            await _context.SaveChangesAsync();
            return existing;
        }

        _context.Evaluations.Add(evaluation);
        await _context.SaveChangesAsync();
        return evaluation;
    }

    private async Task<bool> SoftDeleteEvaluationAsync(long id, long? deletedBy)
    {
        var eval = await _context.Evaluations.FirstOrDefaultAsync(e => e.Id == id);
        if (eval == null || !eval.IsActive) return false;

        eval.IsActive = false;
        eval.DeletedAt = DateTime.UtcNow;
        eval.DeletedBy = deletedBy.HasValue && deletedBy.Value > 0 ? deletedBy.Value.ToString() : null;
        eval.UpdatedAt = DateTime.UtcNow;
        eval.UpdatedBy = deletedBy.HasValue && deletedBy.Value > 0 ? deletedBy.Value.ToString() : null;
        _context.Evaluations.Update(eval);
        await _context.SaveChangesAsync();
        return true;
    }

    private async Task<PaginatedResult<Evaluation>> QueryEvaluationsByProjectIdPagedAsync(long projectId, PaginationQuery query)
    {
        var q = _context.Evaluations
            .Include(e => e.Project)
                .ThenInclude(p => p!.Student)
            .Where(e => e.ProjectId == projectId && e.IsActive)
            .ApplySort(query.SortBy, query.SortDir,
                new[] { "EvaluationPeriod", "Score", "CreatedAt" },
                "EvaluationPeriod", defaultDescending: false);

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    private async Task<AdvisorySession?> GetSessionByIdAsync(long id)
    {
        var session = await _context.AdvisorySessions
            .Include(s => s.Project)
                .ThenInclude(p => p!.Student)
            .Include(s => s.Advisor)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (session != null && _currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue
            && session.Project?.Student != null && session.Project.Student.CareerId != _currentUser.CareerId.Value)
            return null;

        if (session != null && _currentUser.Role == UserRole.Coordinator
            && session.Project?.Student != null && !_currentUser.CareerIds.Contains(session.Project.Student.CareerId))
            return null;

        return session;
    }

    private async Task<bool> SoftDeleteSessionAsync(long id, long? deletedBy)
    {
        var session = await _context.AdvisorySessions.FirstOrDefaultAsync(s => s.Id == id);
        if (session == null || !session.IsActive) return false;

        session.IsActive = false;
        session.DeletedAt = DateTime.UtcNow;
        session.DeletedBy = deletedBy.HasValue && deletedBy.Value > 0 ? deletedBy.Value.ToString() : null;
        session.UpdatedAt = DateTime.UtcNow;
        session.UpdatedBy = deletedBy.HasValue && deletedBy.Value > 0 ? deletedBy.Value.ToString() : null;
        _context.AdvisorySessions.Update(session);
        await _context.SaveChangesAsync();
        return true;
    }

    private async Task<PaginatedResult<AdvisorySession>> QueryAdvisorySessionsPagedAsync(PaginationQuery query, long? projectId, bool includeInactive)
    {
        IQueryable<AdvisorySession> q = _context.AdvisorySessions
            .Include(s => s.Project)
                .ThenInclude(p => p!.Student)
            .Include(s => s.Advisor);

        q = ApplySessionCareerScope(q);

        if (!includeInactive)
            q = q.Where(s => s.IsActive);

        if (projectId.HasValue)
            q = q.Where(s => s.ProjectId == projectId.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(s => s.TopicsCovered.ToLower().Contains(term)
                             || (s.StudentAgreements != null && s.StudentAgreements.ToLower().Contains(term)));
        }

        var isDesc = (query.SortDir ?? "").Equals("desc", StringComparison.OrdinalIgnoreCase);

        if (string.Equals(query.SortBy, "StudentName", StringComparison.OrdinalIgnoreCase))
        {
            q = isDesc
                ? q.OrderByDescending(s => s.Project != null && s.Project.Student != null ? s.Project.Student.FirstName : "").ThenByDescending(s => s.Project != null && s.Project.Student != null ? s.Project.Student.LastName : "")
                : q.OrderBy(s => s.Project != null && s.Project.Student != null ? s.Project.Student.FirstName : "").ThenBy(s => s.Project != null && s.Project.Student != null ? s.Project.Student.LastName : "");
            return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
        }

        if (string.Equals(query.SortBy, "AdvisorName", StringComparison.OrdinalIgnoreCase))
        {
            q = isDesc
                ? q.OrderByDescending(s => s.Advisor != null ? s.Advisor.FullName : "")
                : q.OrderBy(s => s.Advisor != null ? s.Advisor.FullName : "");
            return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
        }

        q = q.ApplySort(query.SortBy, query.SortDir,
            new[] { "SessionDate", "CreatedAt", "TopicsCovered", "StudentAgreements" },
            "SessionDate", defaultDescending: true);

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    private async Task<List<AdvisorySession>> GetAllSessionsForExportAsync(long? projectId, string? search, string? sortBy, string? sortDir, bool includeInactive)
    {
        IQueryable<AdvisorySession> q = _context.AdvisorySessions
            .Include(s => s.Project)
                .ThenInclude(p => p!.Student)
            .Include(s => s.Advisor)
            .AsNoTracking();

        q = ApplySessionCareerScope(q);

        if (!includeInactive)
            q = q.Where(s => s.IsActive);

        if (projectId.HasValue)
            q = q.Where(s => s.ProjectId == projectId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(s => s.TopicsCovered.ToLower().Contains(term)
                             || (s.StudentAgreements != null && s.StudentAgreements.ToLower().Contains(term)));
        }

        q = q.ApplySort(sortBy, sortDir, new[] { "SessionDate", "CreatedAt" }, "SessionDate", defaultDescending: true);
        return await q.Take(1000).ToListAsync();
    }

    private async Task<PaginatedResult<AdvisorySession>> QueryAdvisoryTimelinePagedAsync(AdvisoryTimelineQuery query)
    {
        IQueryable<AdvisorySession> q = _context.AdvisorySessions
            .Include(s => s.Project)
                .ThenInclude(p => p!.Student)
            .Include(s => s.Project)
                .ThenInclude(p => p!.Company)
            .Include(s => s.Advisor);

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            q = q.Where(s => s.Project != null && s.Project.Student != null && s.Project.Student.CareerId == _currentUser.CareerId.Value);
        }
        else if (_currentUser.Role == UserRole.Coordinator)
        {
            q = query.CareerId.HasValue && _currentUser.CareerIds.Contains(query.CareerId.Value)
                ? q.Where(s => s.Project != null && s.Project.Student != null && s.Project.Student.CareerId == query.CareerId.Value)
                : q.Where(s => s.Project != null && s.Project.Student != null && _currentUser.CareerIds.Contains(s.Project.Student.CareerId));
        }
        else if (query.CareerId.HasValue && query.CareerId.Value > 0)
        {
            q = q.Where(s => s.Project != null && s.Project.Student != null && s.Project.Student.CareerId == query.CareerId.Value);
        }

        if (query.AdvisorId.HasValue && query.AdvisorId.Value > 0)
            q = q.Where(s => s.AdvisorId == query.AdvisorId.Value);

        if (query.StartDate.HasValue)
        {
            var startUtc = DateTime.SpecifyKind(query.StartDate.Value.Date, DateTimeKind.Utc);
            q = q.Where(s => s.SessionDate >= startUtc);
        }

        if (query.EndDate.HasValue)
        {
            var endUtc = DateTime.SpecifyKind(query.EndDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            q = q.Where(s => s.SessionDate <= endUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.ObservationFilter) && query.ObservationFilter.ToLowerInvariant() != "all")
        {
            var obsFilter = query.ObservationFilter.Trim().ToLowerInvariant();
            if (obsFilter == "with_notes")
                q = q.Where(s => s.ReviewNotes != null && s.ReviewNotes != "");
            else if (obsFilter == "without_notes")
                q = q.Where(s => s.ReviewNotes == null || s.ReviewNotes == "");
        }

        if (!string.IsNullOrWhiteSpace(query.ProjectStatus) && query.ProjectStatus.ToLowerInvariant() != "all")
        {
            var pStatus = query.ProjectStatus.Trim().ToLowerInvariant();
            if (Enum.TryParse<ProjectStatus>(pStatus, true, out var parsedStatus))
                q = q.Where(s => s.Project != null && s.Project.Status == parsedStatus);
        }

        if (!query.IncludeInactive)
            q = q.Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(s => s.TopicsCovered.ToLower().Contains(term)
                             || (s.StudentAgreements != null && s.StudentAgreements.ToLower().Contains(term))
                             || (s.ReviewNotes != null && s.ReviewNotes.ToLower().Contains(term))
                             || (s.Project != null && s.Project.Title.ToLower().Contains(term))
                             || (s.Advisor != null && s.Advisor.FullName.ToLower().Contains(term))
                             || (s.Project != null && s.Project.Student != null &&
                                 (s.Project.Student.FirstName.ToLower().Contains(term)
                                  || s.Project.Student.LastName.ToLower().Contains(term)
                                  || s.Project.Student.ControlNumber.ToLower().Contains(term))));
        }

        q = q.ApplySort(query.SortBy, query.SortDir,
            new[] { "SessionDate", "CreatedAt", "AdvisorId" },
            "SessionDate", defaultDescending: true);

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    private async Task<AdvisoryTimelineSummaryDto> BuildAdvisorsHealthStatusAsync(long? careerId)
    {
        long? effectiveCareerId = careerId;
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
            effectiveCareerId = _currentUser.CareerId.Value;
        else if (_currentUser.Role == UserRole.Coordinator)
            effectiveCareerId = careerId.HasValue && _currentUser.CareerIds.Contains(careerId.Value) ? careerId.Value : null;

        var operationalProjects = await _context.Projects
            .Where(p => p.IsActive && (p.Status == ProjectStatus.Approved || p.Status == ProjectStatus.InProgress || p.Status == ProjectStatus.Completed))
            .Select(p => new { p.Id, p.StudentId, p.Title, p.Status })
            .ToListAsync();

        var studentIdsWithApprovedProjects = operationalProjects.Select(p => p.StudentId).ToHashSet();
        var projectsByStudent = operationalProjects
            .GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => g.FirstOrDefault());

        var studentsQuery = _context.Students
            .Include(s => s.Advisor)
            .Where(s => s.IsActive && s.AdvisorId.HasValue && studentIdsWithApprovedProjects.Contains(s.Id));

        if (effectiveCareerId.HasValue && effectiveCareerId.Value > 0)
            studentsQuery = studentsQuery.Where(s => s.CareerId == effectiveCareerId.Value);
        else if (_currentUser.Role == UserRole.Coordinator)
            studentsQuery = studentsQuery.Where(s => _currentUser.CareerIds.Contains(s.CareerId));

        var activeStudents = await studentsQuery.ToListAsync();
        var advisorIdsWithStudents = activeStudents.Select(s => s.AdvisorId!.Value).Distinct().ToList();

        var advisors = await _context.Advisors
            .Where(a => a.IsActive && (advisorIdsWithStudents.Contains(a.Id) || (!effectiveCareerId.HasValue && a.DepartmentId > 0)))
            .ToListAsync();
        if (advisors.Count == 0 && advisorIdsWithStudents.Count > 0)
            advisors = await _context.Advisors.Where(a => advisorIdsWithStudents.Contains(a.Id)).ToListAsync();

        var careers = await _context.Careers.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

        var sessionQuery = _context.AdvisorySessions
            .Include(s => s.Project)
                .ThenInclude(p => p!.Student)
            .Where(s => s.IsActive && s.Project != null && (s.Project.Status == ProjectStatus.Approved || s.Project.Status == ProjectStatus.InProgress || s.Project.Status == ProjectStatus.Completed));

        if (effectiveCareerId.HasValue && effectiveCareerId.Value > 0)
            sessionQuery = sessionQuery.Where(s => s.Project != null && s.Project.Student != null && s.Project.Student.CareerId == effectiveCareerId.Value);
        else if (_currentUser.Role == UserRole.Coordinator)
            sessionQuery = sessionQuery.Where(s => s.Project != null && s.Project.Student != null && _currentUser.CareerIds.Contains(s.Project.Student.CareerId));

        var allSessions = await sessionQuery.ToListAsync();

        var metrics = new List<AdvisorHealthMetricDto>();
        var now = DateTime.UtcNow;

        foreach (var adv in advisors)
        {
            var myStudents = activeStudents.Where(s => s.AdvisorId == adv.Id).ToList();
            var mySessions = allSessions.Where(s => s.AdvisorId == adv.Id).ToList();

            var totalResidents = myStudents.Count;
            var totalSessions = mySessions.Count;
            var lastSession = mySessions.OrderByDescending(s => s.SessionDate).FirstOrDefault();
            var lastSessionDate = lastSession?.SessionDate;

            int daysWithoutActivity = 0;
            if (lastSessionDate.HasValue)
            {
                daysWithoutActivity = (int)(now.Date - lastSessionDate.Value.Date).TotalDays;
            }
            else if (totalResidents > 0)
            {
                var oldestAssignment = myStudents.Where(s => s.AdvisorAssignedAt.HasValue)
                    .Select(s => s.AdvisorAssignedAt!.Value)
                    .DefaultIfEmpty(adv.CreatedAt)
                    .Min();
                daysWithoutActivity = Math.Max(15, (int)(now.Date - oldestAssignment.Date).TotalDays);
            }

            var groupedByCreatedDay = mySessions
                .GroupBy(s => s.CreatedAt.Date)
                .Any(g => g.Count() >= 3 && g.Select(s => s.SessionDate.Date).Distinct().Count() >= 3);

            string healthStatus;
            string healthLabel;
            string alertMessage;

            if (totalResidents == 0)
            {
                healthStatus = "healthy";
                healthLabel = "Sin Residentes en Curso";
                alertMessage = "El asesor no tiene alumnos con anteproyecto aprobado en curso actualmente.";
            }
            else if (totalSessions == 0)
            {
                healthStatus = "critical";
                healthLabel = "Sin Asesorías Registradas";
                alertMessage = $"Tiene {totalResidents} alumno(s) asignado(s) pero no ha registrado ninguna asesoría ({daysWithoutActivity} días).";
            }
            else if (daysWithoutActivity > 21)
            {
                healthStatus = "critical";
                healthLabel = "Inactividad Crítica (> 21 días)";
                alertMessage = $"Han transcurrido {daysWithoutActivity} días sin registrar asesorías con sus {totalResidents} residente(s).";
            }
            else if (daysWithoutActivity >= 15)
            {
                healthStatus = "warning";
                healthLabel = "Alerta Preventiva (15-21 días)";
                alertMessage = $"Lleva {daysWithoutActivity} días sin registrar sesión. Conviene dar seguimiento preventivo.";
            }
            else if (groupedByCreatedDay)
            {
                healthStatus = "irregular";
                healthLabel = "Seguimiento Irregular";
                alertMessage = "Se detectó captura atípica de múltiples sesiones en una misma fecha.";
            }
            else if (daysWithoutActivity < 0)
            {
                healthStatus = "healthy";
                healthLabel = "Al Día (Programada)";
                alertMessage = $"Tiene asesoría programada para el {lastSessionDate!.Value:dd/MM/yyyy}.";
            }
            else
            {
                healthStatus = "healthy";
                healthLabel = "Al Día (< 15 días)";
                alertMessage = daysWithoutActivity switch
                {
                    0 => "Sesión registrada el día de hoy.",
                    1 => "Última sesión registrada el día de ayer.",
                    _ => $"Seguimiento constante (hace {daysWithoutActivity} días)."
                };
            }

            var deptName = adv.DepartmentId > 0 && careers.TryGetValue(adv.DepartmentId, out var dn) ? dn : "División Académica";

            var studentTimelines = new List<AdvisorStudentTimelineDto>();
            foreach (var st in myStudents)
            {
                projectsByStudent.TryGetValue(st.Id, out var proj);
                var studentSessions = mySessions
                    .Where(s => s.Project != null && s.Project.StudentId == st.Id)
                    .OrderBy(s => s.SessionDate)
                    .ToList();

                var stLastSession = studentSessions.LastOrDefault();
                int stDays = 0;
                string stHealth;
                string stAlert;

                if (stLastSession != null)
                {
                    stDays = (int)(now.Date - stLastSession.SessionDate.Date).TotalDays;
                    if (stDays > 21) { stHealth = "critical"; stAlert = $"{stDays} días sin asesoría (atención urgente)"; }
                    else if (stDays >= 15) { stHealth = "warning"; stAlert = $"{stDays} días sin asesoría (alerta preventiva)"; }
                    else if (stDays < 0) { stHealth = "healthy"; stAlert = $"Sesión programada para dentro de {Math.Abs(stDays)} día(s) ({stLastSession.SessionDate:dd/MM/yyyy})"; }
                    else if (stDays == 0) { stHealth = "healthy"; stAlert = "Sesión realizada el día de hoy"; }
                    else if (stDays == 1) { stHealth = "healthy"; stAlert = "Última sesión realizada el día de ayer"; }
                    else { stHealth = "healthy"; stAlert = $"Al corriente (última sesión hace {stDays} días)"; }
                }
                else
                {
                    var assignDate = st.AdvisorAssignedAt ?? adv.CreatedAt;
                    stDays = Math.Max(15, (int)(now.Date - assignDate.Date).TotalDays);
                    stHealth = "critical";
                    stAlert = $"Sin asesorías registradas ({stDays} días desde asignación)";
                }

                studentTimelines.Add(new AdvisorStudentTimelineDto
                {
                    StudentId = st.Id,
                    StudentName = $"{st.FirstName} {st.LastName}".Trim(),
                    StudentControlNumber = st.ControlNumber,
                    ProjectId = proj?.Id,
                    ProjectTitle = proj?.Title ?? "Sin anteproyecto registrado",
                    ProjectStatus = proj?.Status.ToString() ?? "none",
                    TotalSessions = studentSessions.Count,
                    LastSessionDate = stLastSession?.SessionDate,
                    DaysWithoutActivity = stDays,
                    HealthStatus = stHealth,
                    AlertMessage = stAlert,
                    Sessions = studentSessions.Select((s, index) => new StudentAdvisoryDotDto
                    {
                        Id = s.Id,
                        SessionNumber = index + 1,
                        SessionDate = s.SessionDate,
                        TopicsCovered = s.TopicsCovered,
                        StudentAgreements = s.StudentAgreements,
                        CreatedAt = s.CreatedAt,
                        SupervisionNotes = s.ReviewNotes,
                        SupervisedAt = s.ReviewedAt
                    }).ToList()
                });
            }

            metrics.Add(new AdvisorHealthMetricDto
            {
                AdvisorId = adv.Id,
                AdvisorName = adv.FullName,
                AdvisorTitle = adv.Title,
                AdvisorEmail = adv.Email,
                DepartmentId = adv.DepartmentId,
                DepartmentName = deptName,
                TotalAssignedResidents = totalResidents,
                TotalSessions = totalSessions,
                LastSessionDate = lastSessionDate,
                DaysWithoutActivity = daysWithoutActivity,
                HealthStatus = healthStatus,
                HealthLabel = healthLabel,
                AlertMessage = alertMessage,
                Students = studentTimelines
            });
        }

        metrics = metrics
            .OrderBy(m => m.HealthStatus switch { "critical" => 1, "warning" => 2, "irregular" => 3, _ => 4 })
            .ThenByDescending(m => m.DaysWithoutActivity)
            .ToList();

        return new AdvisoryTimelineSummaryDto
        {
            TotalAdvisors = metrics.Count,
            HealthyCount = metrics.Count(m => m.HealthStatus == "healthy"),
            WarningCount = metrics.Count(m => m.HealthStatus == "warning"),
            CriticalCount = metrics.Count(m => m.HealthStatus == "critical"),
            IrregularCount = metrics.Count(m => m.HealthStatus == "irregular"),
            TotalSessions = allSessions.Count,
            ObservedSessionsCount = allSessions.Count(s => !string.IsNullOrWhiteSpace(s.ReviewNotes)),
            AdvisorHealthMetrics = metrics
        };
    }

    private async Task<bool> PersistSupervisionNoteAsync(long id, string? notes, long supervisorId)
    {
        var session = await _context.AdvisorySessions
            .Include(s => s.Project)
                .ThenInclude(p => p!.Student)
            .FirstOrDefaultAsync(s => s.Id == id && s.IsActive);

        if (session == null) return false;

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue
            && (session.Project?.Student == null || session.Project.Student.CareerId != _currentUser.CareerId.Value))
            return false;

        if (_currentUser.Role == UserRole.Coordinator
            && (session.Project?.Student == null || !_currentUser.CareerIds.Contains(session.Project.Student.CareerId)))
            return false;

        var trimmedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        session.ReviewNotes = trimmedNotes;
        session.ReviewStatus = trimmedNotes != null ? "observed" : "pending";
        session.ReviewedAt = trimmedNotes != null ? DateTime.UtcNow : null;
        session.ReviewedBy = trimmedNotes != null ? supervisorId : null;
        session.UpdatedAt = DateTime.UtcNow;
        session.UpdatedBy = supervisorId > 0 ? supervisorId.ToString() : null;

        _context.AdvisorySessions.Update(session);
        await _context.SaveChangesAsync();
        return true;
    }
}
