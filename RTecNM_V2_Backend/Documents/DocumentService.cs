using System.Data;
using Microsoft.EntityFrameworkCore;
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
    private readonly IStudentRepository _studentRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly AppDbContext _context;

    public DocumentService(
        IDocumentRepository repository,
        IProjectRepository projectRepository,
        IStudentRepository studentRepository,
        ICurrentUserService currentUser,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService,
        AppDbContext context)
    {
        _repository = repository;
        _projectRepository = projectRepository;
        _studentRepository = studentRepository;
        _currentUser = currentUser;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
        _context = context;
    }

    public async Task<DocumentResponseDto> UploadDocumentAsync(UploadDocumentDto dto, string uploadsRootPath)
    {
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

        var formatType = dto.DocumentType.Trim().ToLowerInvariant();
        if (_currentUser.IsInRole(UserRole.Student) &&
            formatType is DocumentType.Formato29 or DocumentType.Formato29V2 or DocumentType.Formato30 &&
            await _context.Documents.AnyAsync(d => d.ProjectId == dto.ProjectId && d.IsActive &&
                d.DocumentType.ToLower() == formatType && d.Status.ToLower() == DocumentStatus.Approved))
        {
            throw new InvalidOperationException("Este formato ya fue aprobado y no puede volver a subirse.");
        }

        // Validate format upload order and deadlines
        await CheckFormatUploadOrderAsync(dto.ProjectId, dto.DocumentType);

        var project = await _projectRepository.GetByIdAsync(dto.ProjectId);
        if (project == null)
        {
            throw new KeyNotFoundException($"No existe el proyecto con ID {dto.ProjectId}.");
        }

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
        var previousActiveDocs = await _context.Documents
            .Where(d => d.ProjectId == dto.ProjectId && d.DocumentType.ToLower() == normalizedType && d.IsActive)
            .ToListAsync();

        foreach (var prev in previousActiveDocs)
        {
            prev.IsActive = false;
            prev.DeletedAt = DateTime.UtcNow;
            prev.DeletedBy = _currentUser.UserId;
            prev.UpdatedAt = DateTime.UtcNow;
            _context.Documents.Update(prev);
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
            CreatedBy = _currentUser.UserId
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
                    var student = await _studentRepository.GetByIdAsync(project.StudentId);
                    if (student != null)
                    {
                        var friendlyName = GetFriendlyDocumentTypeName(document.DocumentType);
                        await _context.Notifications.AddAsync(new Notification
                        {
                            Title = "Actualización de Documento por tu Asesor",
                            Description = $"Tu asesor académico ha subido una versión corregida de tu documento '{friendlyName}'. Consúltala en tu Expediente Digital.",
                            TargetUserId = student.UserId,
                            SenderId = _currentUser.UserId,
                            Type = "system",
                            TargetRoles = "student",
                            ExpiresAt = DateTime.UtcNow.AddMonths(3),
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow
                        });
                        await _context.SaveChangesAsync();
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

        if (dto.Score.HasValue && (dto.Score.Value < 0 || dto.Score.Value > 100))
        {
            throw new ArgumentException("La calificación debe estar comprendida entre 0 y 100.");
        }

        document.Status = dto.Status.ToLowerInvariant();
        document.RejectionReason = dto.Status.Equals(DocumentStatus.Rejected, StringComparison.OrdinalIgnoreCase)
            ? dto.RejectionReason
            : null;
        if (dto.Status.Equals(DocumentStatus.Rejected, StringComparison.OrdinalIgnoreCase))
        {
            document.Score = null;
        }
        else if (dto.Score.HasValue)
        {
            document.Score = Math.Round(dto.Score.Value, 2);
        }
        document.UpdatedAt = DateTime.UtcNow;
        document.UpdatedBy = _currentUser.UserId;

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
                var student = await _studentRepository.GetByIdAsync(project.StudentId);
                if (student != null && student.User != null && !string.IsNullOrWhiteSpace(student.User.Email))
                {
                    var friendlyName = GetFriendlyDocumentTypeName(documentType);
                    var loginUrl = "http://localhost:5085/auth/login";
                    var email = _emailTemplateService.BuildLetterAvailableEmail(
                        $"{student.FirstName} {student.LastName}".Trim(),
                        friendlyName,
                        loginUrl
                    );
                    email.ToEmail = student.User.Email;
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

    private static string GetFriendlyDocumentTypeName(string type)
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

        document.IsActive = false;
        document.DeletedAt = DateTime.UtcNow;
        document.DeletedBy = _currentUser.UserId;
        document.UpdatedAt = DateTime.UtcNow;
        document.UpdatedBy = _currentUser.UserId;
        await _repository.UpdateAsync(document);
        await _repository.SaveChangesAsync();
        return true;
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
        document.UpdatedBy = _currentUser.UserId;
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
                Score = doc.Score,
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
            var student = await _studentRepository.GetByIdAsync(studentId);
            if (student == null) return;

            var docTypeLower = documentType.Trim().ToLowerInvariant();

            // Documentos existentes del proyecto
            var existingDocs = await _context.Documents
                .Where(d => d.ProjectId == projectId && d.IsActive)
                .OrderByDescending(d => d.Id)
                .ToListAsync();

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
                var sessionCount = await _context.AdvisorySessions
                    .CountAsync(s => s.ProjectId == projectId && s.IsActive);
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

                var sessionCount = await _context.AdvisorySessions
                    .CountAsync(s => s.ProjectId == projectId && s.IsActive);
                if (sessionCount < 2)
                {
                    throw new InvalidOperationException("Debe contar con al menos 2 sesiones de asesoría registradas por su asesor antes de subir el Reporte de Proyecto Final.");
                }
            }
        }

        public async Task<List<PendingAcceptanceDto>> GetPendingAcceptanceLettersAsync(long? careerId = null)
    {
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            careerId = _currentUser.CareerId;
        }
        else if (_currentUser.Role == UserRole.Coordinator)
        {
            if (careerId.HasValue && _currentUser.CareerIds.Contains(careerId.Value))
            {
                // mantener
            }
            else if (_currentUser.CareerIds.Count > 0)
            {
                careerId = _currentUser.CareerIds.FirstOrDefault();
            }
        }

        var query = _context.Projects
            .Include(p => p.Student)
                .ThenInclude(s => s!.Advisor)
            .Include(p => p.Advisor)
            .Include(p => p.Company)
            .Where(p => p.IsActive && p.Student != null && p.Student.IsActive)
            .Where(p => p.ProjectType != "acreditacion_innovatec" && p.ProjectType != "acreditacion_hackatec")
            .Where(p => p.Status != ProjectStatus.Cancelled && p.Status != ProjectStatus.Draft);

        if (_currentUser.Role == UserRole.Advisor)
        {
            var adv = await _context.Advisors.FirstOrDefaultAsync(a => a.UserId == _currentUser.UserId && a.IsActive);
            if (adv != null)
            {
                query = query.Where(p => p.AdvisorId == adv.Id || p.Student!.AdvisorId == adv.Id);
            }
        }

        if (careerId.HasValue && careerId.Value > 0)
        {
            query = query.Where(p => p.Student!.CareerId == careerId.Value);
        }

        var acceptedProjectIds = await _context.Documents
            .Where(d => d.IsActive && (d.DocumentType == DocumentType.CartaAceptacion || d.DocumentType == DocumentType.CartaAprobacion))
            .Select(d => d.ProjectId)
            .Distinct()
            .ToListAsync();

        var pendingProjects = await query
            .Where(p => !acceptedProjectIds.Contains(p.Id))
            .OrderByDescending(p => p.CreatedAt)
            .Take(50)
            .ToListAsync();

        var careers = await _context.Careers.ToDictionaryAsync(c => c.Id, c => c.Name);

        var result = pendingProjects.Select(p => new PendingAcceptanceDto
        {
            StudentId = p.StudentId,
            StudentControlNumber = p.Student?.ControlNumber ?? string.Empty,
            StudentName = $"{p.Student?.FirstName} {p.Student?.LastName} {p.Student?.LastName2}".Trim(),
            CareerId = p.Student?.CareerId ?? 0,
            CareerName = p.Student != null && careers.TryGetValue(p.Student.CareerId, out var cName) ? cName : "Carrera",
            ProjectId = p.Id,
            ProjectTitle = p.Title,
            CompanyName = p.Company?.Name,
            ProjectStatus = p.Status.ToString(),
            HasAcceptanceLetter = false,
            StatusLabel = "Sin carta de aceptación",
            AdvisorId = p.AdvisorId ?? p.Student?.AdvisorId,
            AdvisorName = p.Advisor?.FullName ?? p.Student?.Advisor?.FullName,
            ProjectCreatedAt = p.CreatedAt
        }).ToList();

        return result;
    }

    private async Task<List<DocumentMatrixItemDto>> BuildDocumentMatrixItemsAsync(string? search, long? careerId, string? completionStatus, long? advisorId = null)
    {
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            careerId = _currentUser.CareerId;
        }
        else if (_currentUser.Role == UserRole.Coordinator)
        {
            if (careerId.HasValue && _currentUser.CareerIds.Contains(careerId.Value))
            {
                // mantener
            }
            else if (_currentUser.CareerIds.Count > 0)
            {
                careerId = _currentUser.CareerIds.FirstOrDefault();
            }
        }

        var q = _context.Projects
            .Include(p => p.Student)
                .ThenInclude(s => s!.Advisor)
            .Include(p => p.Advisor)
            .Include(p => p.Company)
            .Where(p => p.IsActive && p.Student != null && p.Student.IsActive)
            .Where(p => p.Status != ProjectStatus.Cancelled);

        if (_currentUser.Role == UserRole.Advisor)
        {
            var adv = await _context.Advisors.FirstOrDefaultAsync(a => a.UserId == _currentUser.UserId && a.IsActive);
            if (adv != null)
            {
                q = q.Where(p => p.AdvisorId == adv.Id || (p.Student != null && p.Student.AdvisorId == adv.Id));
            }
        }
        else if (advisorId.HasValue && advisorId.Value > 0)
        {
            q = q.Where(p => p.AdvisorId == advisorId.Value || (p.Student != null && p.Student.AdvisorId == advisorId.Value));
        }

        if (careerId.HasValue && careerId.Value > 0)
        {
            q = q.Where(p => p.Student!.CareerId == careerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(p =>
                p.Title.ToLower().Contains(term) ||
                p.Student!.FirstName.ToLower().Contains(term) ||
                p.Student!.LastName.ToLower().Contains(term) ||
                (p.Student.LastName2 != null && p.Student.LastName2.ToLower().Contains(term)) ||
                p.Student.ControlNumber.ToLower().Contains(term) ||
                (p.Advisor != null && p.Advisor.FullName.ToLower().Contains(term)) ||
                (p.Student.Advisor != null && p.Student.Advisor.FullName.ToLower().Contains(term)));
        }

        q = q.OrderByDescending(p => p.CreatedAt);

        var coreTypes = new[]
        {
            DocumentType.Solicitud,
            DocumentType.CartaAceptacion,
            DocumentType.Dictamen,
            DocumentType.Libranza
        };

        var allMatchingProjects = await q.ToListAsync();
        var projectIds = allMatchingProjects.Select(p => p.Id).ToList();

        var docs = await _context.Documents
            .Where(d => d.IsActive && projectIds.Contains(d.ProjectId))
            .Where(d => d.DocumentType != DocumentType.Anteproyecto && d.DocumentType != DocumentType.CartaPresentacion)
            .ToListAsync();

        var docsByProject = docs.GroupBy(d => d.ProjectId).ToDictionary(g => g.Key, g => g.ToList());
        var careers = await _context.Careers.ToDictionaryAsync(c => c.Id, c => c.Name);

        var matrixItems = new List<DocumentMatrixItemDto>();

        foreach (var p in allMatchingProjects)
        {
            var pDocs = docsByProject.GetValueOrDefault(p.Id, new List<Document>());
            var docMap = new Dictionary<string, DocumentFileSummaryDto>();
            foreach (var d in pDocs)
            {
                var docTypeKey = d.DocumentType.ToLowerInvariant();
                if (docTypeKey == DocumentType.CartaAprobacion) docTypeKey = DocumentType.CartaAceptacion;

                docMap[docTypeKey] = new DocumentFileSummaryDto
                {
                    Id = d.Id,
                    DocumentType = d.DocumentType,
                    FileName = d.FileName,
                    Status = d.Status,
                    UploadedAt = d.UploadedAt
                };
            }

            // Si el alumno inició el proceso enviando su anteproyecto (no cancelado y no borrador), la Solicitud está confirmada
            bool hasActiveSubmittedProposal = p.DeletedAt == null && 
                                              p.Status != ProjectStatus.Cancelled && 
                                              p.Status != ProjectStatus.Draft;
            if (hasActiveSubmittedProposal && !docMap.ContainsKey(DocumentType.Solicitud.ToLowerInvariant()))
            {
                docMap[DocumentType.Solicitud.ToLowerInvariant()] = new DocumentFileSummaryDto
                {
                    Id = 0,
                    DocumentType = DocumentType.Solicitud,
                    FileName = $"Solicitud_Anteproyecto_{p.Id}.pdf",
                    Status = DocumentStatus.Approved,
                    UploadedAt = p.CreatedAt
                };
            }

            bool isAccreditation = p.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";
            int requiredCount = coreTypes.Length;
            int uploadedCount = coreTypes.Count(t =>
            {
                if (t.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase))
                {
                    return docMap.ContainsKey(DocumentType.CartaAceptacion.ToLowerInvariant()) ||
                           docMap.ContainsKey(DocumentType.ConstanciaAcreditacion.ToLowerInvariant());
                }
                return docMap.ContainsKey(t.ToLowerInvariant());
            });
            bool isCompleted = uploadedCount >= requiredCount;

            if (!string.IsNullOrWhiteSpace(completionStatus))
            {
                if (completionStatus.Equals("completed", StringComparison.OrdinalIgnoreCase) && !isCompleted)
                    continue;
                if (completionStatus.Equals("incomplete", StringComparison.OrdinalIgnoreCase) && isCompleted)
                    continue;
            }

            var resolvedAdvisorId = p.AdvisorId ?? p.Student?.AdvisorId;
            var resolvedAdvisorName = p.Advisor?.FullName ?? p.Student?.Advisor?.FullName;

            matrixItems.Add(new DocumentMatrixItemDto
            {
                ProjectId = p.Id,
                StudentId = p.StudentId,
                StudentControlNumber = p.Student?.ControlNumber ?? string.Empty,
                StudentName = $"{p.Student?.FirstName} {p.Student?.LastName} {p.Student?.LastName2}".Trim(),
                CareerId = p.Student?.CareerId ?? 0,
                CareerName = p.Student != null && careers.TryGetValue(p.Student.CareerId, out var cn) ? cn : "Carrera",
                ProjectTitle = p.Title,
                CompanyName = p.Company?.Name,
                ProjectStatus = p.Status.ToString(),
                AdvisorId = resolvedAdvisorId,
                AdvisorName = resolvedAdvisorName,
                Documents = docMap,
                UploadedCount = uploadedCount,
                RequiredCount = requiredCount,
                IsCompleted = isCompleted,
                IsAccreditation = isAccreditation,
                ProjectType = p.ProjectType
            });
        }

        return matrixItems;
    }

    public async Task<PaginatedResult<DocumentMatrixItemDto>> GetDocumentMatrixAsync(PaginationQuery query, long? careerId = null, string? completionStatus = null, long? advisorId = null)
    {
        var matrixItems = await BuildDocumentMatrixItemsAsync(query.Search, careerId, completionStatus, advisorId);

        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var totalCount = matrixItems.Count;
        var pagedItems = matrixItems
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        return PaginatedResult<DocumentMatrixItemDto>.Create(
            pagedItems,
            totalCount,
            pageNumber,
            pageSize
        );
    }

    public async Task<Result<byte[]>> ExportDocumentMatrixExcelAsync(string? search = null, long? careerId = null, string? completionStatus = null, long? advisorId = null)
    {
        var items = await BuildDocumentMatrixItemsAsync(search, careerId, completionStatus, advisorId);

        var table = new DataTable("Expedientes");
        table.Columns.Add("No. Control", typeof(string));
        table.Columns.Add("Estudiante", typeof(string));
        table.Columns.Add("Carrera", typeof(string));
        table.Columns.Add("Asesor Asignado", typeof(string));
        table.Columns.Add("Anteproyecto", typeof(string));
        table.Columns.Add("Empresa", typeof(string));
        table.Columns.Add("Solicitud (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Carta Aceptación (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Dictamen (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Liberación (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Total Entregados", typeof(int));
        table.Columns.Add("Estatus Expediente", typeof(string));
        table.Columns.Add("Avance", typeof(string));

        foreach (var item in items)
        {
            table.Rows.Add(
                item.StudentControlNumber,
                item.StudentName,
                item.CareerName,
                item.AdvisorName ?? "Sin Asignar",
                item.ProjectTitle,
                item.CompanyName ?? "—",
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("solicitud") ? 1 : 0),
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("carta_aceptacion") ? 1 : 0),
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("dictamen") ? 1 : 0),
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("libranza") ? 1 : 0),
                item.UploadedCount,
                item.IsCompleted ? (item.IsAccreditation ? "Acreditado (InnovaTec)" : "Completado") : "Incompleto",
                $"{item.UploadedCount}/{item.RequiredCount}"
            );
        }

        var legendTable = new DataTable("Leyenda");
        legendTable.Columns.Add("Columna / Concepto", typeof(string));
        legendTable.Columns.Add("Valor", typeof(string));
        legendTable.Columns.Add("Significado / Descripción", typeof(string));

        legendTable.Rows.Add("Solicitud, Carta Aceptación, Dictamen, Liberación", "1", "Documento entregado y registrado en sistema");
        legendTable.Rows.Add("Solicitud, Carta Aceptación, Dictamen, Liberación", "0", "Documento faltante / pendiente de entrega");
        legendTable.Rows.Add("Total Entregados", "0 a 4", "Suma numérica de documentos entregados (permite conteo/fórmulas directas)");
        legendTable.Rows.Add("Estatus Expediente", "Completado", "Expediente con 4 de 4 documentos entregados");
        legendTable.Rows.Add("Estatus Expediente", "Incompleto", "Expediente con documentos pendientes (< 4)");

        var sheets = new Dictionary<string, object>
        {
            ["Expedientes"] = table,
            ["Leyenda_Simbologia"] = legendTable
        };

        using var ms = new MemoryStream();
        MiniExcel.SaveAs(ms, sheets);
        return Result<byte[]>.Success(ms.ToArray());
    }

    public async Task<Result<MissingDocumentsChecklistDto>> GetMissingDocumentsChecklistAsync(long projectId)
    {
        var project = await _context.Projects
            .Include(p => p.Student)
            .Include(p => p.Advisor)
            .Include(p => p.Company)
            .FirstOrDefaultAsync(p => p.Id == projectId && p.IsActive);

        if (project == null)
            return Result<MissingDocumentsChecklistDto>.Failure("Anteproyecto no encontrado o inactivo.", 404);

        var resolvedAdvisorId = project.AdvisorId ?? project.Student?.AdvisorId;

        // Validación estricta de alcance según roles:
        if (_currentUser.Role == UserRole.Advisor)
        {
            var adv = await _context.Advisors.FirstOrDefaultAsync(a => a.UserId == _currentUser.UserId && a.IsActive);
            if (adv == null || resolvedAdvisorId != adv.Id)
            {
                return Result<MissingDocumentsChecklistDto>.Failure("No autorizado: Solo puedes consultar los documentos faltantes de tus propios alumnos asesorados.", 403);
            }
        }
        else if (_currentUser.Role == UserRole.CareerHead)
        {
            var adv = await _context.Advisors.FirstOrDefaultAsync(a => a.UserId == _currentUser.UserId && a.IsActive);
            if (adv == null || resolvedAdvisorId != adv.Id)
            {
                return Result<MissingDocumentsChecklistDto>.Failure("Como Jefe de Carrera, esta vista de documentos faltantes de asesor solo está disponible para tus propios alumnos asesorados.", 403);
            }
        }
        else if (!(_currentUser.Role == UserRole.Admin || _currentUser.Role == UserRole.Academic || _currentUser.Role == UserRole.Director || _currentUser.Role == UserRole.Coordinator))
        {
            return Result<MissingDocumentsChecklistDto>.Failure("No cuenta con permisos para consultar la lista de documentos de este asesorado.", 403);
        }

        var student = project.Student;
        var activeDocs = await _context.Documents
            .Where(d => d.ProjectId == projectId && d.IsActive)
            .OrderByDescending(d => d.Id)
            .ToListAsync();

        var isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";

        var requiredSpecs = isAccreditation
            ? new List<(string Type, string Name, string Stage, string? Prerequisite)>
            {
                (DocumentType.ConstanciaAcreditacion, "Constancia de Acreditación (InnovaTec / HackaTec)", "Inicio", null),
                (DocumentType.Dictamen, "Dictamen de Aprobación", "Dictamen", "Constancia de acreditación"),
                (DocumentType.Libranza, "Oficio de Liberación de Residencia", "Final", "Dictamen aprobado")
            }
            : new List<(string Type, string Name, string Stage, string? Prerequisite)>
            {
                (DocumentType.CartaAceptacion, "Carta de Aceptación Oficial de la Empresa", "Inicio", null),
                (DocumentType.Formato29, "Formato 29 (Primer Seguimiento / Parcial 1)", "Seguimiento", "Carta de Aceptación registrada"),
                (DocumentType.Formato29V2, "Formato 29 (Segundo Seguimiento / Parcial 2)", "Seguimiento", "Formato 29 previo aprobado"),
                (DocumentType.Formato30, "Formato 30 (Evaluación Final de Residencia)", "Cierre", "Formatos de seguimiento aprobados"),
                (DocumentType.CartaTerminacion, "Carta de Terminación emitida por la Empresa", "Cierre", "Formatos de seguimiento concluidos"),
                (DocumentType.ProyectoFinal, "Reporte de Proyecto Final de Residencia", "Cierre", "Formatos de seguimiento y Carta de Terminación")
            };

        var uploadedSummaries = new List<UploadedDocumentSummaryDto>();
        var missingItems = new List<MissingDocumentItemDto>();

        var docGrouped = activeDocs
            .GroupBy(d => d.DocumentType.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

        foreach (var doc in activeDocs)
        {
            uploadedSummaries.Add(new UploadedDocumentSummaryDto
            {
                Id = doc.Id,
                DocumentType = doc.DocumentType,
                Name = GetFriendlyDocumentTypeName(doc.DocumentType),
                FileName = doc.FileName,
                Status = doc.Status,
                RejectionReason = doc.RejectionReason,
                UploadedAt = doc.UploadedAt
            });
        }

        foreach (var spec in requiredSpecs)
        {
            var key = spec.Type.ToLowerInvariant();
            bool isUploaded = false;
            Document? matchedDoc = null;

            if (key == DocumentType.CartaAceptacion.ToLowerInvariant())
            {
                if (docGrouped.TryGetValue(DocumentType.CartaAceptacion.ToLowerInvariant(), out matchedDoc) ||
                    docGrouped.TryGetValue(DocumentType.CartaAprobacion.ToLowerInvariant(), out matchedDoc))
                {
                    isUploaded = true;
                }
            }
            else if (docGrouped.TryGetValue(key, out matchedDoc))
            {
                isUploaded = true;
            }

            bool isRejected = matchedDoc != null && string.Equals(matchedDoc.Status, DocumentStatus.Rejected, StringComparison.OrdinalIgnoreCase);

            if (!isUploaded || isRejected)
            {
                bool isOverdue = false;
                DateTime? deadline = null;

                if (key == DocumentType.Formato29.ToLowerInvariant() && student?.Formato29Deadline.HasValue == true)
                {
                    deadline = student.Formato29Deadline.Value;
                    if (DateTime.UtcNow > deadline.Value) isOverdue = true;
                }
                else if ((key == DocumentType.Formato29V2.ToLowerInvariant() || key == DocumentType.Formato30.ToLowerInvariant()) && student?.Formato30Deadline.HasValue == true)
                {
                    deadline = student.Formato30Deadline.Value;
                    if (DateTime.UtcNow > deadline.Value) isOverdue = true;
                }

                string? statusNote = isRejected 
                    ? $"Documento devuelto/rechazado: {matchedDoc?.RejectionReason ?? "Requiere corrección"}"
                    : (isOverdue ? "Fecha límite de entrega vencida" : "Aún no ha sido subido por el alumno");

                missingItems.Add(new MissingDocumentItemDto
                {
                    DocumentType = spec.Type,
                    Name = spec.Name,
                    Stage = spec.Stage,
                    IsOverdue = isOverdue,
                    Deadline = deadline,
                    Prerequisite = spec.Prerequisite,
                    StatusNote = statusNote
                });
            }
        }

        var career = student != null ? await _context.Careers.FirstOrDefaultAsync(c => c.Id == student.CareerId) : null;

        var resultDto = new MissingDocumentsChecklistDto
        {
            ProjectId = project.Id,
            StudentId = project.StudentId,
            StudentName = $"{student?.FirstName} {student?.LastName} {student?.LastName2}".Trim(),
            StudentControlNumber = student?.ControlNumber ?? string.Empty,
            CareerId = student?.CareerId ?? 0,
            CareerName = career?.Name ?? "Carrera",
            AdvisorId = resolvedAdvisorId,
            AdvisorName = project.Advisor?.FullName ?? student?.Advisor?.FullName,
            IsAccreditation = isAccreditation,
            ProjectType = project.ProjectType ?? "ordinario",
            TotalRequired = requiredSpecs.Count,
            TotalUploaded = requiredSpecs.Count - missingItems.Count,
            TotalMissing = missingItems.Count,
            IsComplete = missingItems.Count == 0,
            MissingDocuments = missingItems,
            UploadedDocuments = uploadedSummaries
        };

        return Result<MissingDocumentsChecklistDto>.Success(resultDto);
    }
}
