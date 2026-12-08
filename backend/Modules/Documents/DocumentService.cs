using System.Data;
using MiniExcelLibs;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Notifications;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Documents;

public class DocumentService : IDocumentService
{
    private readonly IDocumentRepository _repository;
    private readonly IProjectRepository _projectRepository;
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly IProjectService? _projectService;
    private readonly IDocumentMatrixService _matrixService;
    private readonly IDocumentChecklistService _checklistService;

    private readonly string _portalOrigin;

    public DocumentService(
        IDocumentRepository repository,
        IProjectRepository projectRepository,
        AppDbContext context,
        ICurrentUserService currentUser,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null,
        IProjectService? projectService = null,
        IDocumentMatrixService? matrixService = null,
        IDocumentChecklistService? checklistService = null)
    {

        _portalOrigin = (configuration?["Portal:Origin"] ?? "http://localhost:5085").TrimEnd('/');
        _repository = repository;
        _projectRepository = projectRepository;
        _context = context;
        _currentUser = currentUser;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
        _projectService = projectService;
        _matrixService = matrixService ?? new DocumentMatrixService(repository, currentUser);
        _checklistService = checklistService ?? new DocumentChecklistService(repository, currentUser);
    }

    private async Task EnsureProjectAccessAsync(long projectId)
    {
        if (_projectService == null) return;
        var access = await _projectService.CanAccessProjectAsync(projectId);
        if (!access.IsSuccess)
        {
            if (access.StatusCode == 404)
                throw new KeyNotFoundException(access.ErrorMessage ?? "Proyecto no encontrado.");
            throw new UnauthorizedAccessException(access.ErrorMessage ?? "No tienes acceso a este proyecto.");
        }
    }

    public async Task<DocumentResponseDto> UploadDocumentAsync(UploadDocumentDto dto, string uploadsRootPath)
    {
        if (_currentUser.IsInRole(UserRole.Vinculacion))
            throw new UnauthorizedAccessException("El rol Vinculación sólo tiene acceso de lectura al expediente digital.");

        await EnsureProjectAccessAsync(dto.ProjectId);

        if (dto.File == null || dto.File.Length == 0)
        {
            throw new ArgumentException("El archivo es obligatorio y no puede estar vacío.");
        }

        if (dto.File.Length > 5 * 1024 * 1024) // 5MB
        {
            throw new ArgumentException("El tamaño del archivo excede el límite máximo de 5MB.");
        }

        var extension = Path.GetExtension(dto.File.FileName).ToLowerInvariant();
        var allowedExtensions = new[] { ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx" };
        if (!allowedExtensions.Contains(extension))
        {
            throw new ArgumentException("Solo se permiten archivos en formato PDF, Word (.doc, .docx), JPG o PNG.");
        }

        if (DocumentType.IsOmitted(dto.DocumentType))
        {
            throw new ArgumentException("El anteproyecto técnico y la carta de presentación no se suben como archivos al expediente digital.");
        }

        if (!DocumentType.IsValid(dto.DocumentType))
        {
            throw new ArgumentException($"Tipo de documento no válido: '{dto.DocumentType}'.");
        }

        var project = await _projectRepository.GetByIdAsync(dto.ProjectId);
        if (project == null)
        {
            throw new KeyNotFoundException($"No existe el proyecto con ID {dto.ProjectId}.");
        }

        await ValidateProjectUploadEligibilityAsync(project, dto.DocumentType);

        // Validate format upload order and deadlines
        await CheckFormatUploadOrderAsync(dto.ProjectId, dto.DocumentType);

        var documentsFolder = Path.Combine(uploadsRootPath, "documents");
        if (!Directory.Exists(documentsFolder))
        {
            Directory.CreateDirectory(documentsFolder);
        }

        var uniqueFileName = $"{dto.ProjectId}_{dto.DocumentType}_{Guid.NewGuid()}{extension}";
        var relativePath = Path.Combine("documents", uniqueFileName).Replace('\\', '/');
        var fullPath = Path.Combine(documentsFolder, uniqueFileName);

        using (var stream = new FileStream(fullPath, FileMode.Create))
        {
            await dto.File.CopyToAsync(stream);
        }

        var contentType = !string.IsNullOrEmpty(dto.File.ContentType)
            ? dto.File.ContentType
            : extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".doc" => "application/msword",
                _ => "application/pdf"
            };

        var normalizedType = dto.DocumentType.ToLowerInvariant();
        if (normalizedType == DocumentType.CartaAprobacion) normalizedType = DocumentType.CartaAceptacion;

        // Si se está re-subiendo un avance o formato que ya existía (ej. devuelto / con observaciones),
        // desactivamos lógicamente la versión previa para mantener el mismo identificador y correlativo
        var previousActiveDocs = await _repository.GetActiveByProjectAndTypeAsync(dto.ProjectId, normalizedType);

        foreach (var prev in previousActiveDocs)
        {
            prev.IsActive = false;
            prev.DeletedAt = DateTime.UtcNow;
            prev.DeletedBy = _currentUser.Email;
            prev.UpdatedAt = DateTime.UtcNow;
            await _repository.UpdateAsync(prev);
        }

        bool isAdvisorUploading = _currentUser.IsInRole(UserRole.Advisor);

        var document = new Document
        {
            ProjectId = dto.ProjectId,
            DocumentType = normalizedType,
            FileName = dto.File.FileName,
            FilePath = relativePath,
            FileSize = dto.File.Length,
            ContentType = contentType,
            Status = isAdvisorUploading ? DocumentStatus.Approved : DocumentStatus.Uploaded,
            UploadedAt = DateTime.UtcNow,
            IsActive = true,
            IsVisible = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        await _repository.AddAsync(document);
        await _repository.SaveChangesAsync();

        if (isAdvisorUploading)
        {
            // Notificar al estudiante ÚNICAMENTE en la campana/notificaciones in-app, SIN enviar correo electrónico
            _ = Task.Run(async () =>
            {
                try
                {
                    var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId);
                    if (student != null)
                    {
                        var friendlyName = GetFriendlyDocumentTypeName(document.DocumentType);
                        await _repository.AddNotificationAsync(new Notification
                        {
                            Title = "Actualización de Documento por tu Asesor",
                            Description = $"Tu asesor académico ha subido una versión corregida de tu documento '{friendlyName}'. Consúltala en tu Expediente Digital.",
                            TargetEmail = student.Email,
                            SenderEmail = _currentUser.Email ?? "sistema@monclova.tecnm.mx",
                            Type = "system",
                            TargetRoles = "student",
                            ExpiresAt = DateTime.UtcNow.AddMonths(3),
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow
                        });
                    }
                }
                catch
                {
                    // Notificación en segundo plano tolerante a fallos
                }
            });
        }
        else
        {
            TrySendDocumentNotification(project, document.DocumentType);
        }

        return MapToDto(document);
    }

