using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Documents;
using TecNM.Residency.Projects;

using TecNM.Residency.Common.EmailVerification;
using TecNM.Residency.Common.Settings;

namespace TecNM.Residency.Students;

public class StudentService : IStudentService
{
    private readonly AppDbContext _context;
    private readonly IAdvisorRepository _advisorRepository;
    private readonly IProjectRepository _projectRepository;
    private readonly IAuthRepository _authRepository;
    private readonly IRoleService _roleService;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly ISystemSettingService _settingService;
    private readonly IEmailVerificationService _emailVerificationService;
    private readonly IStudentBlockService _blockService;
    private readonly IStudentPresentationLetterService _presentationLetterService;
    private readonly IStudentDocumentDeadlineService _deadlineService;
    private readonly IStudentImportService _importService;

    private readonly string _portalOrigin;

    public StudentService(
        AppDbContext context,
        IAdvisorRepository advisorRepository,
        IProjectRepository projectRepository,
        IAuthRepository authRepository,
        IRoleService roleService,
        ICurrentUserService currentUser,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService,
        ISystemSettingService settingService,
        IEmailVerificationService emailVerificationService,
        IConfiguration? configuration = null,
        Microsoft.AspNetCore.Hosting.IWebHostEnvironment? env = null,
        Microsoft.Extensions.Logging.ILogger<StudentImportService>? importLogger = null,
        IStudentBlockService? blockService = null,
        IStudentPresentationLetterService? presentationLetterService = null,
        IStudentDocumentDeadlineService? deadlineService = null,
        IStudentImportService? importService = null)
    {
        _portalOrigin = (configuration?["Portal:Origin"] ?? "http://localhost:5085").TrimEnd('/');
        _context = context;
        _advisorRepository = advisorRepository;
        _projectRepository = projectRepository;
        _authRepository = authRepository;
        _roleService = roleService;
        _currentUser = currentUser;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
        _settingService = settingService;
        _emailVerificationService = emailVerificationService;
        _blockService = blockService ?? new StudentBlockService(context, currentUser);
        _presentationLetterService = presentationLetterService ?? new StudentPresentationLetterService(context, currentUser, emailQueue, emailTemplateService, settingService);
        _deadlineService = deadlineService ?? new StudentDocumentDeadlineService(context, currentUser, settingService);
        _importService = importService ?? new StudentImportService(context, roleService, currentUser, emailQueue, emailTemplateService, emailVerificationService, configuration, env, importLogger);
    }

    public async Task<Result<PaginatedResult<StudentResponseDto>>> GetPagedAsync(
        PaginationQuery query,
        string? status,
        bool includeInactive = false,
        bool onlyApprovedProject = false,
        long? careerId = null,
        bool excludeEvaluated = false,
        string? assignmentStatus = null,
        string? acceptanceLetterStatus = null,
        string? residencyStage = null,
        long? advisorId = null)
    {
        var paged = await QueryStudentsPagedAsync(query, status, includeInactive, onlyApprovedProject, careerId, excludeEvaluated, assignmentStatus, acceptanceLetterStatus, residencyStage, advisorId);
        var studentIds = paged.Items.Select(s => s.Id).ToList();

        var projects = await _context.Projects.AsNoTracking().Where(p => studentIds.Contains(p.StudentId) && p.IsActive).ToListAsync();

        var projectIds = projects.Select(p => p.Id).ToList();
        var projectDocuments = await GetActiveDocumentsByProjectIdsAsync(
            projectIds,
            DocumentType.CartaAceptacion,
            DocumentType.CartaAprobacion,
            DocumentType.ConstanciaAcreditacion,
            DocumentType.Formato29,
            DocumentType.Formato29V2,
            DocumentType.Formato30);

        var docsByProject = projectDocuments
            .GroupBy(d => d.ProjectId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var projectByStudent = projects
            .GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.Id).First());

        var careerIds = paged.Items.Select(s => s.CareerId).Distinct().ToList();
        var careers = await _context.Careers.Where(c => careerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);