    public async Task<Result<PaginatedResult<DocumentResponseDto>>> GetByProjectPagedAsync(long projectId, PaginationQuery query, bool includeInactive = false)
    {
        if (_projectService != null)
        {
            var access = await _projectService.CanAccessProjectAsync(projectId);
            if (!access.IsSuccess)
                return Result<PaginatedResult<DocumentResponseDto>>.Failure(access.ErrorMessage ?? "Acceso denegado.", access.StatusCode ?? 403);
        }

        var paged = await _repository.GetPagedByProjectIdAsync(projectId, query, includeInactive);
        var dtos = paged.Items.Select(MapToDto);
        var result = PaginatedResult<DocumentResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<DocumentResponseDto>>.Success(result);
    }

    public async Task<(byte[] FileBytes, string ContentType, string FileName)> DownloadDocumentAsync(long id, string uploadsRootPath)
    {
        var document = await _repository.GetByIdAsync(id);
        if (document == null)
        {
            throw new KeyNotFoundException($"Documento con ID {id} no encontrado.");
        }

        await EnsureProjectAccessAsync(document.ProjectId);

        var relative = document.FilePath.Replace('\\', '/');
        if (relative.StartsWith("uploads/", StringComparison.Ordinal))
        {
            relative = relative["uploads/".Length..];
        }

        var fullPath = Path.Combine(uploadsRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            if (document.DocumentType.Equals(DocumentType.Solicitud, StringComparison.OrdinalIgnoreCase))
            {
                var project = await _projectRepository.GetByIdAsync(document.ProjectId);
                if (project != null)
                {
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
                    var generatedBytes = ProjectPdfService.GenerateProjectPdf(pdfData);
                    try
                    {
                        var dir = Path.GetDirectoryName(fullPath);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        await File.WriteAllBytesAsync(fullPath, generatedBytes);
                    }
                    catch { }
                    return (generatedBytes, "application/pdf", document.FileName);
                }
            }
            throw new FileNotFoundException($"El archivo físico no existe en la ruta: {document.FilePath}");
        }

        var fileBytes = await File.ReadAllBytesAsync(fullPath);
        return (fileBytes, document.ContentType, document.FileName);
    }

    public async Task<DocumentResponseDto?> UpdateStatusAsync(long id, UpdateDocumentStatusDto dto)
    {
        var document = await _repository.GetByIdAsync(id);
        if (document == null || !document.IsActive)
        {
            return null;
        }

        await EnsureProjectAccessAsync(document.ProjectId);

        if (!DocumentStatus.IsValid(dto.Status))
        {
            throw new ArgumentException($"Estado no válido: '{dto.Status}'.");
        }

        if (DocumentType.IsAdvanceType(document.DocumentType))
        {
            var isAdvisor = _currentUser.IsInRole(UserRole.Advisor);
            var isCareerHead = _currentUser.IsInRole(UserRole.CareerHead);
            var isAdmin = _currentUser.IsInRole(UserRole.Admin);
            if (!isAdvisor && !isCareerHead && !isAdmin)
            {
                throw new UnauthorizedAccessException("Los avances de residencia únicamente pueden ser calificados y validados por el Asesor asignado o Jefe de Carrera.");
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.DocumentType) && DocumentType.IsValid(dto.DocumentType))
        {
            document.DocumentType = dto.DocumentType.Trim().ToLowerInvariant();
        }

        document.Status = dto.Status.ToLowerInvariant();
        document.RejectionReason = dto.Status.Equals(DocumentStatus.Rejected, StringComparison.OrdinalIgnoreCase)
            ? dto.RejectionReason
            : null;
        document.UpdatedAt = DateTime.UtcNow;
        document.UpdatedBy = _currentUser.Email;

        await _repository.UpdateAsync(document);
        await _repository.SaveChangesAsync();

        if (dto.Status.Equals(DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase) ||
            dto.Status.Equals(DocumentStatus.Uploaded, StringComparison.OrdinalIgnoreCase))
        {
            var project = await _projectRepository.GetByIdAsync(document.ProjectId);
            if (project != null)
            {
                TrySendDocumentNotification(project, document.DocumentType);
            }
        }

        return MapToDto(document);
    }