        var dtos = paged.Items.Select(s =>
        {
            var dto = MapToResponseDto(s);
            dto.FullName = $"{s.FirstName} {s.LastName} {s.LastName2}".Trim().Replace("  ", " ");
            dto.Formato29Deadline = s.Formato29Deadline;
            dto.Formato30Deadline = s.Formato30Deadline;
            if (careers.TryGetValue(s.CareerId, out var cName))
            {
                dto.CareerName = cName;
            }

            if (projectByStudent.TryGetValue(s.Id, out var proj))
            {
                dto.HasProject = true;
                dto.ProjectTitle = proj.Title;
                dto.ProjectType = proj.ProjectType;
                dto.ProjectStatus = proj.Status.ToString().ToLowerInvariant();

                bool isInnovatec = !string.IsNullOrWhiteSpace(proj.ProjectType) && proj.ProjectType.Contains("innovatec", StringComparison.OrdinalIgnoreCase);
                bool isHackatec = !string.IsNullOrWhiteSpace(proj.ProjectType) && proj.ProjectType.Contains("hackatec", StringComparison.OrdinalIgnoreCase);
                bool isAccreditation = isInnovatec || isHackatec || (proj.ProjectType != null && proj.ProjectType.StartsWith("acreditacion", StringComparison.OrdinalIgnoreCase));

                dto.IsAccreditation = isAccreditation;
                if (isInnovatec)
                {
                    dto.ExemptionReason = "Omisión InnovaTecNM";
                }
                else if (isHackatec)
                {
                    dto.ExemptionReason = "Omisión HackaTec";
                }
                else if (isAccreditation)
                {
                    dto.ExemptionReason = "Omisión por Acreditación";
                }

                if (docsByProject.TryGetValue(proj.Id, out var pDocs))
                {
                    var acceptanceDoc = pDocs.FirstOrDefault(d => 
                        d.DocumentType == DocumentType.CartaAceptacion ||
                        d.DocumentType == DocumentType.CartaAprobacion ||
                        d.DocumentType == DocumentType.ConstanciaAcreditacion);

                    if (acceptanceDoc != null)
                    {
                        dto.HasAcceptanceLetter = true;
                        dto.AcceptanceLetterStatus = acceptanceDoc.Status.ToString().ToLowerInvariant();
                    }

                    var f29 = pDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29, StringComparison.OrdinalIgnoreCase));
                    var f29v2 = pDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29V2, StringComparison.OrdinalIgnoreCase));
                    var f30 = pDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato30, StringComparison.OrdinalIgnoreCase));

                    dto.Formato29Status = f29?.Status ?? "not_uploaded";
                    dto.Formato29V2Status = f29v2?.Status ?? "not_uploaded";
                    dto.Formato30Status = f30?.Status ?? "not_uploaded";

                    bool f29Approved = f29 != null && string.Equals(f29.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                    dto.CanUploadSecondPhase = f29Approved;

                    bool isDocBlocked = false;
                    if (s.Formato29Deadline.HasValue && DateTime.UtcNow > s.Formato29Deadline.Value && !f29Approved)
                    {
                        isDocBlocked = true;
                    }
                    else if (s.Formato30Deadline.HasValue && DateTime.UtcNow > s.Formato30Deadline.Value)
                    {
                        bool f29v2Approved = f29v2 != null && string.Equals(f29v2.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                        bool f30Approved = f30 != null && string.Equals(f30.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                        if (!f29v2Approved || !f30Approved)
                        {
                            isDocBlocked = true;
                        }
                    }
                    dto.IsDocumentBlocked = isDocBlocked;
                }
                else
                {
                    dto.Formato29Status = "not_uploaded";
                    dto.Formato29V2Status = "not_uploaded";
                    dto.Formato30Status = "not_uploaded";
                    dto.CanUploadSecondPhase = false;
                    if (s.Formato29Deadline.HasValue && DateTime.UtcNow > s.Formato29Deadline.Value)
                    {
                        dto.IsDocumentBlocked = true;
                    }
                }

                // Determinar Estado de las Residencias
                if (proj.Status == ProjectStatus.Completed)
                {
                    dto.ResidencyStage = "Concluido / Evaluado";
                }
                else if (s.AdvisorId.HasValue && (proj.Status == ProjectStatus.Approved || proj.Status == ProjectStatus.InProgress))
                {
                    dto.ResidencyStage = "En Residencia";
                }
                else if (s.AdvisorId.HasValue)
                {
                    dto.ResidencyStage = "Asesor Asignado";
                }
                else if (proj.Status == ProjectStatus.Approved)
                {
                    dto.ResidencyStage = "Dictamen Aprobado";
                }
                else if (proj.Status == ProjectStatus.Rejected)
                {
                    dto.ResidencyStage = "Con Observaciones";
                }
                else if (isAccreditation)
                {
                    dto.ResidencyStage = isInnovatec ? "Acreditación InnovaTecNM" : (isHackatec ? "Acreditación HackaTec" : "Acreditación");
                }
                else if (dto.HasAcceptanceLetter)
                {
                    dto.ResidencyStage = "Carta Cargada";
                }
                else if (proj.Status == ProjectStatus.Pending || proj.Status == ProjectStatus.Proposed || proj.Status == ProjectStatus.UnderReview)
                {
                    dto.ResidencyStage = "Anteproyecto Registrado";
                }
                else if (proj.Status == ProjectStatus.Draft)
                {
                    dto.ResidencyStage = "Borrador";
                }
                else
                {
                    dto.ResidencyStage = "En Proceso";
                }
            }
            else
            {
                dto.HasProject = false;
                dto.ResidencyStage = "Sin Anteproyecto";
            }

            return dto;
        });

        var result = PaginatedResult<StudentResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<StudentResponseDto>>.Success(result);
    }

    public async Task<Result<byte[]>> ExportPdfAsync(
        string? search,
        string? sortBy,
        string? sortDir,
        bool includeInactive = false,
        bool onlyApprovedProject = false,
        long? careerId = null,
        bool excludeEvaluated = false,
        string? assignmentStatus = null,
        string? acceptanceLetterStatus = null,
        string? residencyStage = null,
        long? advisorId = null)
    {
        var students = await GetAllStudentsForExportAsync(search, sortBy, sortDir, includeInactive, onlyApprovedProject, careerId, excludeEvaluated, assignmentStatus, acceptanceLetterStatus, residencyStage, advisorId);
        var definition = new PdfTableDefinition
        {
            Title = "Directorio de Estudiantes Residentes - TecNM Campus Monclova",
            Headers = new List<string> { "No. Control", "Nombre", "Correo", "Carrera", "Promedio", "Estado", "Creado el", "Actualizado el" },
            Rows = students.Select(s => new List<string>
            {
                s.ControlNumber,
                $"{s.FirstName} {s.LastName} {s.LastName2 ?? ""}".Trim(),
                s.Email,
                s.CareerId.ToString(),
                s.Gpa.ToString("0.0"),
                s.IsActive ? "Activo" : "Inactivo",
                s.CreatedAt.ToString("dd/MM/yyyy"),
                s.UpdatedAt.ToString("dd/MM/yyyy")
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    public async Task<Result<List<StudentOptionDto>>> GetOptionsAsync()
    {
        var students = await GetStudentOptionsAsync();
        var dtos = students.Select(s => new StudentOptionDto
        {
            Id = s.Id,
            ControlNumber = s.ControlNumber,
            FullName = $"{s.FirstName} {s.LastName}".Trim()
        }).ToList();

        return Result<List<StudentOptionDto>>.Success(dtos);
    }

    public async Task<Result<StudentResponseDto>> GetByIdAsync(long id)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,id);
        if (student is null)
            return Result<StudentResponseDto>.Failure("Estudiante no encontrado", 404);

        var dto = MapToResponseDto(student);
        dto.CareerName = await _context.Careers.Where(c => c.Id == student.CareerId).Select(c => c.Name).FirstOrDefaultAsync();
        var project = await _projectRepository.GetByStudentIdAsync(id);
        await EnrichWithProjectDetailsAsync(dto, student, project);

        return Result<StudentResponseDto>.Success(dto);
    }

    public async Task<Result<StudentResponseDto>> GetMeAsync(long userId)
    {
        var email = _currentUser.Email;
        if (string.IsNullOrWhiteSpace(email) && userId <= 0)
            return Result<StudentResponseDto>.Failure("Sesión no autenticada.", 401);

        var student = !string.IsNullOrWhiteSpace(email)
            ? await _context.FindAccessibleStudentByEmailAsync(_currentUser, email)
            : await _context.FindAccessibleStudentByIdAsync(_currentUser,userId);
        if (student is null)
            return Result<StudentResponseDto>.Failure("No se encontró un perfil de estudiante asociado a tu cuenta.", 404);

        var dto = MapToResponseDto(student);
        var project = await _projectRepository.GetByStudentIdAsync(student.Id);
        await EnrichWithProjectDetailsAsync(dto, student, project);

        return Result<StudentResponseDto>.Success(dto);
    }

    private async Task EnrichWithProjectDetailsAsync(StudentResponseDto dto, Student student, Project? project)
    {
        if (project != null && project.IsActive)
        {
            dto.HasProject = true;
            dto.ProjectId = project.Id;
            dto.ProjectTitle = project.Title;
            dto.ProjectType = project.ProjectType;
            dto.ProjectStatus = project.Status.ToString().ToLowerInvariant();

            bool isInnovatec = !string.IsNullOrWhiteSpace(project.ProjectType) && project.ProjectType.Contains("innovatec", StringComparison.OrdinalIgnoreCase);
            bool isHackatec = !string.IsNullOrWhiteSpace(project.ProjectType) && project.ProjectType.Contains("hackatec", StringComparison.OrdinalIgnoreCase);
            bool isAccreditation = isInnovatec || isHackatec || (project.ProjectType != null && project.ProjectType.StartsWith("acreditacion", StringComparison.OrdinalIgnoreCase));
            dto.IsAccreditation = isAccreditation;
            if (isInnovatec) dto.ExemptionReason = "Omisión InnovaTecNM";
            else if (isHackatec) dto.ExemptionReason = "Omisión HackaTec";
            else if (isAccreditation) dto.ExemptionReason = "Omisión por Acreditación";

            var doc = await GetFirstActiveDocumentByProjectAndTypesAsync(
                project.Id,
                DocumentType.CartaAceptacion,
                DocumentType.CartaAprobacion,
                DocumentType.ConstanciaAcreditacion);

            if (doc != null)
            {
                dto.HasAcceptanceLetter = true;
                dto.AcceptanceLetterStatus = doc.Status.ToString().ToLowerInvariant();
            }

            // Determinar Estado de las Residencias
            if (project.Status == ProjectStatus.Completed)
            {
                dto.ResidencyStage = "Concluido / Evaluado";
            }
            else if (student.AdvisorId.HasValue && (project.Status == ProjectStatus.Approved || project.Status == ProjectStatus.InProgress))
            {
                dto.ResidencyStage = "En Residencia";
            }
            else if (student.AdvisorId.HasValue)
            {
                dto.ResidencyStage = "Asesor Asignado";
            }
            else if (project.Status == ProjectStatus.Approved)
            {
                dto.ResidencyStage = "Dictamen Aprobado";
            }
            else if (project.Status == ProjectStatus.Rejected)
            {
                dto.ResidencyStage = "Con Observaciones";
            }
            else if (isAccreditation)
            {
                dto.ResidencyStage = isInnovatec ? "Acreditación InnovaTecNM" : (isHackatec ? "Acreditación HackaTec" : "Acreditación");
            }
            else if (dto.HasAcceptanceLetter)
            {
                dto.ResidencyStage = "Carta Cargada";
            }
            else if (project.Status == ProjectStatus.Pending || project.Status == ProjectStatus.Proposed || project.Status == ProjectStatus.UnderReview)
            {
                dto.ResidencyStage = "Anteproyecto Registrado";
            }
            else if (project.Status == ProjectStatus.Draft)
            {
                dto.ResidencyStage = "Borrador";
            }
            else
            {
                dto.ResidencyStage = "En Proceso";
            }
        }
        else
        {
            dto.HasProject = false;
            dto.ResidencyStage = "Sin Anteproyecto";
        }
    }

    public async Task<Result<StudentResponseDto>> CreateAsync(CreateStudentDto dto)
    {
        var cleanControlNum = StringSanitizer.SanitizeControlNumber(dto.ControlNumber);
        if (string.IsNullOrWhiteSpace(cleanControlNum))
            return Result<StudentResponseDto>.Failure("El número de control es obligatorio.", 400);

        var emailCheck = await _emailVerificationService.ValidateAndVerifyEmailAsync(dto.Email);
        if (!emailCheck.IsSuccess)
            return Result<StudentResponseDto>.Failure(emailCheck.ErrorMessage!, emailCheck.StatusCode ?? 400);

        var cleanEmail = emailCheck.Data!;
        var cleanFirstName = StringSanitizer.SanitizeText(dto.FirstName);
        var cleanLastName = StringSanitizer.SanitizeText(dto.LastName);
        var cleanLastName2 = string.IsNullOrWhiteSpace(dto.LastName2) ? null : StringSanitizer.SanitizeText(dto.LastName2);

        var existingStudent = await GetStudentByControlNumberAsync(cleanControlNum);
        if (existingStudent is not null)
            return Result<StudentResponseDto>.Failure("El número de control ya se encuentra registrado", 400);

        var emailInUse = await IsEmailInUseAsync(_context, cleanEmail);
        if (emailInUse)
            return Result<StudentResponseDto>.Failure("El correo electrónico ya está registrado", 400);

        await _roleService.EnsureUserRoleAsync(cleanEmail, "student", _currentUser.UserId);

        var newStudent = new Student
        {
            Email = cleanEmail,
            ControlNumber = cleanControlNum,
            FirstName = cleanFirstName,
            LastName = cleanLastName,
            LastName2 = cleanLastName2,
            CareerId = dto.CareerId,
            AcademicPeriodId = dto.AcademicPeriodId,
            Gpa = dto.Gpa,
            IsActive = true,
            CreatedBy = _currentUser.Email
        };

        var createdStudent = await AddStudentAsync(newStudent);

        await UpsertStudentRequirementsAsync(
            _context,
            _currentUser,
            createdStudent,
            dto.HasComplementaryActivities,
            dto.HasSocialService,
            dto.HasSpecialRequirements,
            dto.HasRequiredSemester,
            "manual");

        // Check requirements and auto-block if any is false
        await CheckAndApplyAutoBlockAsync(_context, _currentUser, createdStudent);

        // Enqueue Welcome Email
        var loginUrl = $"{_portalOrigin}/auth/login";
        var welcomeEmail = _emailTemplateService.BuildWelcomeEmail(
            $"{newStudent.FirstName} {newStudent.LastName}".Trim(),
            newStudent.ControlNumber,
            cleanEmail,
            loginUrl
        );
        _emailQueue.Enqueue(welcomeEmail);

        return Result<StudentResponseDto>.Success(MapToResponseDto(createdStudent));
    }

    internal static async Task CheckAndApplyAutoBlockAsync(AppDbContext context, ICurrentUserService currentUser, Student student)
    {
        var failedRequirements = new List<string>();

        if (!student.HasComplementaryActivities)
            failedRequirements.Add("Actividades Complementarias");
        if (!student.HasSocialService)
            failedRequirements.Add("Servicio Social");
        if (!student.HasSpecialRequirements)
            failedRequirements.Add("Especiales");
        if (!student.HasRequiredSemester)
            failedRequirements.Add("Semestre requerido");

        var activeBlock = await context.StudentBlocks
            .Where(b => b.StudentId == student.Id && b.IsActive)
            .OrderByDescending(b => b.BlockedAt)
            .FirstOrDefaultAsync();

        if (failedRequirements.Count > 0)
        {
            var reason = $"El estudiante no cumple con los siguientes requisitos obligatorios: {string.Join(", ", failedRequirements)}. No podrá acceder al sistema hasta regularizar su situación.";
            if (activeBlock == null)
            {
                await context.StudentBlocks.AddAsync(new StudentBlock
                {
                    StudentId = student.Id,
                    Reason = reason,
                    BlockedByEmail = currentUser.Email ?? "sistema@monclova.tecnm.mx",
                    BlockedAt = DateTime.UtcNow,
                    IsActive = true
                });
                await context.SaveChangesAsync();
            }
            else if (!activeBlock.Reason.StartsWith("[Bloqueo manual]"))
            {
                activeBlock.Reason = reason;
                activeBlock.BlockedAt = DateTime.UtcNow;
                activeBlock.BlockedByEmail = currentUser.Email ?? "sistema@monclova.tecnm.mx";
                context.StudentBlocks.Update(activeBlock);
                await context.SaveChangesAsync();
            }
        }
        else if (activeBlock != null && !activeBlock.Reason.StartsWith("[Bloqueo manual]"))
        {
            activeBlock.IsActive = false;
            activeBlock.UnblockedAt = DateTime.UtcNow;
            activeBlock.UnblockedByEmail = currentUser.Email ?? "sistema@monclova.tecnm.mx";
            context.StudentBlocks.Update(activeBlock);
            await context.SaveChangesAsync();
        }
    }

    public async Task<Result<StudentResponseDto>> UpdateAsync(long id, UpdateStudentDto dto)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,id);
        if (student is null)
            return Result<StudentResponseDto>.Failure("Estudiante no encontrado", 404);

        student.FirstName = StringSanitizer.SanitizeText(dto.FirstName);
        student.LastName = StringSanitizer.SanitizeText(dto.LastName);
        student.LastName2 = string.IsNullOrWhiteSpace(dto.LastName2) ? null : StringSanitizer.SanitizeText(dto.LastName2);
        student.AcademicPeriodId = dto.AcademicPeriodId;
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            student.CareerId = _currentUser.CareerId.Value;
        }
        else if (dto.CareerId > 0)
        {
            student.CareerId = dto.CareerId;
        }
        student.Gpa = dto.Gpa;
        student.UpdatedAt = DateTime.UtcNow;
        student.UpdatedBy = _currentUser.Email;

        await UpdateStudentAsync(student);

        await UpsertStudentRequirementsAsync(
            _context,
            _currentUser,
            student,
            dto.HasComplementaryActivities,
            dto.HasSocialService,
            dto.HasSpecialRequirements,
            dto.HasRequiredSemester,
            "manual");

        // Re-check requirements on update
        await CheckAndApplyAutoBlockAsync(_context, _currentUser, student);

        return Result<StudentResponseDto>.Success(MapToResponseDto(student));
    }

    public async Task<Result<bool>> SoftDeleteAsync(long id, long deletedByUserId)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,id);
        if (student is null)
            return Result<bool>.Failure("Estudiante no encontrado", 404);

        student.IsActive = false;
        student.DeletedAt = DateTime.UtcNow;
        student.DeletedBy = _currentUser.Email;

        await UpdateStudentAsync(student);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ReactivateAsync(long id)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,id);
        if (student is null)
            return Result<bool>.Failure("Estudiante no encontrado", 404);

        student.IsActive = true;
        student.DeletedAt = null;
        student.DeletedBy = null;

        await UpdateStudentAsync(student);
        return Result<bool>.Success(true);
    }

    public async Task<Result<StudentResponseDto>> AssignAdvisorAsync(long studentId, long advisorId)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,studentId);
        if (student is null)
            return Result<StudentResponseDto>.Failure("Estudiante no encontrado o fuera del alcance de tu carrera.", 404);

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue && student.CareerId != _currentUser.CareerId.Value)
        {
            return Result<StudentResponseDto>.Failure("No tienes permiso para asignar asesores a estudiantes de otra carrera.", 403);
        }

        // Temporalmente deshabilitado: límite de tiempo de 1 semana para cambiar asesor asignado
        /*
        if (student.AdvisorId.HasValue && student.AdvisorId.Value != advisorId)
        {
            var assignedAt = student.AdvisorAssignedAt ?? student.UpdatedAt;
            if ((DateTime.UtcNow - assignedAt).TotalDays > 7 && _currentUser.Role == UserRole.CareerHead && !_currentUser.IsInRole(UserRole.Admin))
            {
                return Result<StudentResponseDto>.Failure("No se puede cambiar el asesor asignado porque ha superado la vigencia máxima permitida de 1 semana (7 días).", 400);
            }
        }
        */

        var advisor = await _advisorRepository.GetByIdAsync(advisorId);
        if (advisor is null)
            return Result<StudentResponseDto>.Failure("Asesor institucional no encontrado.", 404);

        var project = await _projectRepository.GetByStudentIdAsync(studentId);
        if (project is null || !project.IsActive)
        {
            return Result<StudentResponseDto>.Failure("No se puede asignar un asesor sin que el estudiante cuente con un anteproyecto registrado.", 400);
        }

        bool isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec"
            || (!string.IsNullOrWhiteSpace(project.ProjectType) && (project.ProjectType.Contains("innovatec", StringComparison.OrdinalIgnoreCase) || project.ProjectType.Contains("hackatec", StringComparison.OrdinalIgnoreCase)));
        bool hasValidDoc = false;

        if (isAccreditation)
        {
            // Para eventos institucionales (InnovaTecNM / HackaTec), la carta de aceptación es omitida por acreditación
            hasValidDoc = true;
        }
        else
        {
            hasValidDoc = await HasActiveDocumentByProjectAndTypesAsync(
                project.Id,
                DocumentType.CartaAceptacion,
                DocumentType.CartaAprobacion);
        }

        if (!hasValidDoc)
        {
            return Result<StudentResponseDto>.Failure("No se puede asignar un asesor: el anteproyecto no cuenta con carta de aceptación oficial registrada.", 400);
        }

        student.AdvisorId = advisor.Id;
        student.Advisor = advisor;
        student.AdvisorAssignedAt = DateTime.UtcNow;
        student.UpdatedAt = DateTime.UtcNow;
        student.UpdatedBy = _currentUser.Email;

        await UpdateStudentAsync(student);

        project.AdvisorId = advisor.Id;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;
        await _projectRepository.UpdateAsync(project);

        return Result<StudentResponseDto>.Success(MapToResponseDto(student));
    }

    public async Task<Result<StudentResponseDto>> UnassignAdvisorAsync(long studentId)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,studentId);
        if (student is null)
            return Result<StudentResponseDto>.Failure("Estudiante no encontrado o fuera del alcance de tu carrera.", 404);

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue && student.CareerId != _currentUser.CareerId.Value)
        {
            return Result<StudentResponseDto>.Failure("No tienes permiso para desasignar asesores a estudiantes de otra carrera.", 403);
        }

        if (!student.AdvisorId.HasValue)
        {
            return Result<StudentResponseDto>.Failure("El estudiante no tiene un asesor asignado actualmente.", 400);
        }

        // Temporalmente deshabilitado: límite de tiempo de 1 semana para desasignar asesor
        /*
        var assignedAt = student.AdvisorAssignedAt ?? student.UpdatedAt;
        if ((DateTime.UtcNow - assignedAt).TotalDays > 7 && _currentUser.Role == UserRole.CareerHead && !_currentUser.IsInRole(UserRole.Admin))
        {
            return Result<StudentResponseDto>.Failure("No se puede desasignar el asesor porque la asignación actual ha superado la vigencia máxima permitida de 1 semana (7 días).", 400);
        }
        */

        student.AdvisorId = null;
        student.Advisor = null;
        student.AdvisorAssignedAt = null;
        student.UpdatedAt = DateTime.UtcNow;
        student.UpdatedBy = _currentUser.Email;
        await UpdateStudentAsync(student);

        var project = await _projectRepository.GetByStudentIdAsync(studentId);
        if (project is not null)
        {
            project.AdvisorId = null;
            project.UpdatedAt = DateTime.UtcNow;
            project.UpdatedBy = _currentUser.Email;
            await _projectRepository.UpdateAsync(project);
        }

        return Result<StudentResponseDto>.Success(MapToResponseDto(student));
    }

    public async Task<Result<int>> BatchAssignAdvisorAsync(long advisorId, List<long> studentIds)
    {
        if (studentIds is null || studentIds.Count == 0)
            return Result<int>.Failure("Debe proporcionar al menos un estudiante para asignar.", 400);

        var advisor = await _advisorRepository.GetByIdAsync(advisorId);
        if (advisor is null)
            return Result<int>.Failure("Asesor no encontrado.", 404);

        int updatedCount = 0;
        foreach (var sid in studentIds)
        {
            var student = await _context.FindAccessibleStudentByIdAsync(_currentUser,sid);
            if (student is not null)
            {
                if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue && student.CareerId != _currentUser.CareerId.Value)
                {
                    continue;
                }

                var project = await _projectRepository.GetByStudentIdAsync(sid);
                if (project is null || !project.IsActive)
                {
                    continue; // Omitir: requiere anteproyecto
                }

                bool isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec"
                    || (!string.IsNullOrWhiteSpace(project.ProjectType) && (project.ProjectType.Contains("innovatec", StringComparison.OrdinalIgnoreCase) || project.ProjectType.Contains("hackatec", StringComparison.OrdinalIgnoreCase)));
                bool hasDoc = false;

                if (isAccreditation)
                {
                    hasDoc = true;
                }
                else
                {
                    hasDoc = await HasActiveDocumentByProjectAndTypesAsync(
                        project.Id,
                        DocumentType.CartaAceptacion,
                        DocumentType.CartaAprobacion);
                }

                if (!hasDoc)
                {
                    continue; // Omitir: requiere carta de aceptación oficial
                }

                // Temporalmente deshabilitado: límite de tiempo de 1 semana en asignación masiva
                /*
                if (student.AdvisorId.HasValue && student.AdvisorId.Value != advisorId)
                {
                    var assignedAt = student.AdvisorAssignedAt ?? student.UpdatedAt;
                    if ((DateTime.UtcNow - assignedAt).TotalDays > 7 && _currentUser.Role == UserRole.CareerHead && !_currentUser.IsInRole(UserRole.Admin))
                    {
                        continue; // Omitir si la vigencia previa supera 1 semana
                    }
                }
                */

                student.AdvisorId = advisor.Id;
                student.Advisor = advisor;
                student.AdvisorAssignedAt = DateTime.UtcNow;
                student.UpdatedAt = DateTime.UtcNow;
                student.UpdatedBy = _currentUser.Email;
                await UpdateStudentAsync(student);

                project.AdvisorId = advisor.Id;
                project.UpdatedAt = DateTime.UtcNow;
                project.UpdatedBy = _currentUser.Email;
                await _projectRepository.UpdateAsync(project);

                updatedCount++;
            }
        }

        if (updatedCount == 0)
        {
            return Result<int>.Failure("No se pudo asignar el asesor a ninguno de los estudiantes seleccionados.", 400);
        }

        return Result<int>.Success(updatedCount);
    }

    public Task<Result<BatchImportResultDto>> ImportExcelAsync(Microsoft.AspNetCore.Http.IFormFile file) =>
        _importService.ImportExcelAsync(file);

    public Task<byte[]> GetExcelTemplateAsync() =>
        _importService.GetExcelTemplateAsync();

    public Task<Result<int>> SendMassPresentationLettersAsync() =>
        _presentationLetterService.SendMassPresentationLettersAsync();

    public Task<Result<bool>> SendPresentationLetterAsync(long studentId) =>
        _presentationLetterService.SendPresentationLetterAsync(studentId);

    public Task<Result<byte[]>> GetPresentationLetterPdfAsync(long studentId) =>
        _presentationLetterService.GetPresentationLetterPdfAsync(studentId);

    public Task<Result<bool>> BlockStudentAsync(long studentId, string reason) =>
        _blockService.BlockStudentAsync(studentId, reason);

    public Task<Result<bool>> UnblockStudentAsync(long studentId) =>
        _blockService.UnblockStudentAsync(studentId);

    public Task<Result<List<StudentBlock>>> GetBlockHistoryAsync(long studentId) =>
        _blockService.GetBlockHistoryAsync(studentId);

    public Task<Result<StudentDeadlineInfoDto>> GetStudentDocumentDeadlinesAsync(long id) =>
        _deadlineService.GetStudentDocumentDeadlinesAsync(id);

    public Task<Result<StudentDeadlineInfoDto>> GetMyDocumentDeadlinesAsync(long userId) =>
        _deadlineService.GetMyDocumentDeadlinesAsync(userId);

    public Task<Result<bool>> UpdateStudentDocumentDeadlinesAsync(long id, UpdateStudentDocumentDeadlinesDto dto) =>
        _deadlineService.UpdateStudentDocumentDeadlinesAsync(id, dto);

    public Task<Result<StudentFormatDocumentsDto>> GetStudentFormatDocumentsAsync(long id) =>
        _deadlineService.GetStudentFormatDocumentsAsync(id);

    public Task<Result<GlobalDocumentDeadlinesDto>> GetGlobalDocumentDeadlinesAsync() =>
        _deadlineService.GetGlobalDocumentDeadlinesAsync();

    public Task<Result<bool>> UpdateGlobalDocumentDeadlinesAsync(GlobalDocumentDeadlinesDto dto, long userId) =>
        _deadlineService.UpdateGlobalDocumentDeadlinesAsync(dto, userId);

    private static StudentResponseDto MapToResponseDto(Student student)
    {
        var activeBlock = student.Blocks?.FirstOrDefault(b => b.IsActive);

        return new StudentResponseDto
        {
            Id = student.Id,
            UserId = student.Id,
            ControlNumber = student.ControlNumber,
            FirstName = student.FirstName,
            LastName = student.LastName,
            LastName2 = student.LastName2,
            FullName = $"{student.FirstName} {student.LastName} {student.LastName2}".Trim().Replace("  ", " "),
            CareerId = student.CareerId,
            CareerName = null,
            AdvisorId = student.AdvisorId,
            AdvisorAssignedAt = student.AdvisorAssignedAt,
            AdvisorName = student.Advisor?.FullName,
            AcademicPeriodId = student.AcademicPeriodId,
            Email = student.Email,
            Gpa = student.Gpa,
            IsPresentationLetterSent = student.IsPresentationLetterSent,
            PresentationLetterSentAt = student.PresentationLetterSentAt,

            HasComplementaryActivities = student.HasComplementaryActivities,
            HasSocialService = student.HasSocialService,
            HasSpecialRequirements = student.HasSpecialRequirements,
            HasRequiredSemester = student.HasRequiredSemester,

            IsBlocked = activeBlock != null,
            BlockReason = activeBlock?.Reason,

            IsActive = student.IsActive,
            IsVisible = student.IsVisible,
            DisplayOrder = student.DisplayOrder,
            CreatedAt = student.CreatedAt,
            UpdatedAt = student.UpdatedAt,
            CreatedBy = student.CreatedBy,
            UpdatedBy = student.UpdatedBy,
            DeletedBy = student.DeletedBy,
            DeletedAt = student.DeletedAt
        };
    }

    internal static async Task UpsertStudentRequirementsAsync(
        AppDbContext context,
        ICurrentUserService currentUser,
        Student student,
        bool hasComp,
        bool hasSoc,
        bool hasSpec,
        bool hasSem,
        string source,
        bool updateComp = true,
        bool updateSoc = true,
        bool updateSpec = true,
        bool updateSem = true)
    {
        var reqs = await EnsureDefaultEligibilityRequirementsAsync(context);

        var existing = await context.StudentRequirementStatuses.Include(s => s.Requirement).Where(s => s.StudentId == student.Id).ToListAsync();

        var updates = new List<(string Code, bool Value, bool ShouldUpdate)>
        {
            ("COMPLEMENTARY_ACTIVITIES", hasComp, updateComp),
            ("SOCIAL_SERVICE", hasSoc, updateSoc),
            ("NO_SPECIAL_COURSES", hasSpec, updateSpec),
            ("REQUIRED_SEMESTER", hasSem, updateSem)
        };

        var now = DateTime.UtcNow;
        var verifier = currentUser.Email;

        foreach (var (code, value, shouldUpdate) in updates)
        {
            if (!shouldUpdate) continue;
            var req = reqs.FirstOrDefault(r => r.Code == code);
            if (req == null) continue;

            var status = existing.FirstOrDefault(e => e.RequirementId == req.Id);
            if (status == null)
            {
                status = new StudentRequirementStatus
                {
                    StudentId = student.Id,
                    RequirementId = req.Id,
                    IsMet = value,
                    Source = source,
                    VerifiedAt = now,
                    VerifiedByEmail = verifier,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now,
                    Requirement = req
                };
                context.StudentRequirementStatuses.Add(status);
                existing.Add(status);
            }
            else
            {
                status.IsMet = value;
                status.Source = source;
                status.VerifiedAt = now;
                status.VerifiedByEmail = verifier;
                status.UpdatedAt = now;
            }
        }

        await context.SaveChangesAsync();
        student.RequirementStatuses = existing;
    }

    internal static async Task<bool> IsEmailInUseAsync(AppDbContext context, string email)
    {
        var cleanEmail = (email ?? "").Trim().ToLowerInvariant();
        return await context.UserRoles.AnyAsync(ur => ur.Email.ToLower() == cleanEmail && ur.IsActive)
            || await context.Students.AnyAsync(s => s.Email.ToLower() == cleanEmail && s.IsActive)
            || await context.Advisors.AnyAsync(a => a.Email.ToLower() == cleanEmail && a.IsActive)
            || await context.CareerHeads.AnyAsync(c => c.Email.ToLower() == cleanEmail && c.IsActive);
    }

    private async Task<Student?> GetStudentByControlNumberAsync(string controlNumber)
    {
        var clean = (controlNumber ?? "").Trim().ToUpperInvariant();
        var student = await _context.Students
            .Include(s => s.RequirementStatuses)
                .ThenInclude(rs => rs.Requirement)
            .FirstOrDefaultAsync(s => s.ControlNumber.ToUpper() == clean);

        return await _context.IsAccessibleToAsync(_currentUser, student) ? student : null;
    }

    private async Task<Student> AddStudentAsync(Student student)
    {
        await _context.Students.AddAsync(student);
        await _context.SaveChangesAsync();
        return student;
    }

    private async Task UpdateStudentAsync(Student student)
    {
        _context.Students.Update(student);
        await _context.SaveChangesAsync();
    }

    private async Task<StudentBlock?> GetActiveBlockAsync(long studentId) =>
        await _context.StudentBlocks
            .Where(b => b.StudentId == studentId && b.IsActive)
            .OrderByDescending(b => b.BlockedAt)
            .FirstOrDefaultAsync();

    private async Task<StudentBlock> AddBlockAsync(StudentBlock block)
    {
        await _context.StudentBlocks.AddAsync(block);
        await _context.SaveChangesAsync();
        return block;
    }

    private async Task UpdateBlockAsync(StudentBlock block)
    {
        _context.StudentBlocks.Update(block);
        await _context.SaveChangesAsync();
    }

    private async Task<List<Document>> GetActiveDocumentsByProjectIdsAsync(List<long> projectIds, params string[] documentTypes) =>
        await _context.Documents
            .AsNoTracking()
            .Where(d => projectIds.Contains(d.ProjectId) && d.IsActive && documentTypes.Contains(d.DocumentType))
            .OrderByDescending(d => d.Id)
            .ToListAsync();

    private async Task<Document?> GetFirstActiveDocumentByProjectAndTypesAsync(long projectId, params string[] documentTypes) =>
        await _context.Documents
            .FirstOrDefaultAsync(d => d.ProjectId == projectId && d.IsActive && documentTypes.Contains(d.DocumentType));

    private async Task<bool> HasActiveDocumentByProjectAndTypesAsync(long projectId, params string[] documentTypes) =>
        await _context.Documents
            .AnyAsync(d => d.ProjectId == projectId && d.IsActive && documentTypes.Contains(d.DocumentType));

    internal static async Task<List<EligibilityRequirement>> EnsureDefaultEligibilityRequirementsAsync(AppDbContext context)
    {
        var reqs = await context.EligibilityRequirements.Where(r => r.IsActive).ToListAsync();
        if (reqs.Count == 0)
        {
            var seeds = new[]
            {
                new EligibilityRequirement { Code = "SOCIAL_SERVICE", Name = "Servicio Social", IsActive = true, DisplayOrder = 1 },
                new EligibilityRequirement { Code = "COMPLEMENTARY_ACTIVITIES", Name = "Actividades Complementarias", IsActive = true, DisplayOrder = 2 },
                new EligibilityRequirement { Code = "NO_SPECIAL_COURSES", Name = "Sin Cursos Especiales", IsActive = true, DisplayOrder = 3 },
                new EligibilityRequirement { Code = "REQUIRED_SEMESTER", Name = "Semestre / Créditos Requeridos", IsActive = true, DisplayOrder = 4 }
            };
            context.EligibilityRequirements.AddRange(seeds);
            await context.SaveChangesAsync();
            reqs = seeds.ToList();
        }
        return reqs;
    }

    private IQueryable<Student> BuildStudentFilterQuery(
        IQueryable<Student> q,
        long? careerId,
        long? advisorId,
        bool onlyApprovedProject,
        bool excludeEvaluated,
        string? assignmentStatus,
        string? acceptanceLetterStatus,
        string? residencyStage,
        string? search)
    {
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            var myAdvisorId = _context.Advisors.Where(a => a.Email.ToLower() == (_currentUser.Email ?? "").ToLower()).Select(a => (long?)a.Id).FirstOrDefault();
            if (careerId.HasValue && careerId.Value > 0)
                q = q.Where(s => s.CareerId == careerId.Value);
            else if (!advisorId.HasValue || advisorId.Value <= 0)
                q = myAdvisorId.HasValue
                    ? q.Where(s => s.CareerId == _currentUser.CareerId.Value || s.AdvisorId == myAdvisorId.Value)
                    : q.Where(s => s.CareerId == _currentUser.CareerId.Value);
        }
        else if (_currentUser.Role == UserRole.Coordinator)
        {
            var allowedCareerIds = _currentUser.CareerIds;
            q = careerId.HasValue && careerId.Value > 0
                ? (allowedCareerIds.Contains(careerId.Value) ? q.Where(s => s.CareerId == careerId.Value) : q.Where(s => false))
                : q.Where(s => allowedCareerIds.Contains(s.CareerId));
        }
        else if (careerId.HasValue && careerId.Value > 0)
        {
            q = q.Where(s => s.CareerId == careerId.Value);
        }

        if (advisorId.HasValue && advisorId.Value > 0)
            q = q.Where(s => s.AdvisorId == advisorId.Value || _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.AdvisorId == advisorId.Value));

        if (onlyApprovedProject)
        {
            var approvedStatuses = new[] { ProjectStatus.Approved, ProjectStatus.InProgress, ProjectStatus.Completed };
            var approvedStudentIds = _context.Projects.Where(p => p.IsActive && approvedStatuses.Contains(p.Status)).Select(p => p.StudentId);
            q = q.Where(s => approvedStudentIds.Contains(s.Id));
        }

        if (excludeEvaluated)
        {
            var completedStudentIds = _context.Projects.Where(p => p.IsActive && p.Status == ProjectStatus.Completed).Select(p => p.StudentId);
            q = q.Where(s => !completedStudentIds.Contains(s.Id));
        }

        if (!string.IsNullOrWhiteSpace(assignmentStatus) && !assignmentStatus.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (assignmentStatus.Equals("unassigned", StringComparison.OrdinalIgnoreCase)) q = q.Where(s => !s.AdvisorId.HasValue);
            else if (assignmentStatus.Equals("assigned", StringComparison.OrdinalIgnoreCase)) q = q.Where(s => s.AdvisorId.HasValue);
        }

        if (!string.IsNullOrWhiteSpace(acceptanceLetterStatus) && !acceptanceLetterStatus.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (acceptanceLetterStatus.Equals("uploaded", StringComparison.OrdinalIgnoreCase))
            {
                q = q.Where(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive)
                    .Any(p => _context.Documents.Any(d => d.ProjectId == p.Id && d.IsActive &&
                        (d.DocumentType == "CartaAceptacion" || d.DocumentType == "carta_aceptacion" ||
                         d.DocumentType == "CartaAprobacion" || d.DocumentType == "carta_aprobacion" ||
                         d.DocumentType == "ConstanciaAcreditacion" || d.DocumentType == "constancia_acreditacion"))));
            }
            else if (acceptanceLetterStatus.Equals("exempt", StringComparison.OrdinalIgnoreCase))
            {
                q = q.Where(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive)
                    .Any(p => (p.ProjectType != null && (p.ProjectType.ToLower().Contains("innovatec") || p.ProjectType.ToLower().Contains("hackatec") || p.ProjectType.ToLower().StartsWith("acreditacion"))) ||
                              (p.Title != null && (p.Title.ToLower().Contains("innovatec") || p.Title.ToLower().Contains("hackatec")))));
            }
            else if (acceptanceLetterStatus.Equals("pending", StringComparison.OrdinalIgnoreCase))
            {
                q = q.Where(s => !_context.Projects.Where(p => p.StudentId == s.Id && p.IsActive)
                    .Any(p => _context.Documents.Any(d => d.ProjectId == p.Id && d.IsActive &&
                        (d.DocumentType == "CartaAceptacion" || d.DocumentType == "carta_aceptacion" ||
                         d.DocumentType == "CartaAprobacion" || d.DocumentType == "carta_aprobacion" ||
                         d.DocumentType == "ConstanciaAcreditacion" || d.DocumentType == "constancia_acreditacion"))) &&
                    !_context.Projects.Where(p => p.StudentId == s.Id && p.IsActive)
                    .Any(p => (p.ProjectType != null && (p.ProjectType.ToLower().Contains("innovatec") || p.ProjectType.ToLower().Contains("hackatec") || p.ProjectType.ToLower().StartsWith("acreditacion"))) ||
                              (p.Title != null && (p.Title.ToLower().Contains("innovatec") || p.Title.ToLower().Contains("hackatec")))));
            }
        }

        if (!string.IsNullOrWhiteSpace(residencyStage) && !residencyStage.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var stage = residencyStage.Trim();
            if (stage.Equals("Sin Anteproyecto", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => !_context.Projects.Any(p => p.StudentId == s.Id && p.IsActive));
            else if (stage.Equals("Borrador", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.Status == ProjectStatus.Draft));
            else if (stage.Equals("Anteproyecto Registrado", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive &&
                    (p.Status == ProjectStatus.Pending || p.Status == ProjectStatus.Proposed || p.Status == ProjectStatus.UnderReview)));
            else if (stage.Equals("Dictamen Aprobado", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => !s.AdvisorId.HasValue && _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.Status == ProjectStatus.Approved));
            else if (stage.Equals("Asesor Asignado", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => s.AdvisorId.HasValue);
            else if (stage.Equals("En Residencia", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => s.AdvisorId.HasValue && _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive &&
                    (p.Status == ProjectStatus.Approved || p.Status == ProjectStatus.InProgress)));
            else if (stage.Equals("Con Observaciones", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.Status == ProjectStatus.Rejected));
            else if (stage.Equals("Concluido / Evaluado", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.Status == ProjectStatus.Completed));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(s => s.ControlNumber.ToLower().Contains(term)
                             || s.FirstName.ToLower().Contains(term)
                             || s.LastName.ToLower().Contains(term)
                             || s.Email.ToLower().Contains(term));
        }

        return q;
    }

    private async Task<PaginatedResult<Student>> QueryStudentsPagedAsync(
        PaginationQuery query, string? status, bool includeInactive, bool onlyApprovedProject,
        long? careerId, bool excludeEvaluated, string? assignmentStatus, string? acceptanceLetterStatus,
        string? residencyStage, long? advisorId)
    {
        IQueryable<Student> q = _context.Students
            .Include(s => s.Advisor)
            .Include(s => s.RequirementStatuses).ThenInclude(rs => rs.Requirement);

        q = BuildStudentFilterQuery(q, careerId, advisorId, onlyApprovedProject, excludeEvaluated, assignmentStatus, acceptanceLetterStatus, residencyStage, query.Search);

        if (status == "active") q = q.Where(s => s.IsActive);
        else if (status == "inactive") q = q.Where(s => !s.IsActive);
        else if (!includeInactive && status != "all") q = q.Where(s => s.IsActive);

        var sortBy = query.SortBy;
        var isDesc = (query.SortDir ?? "").Equals("desc", StringComparison.OrdinalIgnoreCase);

        if (string.Equals(sortBy, "FullName", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => s.FirstName).ThenByDescending(s => s.LastName) : q.OrderBy(s => s.FirstName).ThenBy(s => s.LastName);
        else if (string.Equals(sortBy, "Email", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => s.Email) : q.OrderBy(s => s.Email);
        else if (string.Equals(sortBy, "AdvisorName", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => s.Advisor != null ? s.Advisor.FullName : "") : q.OrderBy(s => s.Advisor != null ? s.Advisor.FullName : "");
        else if (string.Equals(sortBy, "AssignmentStatus", StringComparison.OrdinalIgnoreCase) || string.Equals(sortBy, "AdvisorStatus", StringComparison.OrdinalIgnoreCase) || string.Equals(sortBy, "AdvisorId", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => s.AdvisorId.HasValue).ThenByDescending(s => s.Advisor != null ? s.Advisor.FullName : "") : q.OrderBy(s => s.AdvisorId.HasValue).ThenBy(s => s.Advisor != null ? s.Advisor.FullName : "");
        else if (string.Equals(sortBy, "ProjectTitle", StringComparison.OrdinalIgnoreCase) || string.Equals(sortBy, "Project", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive).Select(p => p.Title).FirstOrDefault() ?? "").ThenBy(s => s.FirstName) : q.OrderBy(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive).Select(p => p.Title).FirstOrDefault() ?? "").ThenBy(s => s.FirstName);
        else if (string.Equals(sortBy, "HasAcceptanceLetter", StringComparison.OrdinalIgnoreCase) || string.Equals(sortBy, "AcceptanceLetter", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive).Any(p => _context.Documents.Any(d => d.ProjectId == p.Id && d.IsActive && (d.DocumentType == "CartaAceptacion" || d.DocumentType == "carta_aceptacion" || d.DocumentType == "CartaAprobacion" || d.DocumentType == "carta_aprobacion" || d.DocumentType == "ConstanciaAcreditacion" || d.DocumentType == "constancia_acreditacion")))).ThenBy(s => s.FirstName) : q.OrderBy(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive).Any(p => _context.Documents.Any(d => d.ProjectId == p.Id && d.IsActive && (d.DocumentType == "CartaAceptacion" || d.DocumentType == "carta_aceptacion" || d.DocumentType == "CartaAprobacion" || d.DocumentType == "carta_aprobacion" || d.DocumentType == "ConstanciaAcreditacion" || d.DocumentType == "constancia_acreditacion")))).ThenBy(s => s.FirstName);
        else if (string.Equals(sortBy, "ResidencyStage", StringComparison.OrdinalIgnoreCase))
            q = isDesc ? q.OrderByDescending(s => s.AdvisorId.HasValue).ThenByDescending(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive).Select(p => (int)p.Status).FirstOrDefault()) : q.OrderBy(s => s.AdvisorId.HasValue).ThenBy(s => _context.Projects.Where(p => p.StudentId == s.Id && p.IsActive).Select(p => (int)p.Status).FirstOrDefault());
        else
            q = q.ApplySort(sortBy, query.SortDir, new[] { "ControlNumber", "FirstName", "LastName", "Gpa", "CreatedAt", "CareerId", "IsActive", "IsPresentationLetterSent", "AdvisorId" }, "CreatedAt", defaultDescending: true);

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    private async Task<List<Student>> GetAllStudentsForExportAsync(
        string? search, string? sortBy, string? sortDir, bool includeInactive, bool onlyApprovedProject,
        long? careerId, bool excludeEvaluated, string? assignmentStatus, string? acceptanceLetterStatus,
        string? residencyStage, long? advisorId)
    {
        IQueryable<Student> q = _context.Students
            .Include(s => s.RequirementStatuses).ThenInclude(rs => rs.Requirement)
            .AsNoTracking();

        q = BuildStudentFilterQuery(q, careerId, advisorId, onlyApprovedProject, excludeEvaluated, assignmentStatus, acceptanceLetterStatus, residencyStage, search);

        if (!includeInactive) q = q.Where(s => s.IsActive);

        q = q.ApplySort(sortBy, sortDir, new[] { "ControlNumber", "FirstName", "LastName", "Gpa", "CreatedAt" }, "CreatedAt", defaultDescending: true);
        return await q.Take(1000).ToListAsync();
    }

    private async Task<List<Student>> GetStudentOptionsAsync()
    {
        IQueryable<Student> q = _context.Students.AsNoTracking();

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
            q = q.Where(s => s.CareerId == _currentUser.CareerId.Value);
        else if (_currentUser.Role == UserRole.Coordinator)
        {
            var allowedCareerIds = _currentUser.CareerIds;
            q = q.Where(s => allowedCareerIds.Contains(s.CareerId));
        }

        return await q.OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToListAsync();
    }
}