    private void TrySendDocumentNotification(Project project, string documentType)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId);
                if (student != null && !string.IsNullOrWhiteSpace(student.Email))
                {
                    var friendlyName = GetFriendlyDocumentTypeName(documentType);
                    var loginUrl = $"{_portalOrigin}/auth/login";
                    var email = _emailTemplateService.BuildLetterAvailableEmail(
                        $"{student.FirstName} {student.LastName}".Trim(),
                        friendlyName,
                        loginUrl
                    );
                    email.ToEmail = student.Email;
                    email.ToName = $"{student.FirstName} {student.LastName}".Trim();
                    _emailQueue.Enqueue(email);
                }
            }
            catch
            {
                // Silent catch for background notification dispatch
            }
        });
    }

    internal static string GetFriendlyDocumentTypeName(string type)
    {
        return type.ToLowerInvariant() switch
        {
            "carta_presentacion" => "Carta de Presentación",
            "carta_aceptacion" => "Carta de Aceptación",
            "carta_aprobacion" => "Carta de Aceptación",
            "carta_liberacion" => "Carta de Liberación de Residencias",
            "solicitud" => "Solicitud de Residencia Profesional",
            "anteproyecto" => "Documento de Anteproyecto",
            "dictamen" => "Dictamen de Aprobación",
            "constancia_acreditacion" => "Constancia de Acreditación (InnovaTec / HackaTec)",
            "formato_29" => "Formato 29 (Primer Seguimiento / Parcial 1)",
            "formato_29v2" => "Formato 29 (Segundo Seguimiento / Parcial 2)",
            "formato_30" => "Formato 30 (Evaluación Final)",
            "carta_terminacion" => "Carta de Terminación",
            "proyecto_final" => "Reporte de Proyecto Final",
            "libranza" => "Oficio de Liberación de Residencia",
            _ => "Documento Oficial de Residencia"
        };
    }

    public async Task<bool> SoftDeleteAsync(long id)
    {
        var document = await _repository.GetByIdAsync(id);
        if (document == null || !document.IsActive)
        {
            return false;
        }

        await EnsureProjectAccessAsync(document.ProjectId);

        document.IsActive = false;
        document.DeletedAt = DateTime.UtcNow;
        document.DeletedBy = _currentUser.Email;
        document.UpdatedAt = DateTime.UtcNow;
        document.UpdatedBy = _currentUser.Email;
        await _repository.UpdateAsync(document);
        await _repository.SaveChangesAsync();
        return true;
    }

    private async Task ValidateProjectUploadEligibilityAsync(Project project, string documentType)
    {
        var isStaff = _currentUser.IsInRole(UserRole.Admin) ||
                      _currentUser.IsInRole(UserRole.DepartmentHead) ||
                      _currentUser.IsInRole(UserRole.Director) ||
                      _currentUser.IsInRole(UserRole.Academic) ||
                      _currentUser.IsInRole(UserRole.CareerHead) ||
                      _currentUser.IsInRole(UserRole.Coordinator);

        var isAccreditation = string.Equals(project.ProjectType, "acreditacion_innovatec", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(project.ProjectType, "acreditacion_hackatec", StringComparison.OrdinalIgnoreCase);

        if (project.Status == ProjectStatus.Completed && !isStaff && !isAccreditation)
            throw new InvalidOperationException("El proyecto de residencia se encuentra concluido. No se permiten nuevas cargas al expediente digital.");

        if (project.Status == ProjectStatus.Cancelled && !isStaff)
            throw new InvalidOperationException("El anteproyecto se encuentra cancelado. No se permiten cargas al expediente.");

        var isPreApprovalDoc = documentType.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase)
            || documentType.Equals(DocumentType.CartaAprobacion, StringComparison.OrdinalIgnoreCase)
            || documentType.Equals(DocumentType.ConstanciaAcreditacion, StringComparison.OrdinalIgnoreCase);

        var canUploadDocs = project.Status == ProjectStatus.Approved ||
                            project.Status == ProjectStatus.InProgress ||
                            project.Status == ProjectStatus.Completed;

        if (!canUploadDocs && !isStaff && !isPreApprovalDoc && !isAccreditation)
            throw new InvalidOperationException("El anteproyecto aún no ha sido aprobado. En esta etapa solo se requiere cargar la Carta de Aceptación / Aprobación de la empresa.");

        var isSubsequentResidencyFormat = DocumentType.IsAdvanceType(documentType)
            || documentType.Equals(DocumentType.Formato29, StringComparison.OrdinalIgnoreCase)
            || documentType.Equals(DocumentType.Formato29V2, StringComparison.OrdinalIgnoreCase)
            || documentType.Equals(DocumentType.Formato30, StringComparison.OrdinalIgnoreCase)
            || documentType.Equals(DocumentType.CartaTerminacion, StringComparison.OrdinalIgnoreCase)
            || documentType.Equals(DocumentType.ProyectoFinal, StringComparison.OrdinalIgnoreCase);

        if (!isAccreditation && isSubsequentResidencyFormat)
        {
            var projectDocs = await _repository.GetActiveByProjectIdAsync(project.Id);
            bool hasCarta = projectDocs.Any(d =>
                d.DocumentType.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase) ||
                d.DocumentType.Equals(DocumentType.CartaAprobacion, StringComparison.OrdinalIgnoreCase));

            if (!hasCarta)
                throw new InvalidOperationException("Es obligatorio registrar la Carta de Aceptación oficial antes de poder entregar otros formatos o avances de residencia.");
        }

        if (!isStaff && (documentType.Equals(DocumentType.Formato29V2, StringComparison.OrdinalIgnoreCase) || documentType.Equals(DocumentType.Formato30, StringComparison.OrdinalIgnoreCase)))
        {
            var projectDocs = await _repository.GetActiveByProjectIdAsync(project.Id);
            var f29 = projectDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29, StringComparison.OrdinalIgnoreCase));
            if (f29 == null || !string.Equals(f29.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("No se permite la subida del Formato 29 (segunda entrega) ni Formato 30. El primer Formato 29 debe estar previamente entregado y aprobado por la Coordinación.");
        }
    }

    public async Task<bool> ActivateAsync(long id)
    {
        var document = await _repository.GetByIdAsync(id);
        if (document == null || document.IsActive)
        {
            return false;
        }

        document.IsActive = true;
        document.DeletedAt = null;
        document.DeletedBy = null;
        document.UpdatedAt = DateTime.UtcNow;
        document.UpdatedBy = _currentUser.Email;
        await _repository.UpdateAsync(document);
        await _repository.SaveChangesAsync();
        return true;
    }

private static DocumentResponseDto MapToDto(Document doc)
        {
            return new DocumentResponseDto
            {
                Id = doc.Id,
                ProjectId = doc.ProjectId,
                DocumentType = doc.DocumentType,
                FileName = doc.FileName,
                FilePath = doc.FilePath,
                FileSize = doc.FileSize,
                ContentType = doc.ContentType,
                Status = doc.Status,
                RejectionReason = doc.RejectionReason,
                UploadedAt = doc.UploadedAt,
                IsActive = doc.IsActive,
                IsVisible = doc.IsVisible,
                DisplayOrder = doc.DisplayOrder,
                CreatedAt = doc.CreatedAt,
                UpdatedAt = doc.UpdatedAt,
                CreatedBy = doc.CreatedBy,
                UpdatedBy = doc.UpdatedBy,
                DeletedBy = doc.DeletedBy,
                DeletedAt = doc.DeletedAt
            };
        }

        public async Task CheckFormatUploadOrderAsync(long projectId, string documentType)
        {
            var project = await _projectRepository.GetByIdAsync(projectId);
            if (project == null) return;

            var studentId = project.StudentId;
            var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, studentId);
            if (student == null) return;

            var docTypeLower = documentType.Trim().ToLowerInvariant();

            // Documentos existentes del proyecto
            var existingDocs = (await _repository.GetActiveByProjectIdAsync(projectId))
                .OrderByDescending(d => d.Id)
                .ToList();

            var f29 = existingDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29, StringComparison.OrdinalIgnoreCase));
            bool isF29Approved = f29 != null && string.Equals(f29.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);

            // Regla: Para proyectos ordinarios es obligatorio tener Carta de Aceptación antes de cargar avances o formatos
            bool isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";
            bool isPreApprovalType = docTypeLower == DocumentType.CartaAceptacion ||
                                     docTypeLower == DocumentType.CartaAprobacion ||
                                     docTypeLower == DocumentType.ConstanciaAcreditacion;

            if (!isAccreditation && !isPreApprovalType)
            {
                bool hasCarta = existingDocs.Any(d =>
                    d.DocumentType.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase) ||
                    d.DocumentType.Equals(DocumentType.CartaAprobacion, StringComparison.OrdinalIgnoreCase));

                if (!hasCarta)
                {
                    throw new InvalidOperationException("Debe registrar la Carta de Aceptación oficial de la empresa antes de cargar formatos o avances posteriores.");
                }
            }

            // Regla: No se puede subir Formato 29v2 ni Formato 30 si el primer Formato 29 no está aprobado por coordinación
            if (docTypeLower == DocumentType.Formato29V2 || docTypeLower == DocumentType.Formato30)
            {
                if (!isF29Approved)
                {
                    throw new InvalidOperationException("No se puede subir el Formato 29 (segunda entrega) ni el Formato 30 hasta que la Coordinación haya aprobado el primer Formato 29.");
                }
            }

            // Regla: Si la fecha límite del Formato 29 venció y no está aprobado, solo se permite subir el Formato 29 (salvo formatos previos o carta de aceptación)
            if (!isPreApprovalType && student.Formato29Deadline.HasValue && DateTime.UtcNow > student.Formato29Deadline.Value)
            {
                if (!isF29Approved && docTypeLower != DocumentType.Formato29)
                {
                    throw new InvalidOperationException("La fecha límite para el Formato 29 ha vencido. Debe subir el Formato 29 requerido para continuar.");
                }
            }

            // Regla: Si la fecha límite del Formato 30 venció y faltan los formatos finales, solo se permite subir 29v2 o 30 (salvo formatos previos o carta de aceptación)
            if (!isPreApprovalType && student.Formato30Deadline.HasValue && DateTime.UtcNow > student.Formato30Deadline.Value)
            {
                var f29v2 = existingDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29V2, StringComparison.OrdinalIgnoreCase));
                var f30 = existingDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato30, StringComparison.OrdinalIgnoreCase));
                bool f29v2Approved = f29v2 != null && string.Equals(f29v2.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                bool f30Approved = f30 != null && string.Equals(f30.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);

                if ((!f29v2Approved || !f30Approved) && docTypeLower != DocumentType.Formato29V2 && docTypeLower != DocumentType.Formato30)
                {
                    throw new InvalidOperationException("La fecha límite para el Formato 29 (segunda entrega) y Formato 30 ha vencido. Debe subir los formatos requeridos para continuar.");
                }
            }

            // Regla: Validación secuencial para avances dinámicos (avance_N requiere avance_{N-1})
            if (DocumentType.IsAdvanceType(docTypeLower))
            {
                var advNum = DocumentType.GetAdvanceNumber(docTypeLower)!.Value;
                if (advNum > 1)
                {
                    var prevType = $"avance_{advNum - 1}";
                    bool hasPrev = existingDocs.Any(d => d.DocumentType.Equals(prevType, StringComparison.OrdinalIgnoreCase) && d.IsActive && d.Status != DocumentStatus.Rejected);
                    if (!hasPrev)
                    {
                        throw new InvalidOperationException($"No se puede entregar el Avance #{advNum} sin haber entregado previamente el Avance #{advNum - 1}.");
                    }
                }
            }

            // Regla: El alumno debe haber completado al menos una sesión de asesoría antes de entregar formatos subsecuentes (excepto proyectos de acreditación)
            if (!isAccreditation && (docTypeLower == DocumentType.Formato29V2 || docTypeLower == DocumentType.Formato30 || (DocumentType.IsAdvanceType(docTypeLower) && DocumentType.GetAdvanceNumber(docTypeLower) >= 2)))
            {
                var sessionCount = await _repository.CountActiveAdvisorySessionsAsync(projectId);
                if (sessionCount < 1)
                {
                    throw new InvalidOperationException("Debe contar con al menos una sesión de asesoría registrada por su asesor antes de entregar el siguiente seguimiento.");
                }
            }

            // Regla: Proyecto Final solo se puede subir tras contar con al menos 2 avances, Formato 29, 29v2, 30 y Carta de Terminación aprobados
            if (docTypeLower == DocumentType.ProyectoFinal && !isAccreditation)
            {
                var activeAdvancesCount = existingDocs
                    .Where(d => DocumentType.IsAdvanceType(d.DocumentType) && d.IsActive && d.Status != DocumentStatus.Rejected)
                    .Select(d => d.DocumentType.ToLowerInvariant())
                    .Distinct()
                    .Count();

                if (activeAdvancesCount < 2)
                {
                    throw new InvalidOperationException("Para entregar el Proyecto Final es obligatorio haber entregado como mínimo 2 avances de residencia.");
                }

                var f29v2 = existingDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29V2, StringComparison.OrdinalIgnoreCase));
                var f30 = existingDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato30, StringComparison.OrdinalIgnoreCase));
                var cTerminacion = existingDocs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.CartaTerminacion, StringComparison.OrdinalIgnoreCase));

                bool f29v2Approved = f29v2 != null && string.Equals(f29v2.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                bool f30Approved = f30 != null && string.Equals(f30.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                bool cTerminacionApproved = cTerminacion != null && (string.Equals(cTerminacion.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase) || string.Equals(cTerminacion.Status, DocumentStatus.Uploaded, StringComparison.OrdinalIgnoreCase));

                var missing = new List<string>();
                if (!isF29Approved) missing.Add("Formato 29 (Primer Seguimiento)");
                if (!f29v2Approved) missing.Add("Formato 29 (Segundo Seguimiento)");
                if (!f30Approved) missing.Add("Formato 30 (Evaluación Final)");
                if (!cTerminacionApproved) missing.Add("Carta de Terminación");

                if (missing.Count > 0)
                {
                    throw new InvalidOperationException($"Para subir el Proyecto Final es obligatorio contar con los siguientes documentos acreditados: {string.Join(", ", missing)}.");
                }

                var sessionCount = await _repository.CountActiveAdvisorySessionsAsync(projectId);
                if (sessionCount < 2)
                {
                    throw new InvalidOperationException("Debe contar con al menos 2 sesiones de asesoría registradas por su asesor antes de subir el Reporte de Proyecto Final.");
                }
            }
        }

    public Task<List<PendingAcceptanceDto>> GetPendingAcceptanceLettersAsync(long? careerId = null) =>
        _matrixService.GetPendingAcceptanceLettersAsync(careerId);

    public Task<PaginatedResult<DocumentMatrixItemDto>> GetDocumentMatrixAsync(PaginationQuery query, long? careerId = null, string? completionStatus = null, long? advisorId = null) =>
        _matrixService.GetDocumentMatrixAsync(query, careerId, completionStatus, advisorId);

    public Task<Result<byte[]>> ExportDocumentMatrixExcelAsync(string? search = null, long? careerId = null, string? completionStatus = null, long? advisorId = null) =>
        _matrixService.ExportDocumentMatrixExcelAsync(search, careerId, completionStatus, advisorId);

    public Task<Result<MissingDocumentsChecklistDto>> GetMissingDocumentsChecklistAsync(long projectId) =>
        _checklistService.GetMissingDocumentsChecklistAsync(projectId);
}
