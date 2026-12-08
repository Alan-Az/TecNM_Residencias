using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Companies;
using TecNM.Residency.Documents;
using TecNM.Residency.Students;

namespace TecNM.Residency.Projects;

public interface IProjectAccreditationService
{
    Task<Result<ProjectResponseDto>> CreateAccreditationProjectAsync(CreateAccreditationDto dto, string uploadsRootPath);
    Task<Result<ProjectResponseDto>> ReviewAccreditationAsync(long id, ReviewAccreditationDto dto);
    Task<Result<ProjectResponseDto>> ResubmitAccreditationAsync(long id, ResubmitAccreditationDto dto, string uploadsRootPath);
}

public class ProjectAccreditationService : IProjectAccreditationService
{
    private readonly IProjectRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly AppDbContext _context;
    private readonly IAdvisorRepository _advisorRepository;
    private readonly ICompanyRepository _companyRepository;
    private readonly IDocumentRepository _documentRepository;

    public ProjectAccreditationService(
        IProjectRepository repository,
        ICurrentUserService currentUser,
        AppDbContext context,
        IAdvisorRepository advisorRepository,
        ICompanyRepository companyRepository,
        IDocumentRepository documentRepository)
    {
        _repository = repository;
        _currentUser = currentUser;
        _context = context;
        _advisorRepository = advisorRepository;
        _companyRepository = companyRepository;
        _documentRepository = documentRepository;
    }

    public async Task<Result<ProjectResponseDto>> CreateAccreditationProjectAsync(CreateAccreditationDto dto, string uploadsRootPath)
    {
        if (dto == null)
            return Result<ProjectResponseDto>.Failure("Los datos de la solicitud no pueden ser nulos.");

        if (!_currentUser.IsInRole(UserRole.Student))
            return Result<ProjectResponseDto>.Failure("Solo los estudiantes pueden solicitar la acreditación de residencia.", 403);

        var student = await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty);
        if (student == null)
            return Result<ProjectResponseDto>.Failure("No se encontró un expediente de estudiante asociado a tu cuenta.", 404);

        var activeProject = await _repository.GetActiveByStudentIdAsync(student.Id);
        if (activeProject != null)
            return Result<ProjectResponseDto>.Failure($"Ya cuentas con un proyecto o trámite de residencia vigente (#{activeProject.Id} — {activeProject.Title}).", 409);

        var fileError = ValidateAccreditationFile(dto.File, "La constancia o formato de acreditación es obligatorio.");
        if (fileError != null) return Result<ProjectResponseDto>.Failure(fileError);

        var eventDisplayName = "InnovaTecNM Nacional";
        var projectTitle = string.IsNullOrWhiteSpace(dto.ProjectTitle)
            ? $"Acreditación de Residencia por {eventDisplayName}"
            : dto.ProjectTitle.Trim();

        var companyId = await ResolveInstitutionalCompanyIdAsync();

        var project = new Project
        {
            StudentId = student.Id,
            AdvisorId = null,
            CompanyId = companyId,
            Title = projectTitle,
            ProjectType = "acreditacion_innovatec",
            ProblemStatement = "Acreditación de Residencia Profesional por participación y acreditación en la Cumbre Nacional InnovaTecNM a nivel nacional.",
            Justification = "Lineamientos institucionales del TecNM para la acreditación directa de Residencia Profesional mediante el certamen InnovaTecNM Nacional.",
            GeneralObjective = $"Acreditar y liberar la Residencia Profesional mediante constancia oficial de {eventDisplayName}.",
            Status = ProjectStatus.UnderReview,
            StartDate = DateTime.UtcNow,
            EndDate = DateTime.UtcNow,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        var createdProject = await _repository.CreateAsync(project);
        var (relativePath, contentType) = await SaveConstanciaFileAsync(dto.File!, createdProject.Id, uploadsRootPath);

        await _documentRepository.AddAsync(new Document
        {
            ProjectId = createdProject.Id,
            DocumentType = DocumentType.ConstanciaAcreditacion,
            FileName = dto.File!.FileName,
            FilePath = relativePath,
            FileSize = dto.File.Length,
            ContentType = contentType,
            Status = DocumentStatus.Uploaded,
            UploadedAt = DateTime.UtcNow,
            IsActive = true,
            IsVisible = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        });
        await _documentRepository.SaveChangesAsync();

        var fullProject = await _repository.GetByIdAsync(createdProject.Id);
        return Result<ProjectResponseDto>.Success(ProjectService.MapToDto(fullProject ?? createdProject));
    }

    public async Task<Result<ProjectResponseDto>> ReviewAccreditationAsync(long id, ReviewAccreditationDto dto)
    {
        if (dto == null)
            return Result<ProjectResponseDto>.Failure("Los datos de revisión son obligatorios.");

        var isAuthorizedReviewer = _currentUser.IsInRole(UserRole.Admin)
            || _currentUser.IsInRole(UserRole.CareerHead)
            || _currentUser.IsInRole(UserRole.DepartmentHead);

        if (!isAuthorizedReviewer)
            return Result<ProjectResponseDto>.Failure("Solo el Jefe de Carrera y el Administrador pueden dictaminar acreditaciones de residencia.", 403);

        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("Proyecto no encontrado.", 404);

        if (project.ProjectType is not ("acreditacion_hackatec" or "acreditacion_innovatec"))
            return Result<ProjectResponseDto>.Failure("Este proyecto no corresponde a un trámite de acreditación por InnovaTecNM Nacional.", 400);

        if (_currentUser.IsInRole(UserRole.CareerHead) && !_currentUser.IsInRole(UserRole.Admin)
            && _currentUser.CareerId.HasValue && project.Student?.CareerId != _currentUser.CareerId.Value)
            return Result<ProjectResponseDto>.Failure("No tienes permisos para dictaminar estudiantes de otra carrera.", 403);

        var pagedDocs = await _documentRepository.GetPagedByProjectIdAsync(project.Id, new PaginationQuery { PageNumber = 1, PageSize = 10 });
        var constanciaDoc = pagedDocs.Items.FirstOrDefault(d => d.DocumentType == DocumentType.ConstanciaAcreditacion && d.IsActive);

        if (dto.Approved)
        {
            project.Status = ProjectStatus.Approved;
            project.ReviewComments = !string.IsNullOrWhiteSpace(dto.Observations)
                ? dto.Observations.Trim()
                : "Constancia y acreditación validada con éxito. Anteproyecto aprobado para inicio de residencia.";
            await AssignAdvisorIfProvidedAsync(project, dto.AdvisorId);
            await UpdateConstanciaStatusAsync(constanciaDoc, DocumentStatus.Approved, null);
        }
        else if (dto.Denied)
        {
            project.Status = ProjectStatus.Rejected;
            project.ReviewComments = !string.IsNullOrWhiteSpace(dto.Observations)
                ? dto.Observations.Trim()
                : "Acreditación por InnovaTecNM Nacional no aprobada por la Jefatura de Carrera.";
            await UpdateConstanciaStatusAsync(constanciaDoc, DocumentStatus.Rejected, project.ReviewComments);
        }
        else
        {
            project.Status = ProjectStatus.Draft;
            project.ReviewComments = !string.IsNullOrWhiteSpace(dto.Observations)
                ? dto.Observations.Trim()
                : "Se requieren correcciones en el formato o legibilidad de la constancia adjunta.";
            await UpdateConstanciaStatusAsync(constanciaDoc, DocumentStatus.Rejected, dto.Observations?.Trim());
        }

        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;
        await _repository.UpdateAsync(project);

        var updated = await _repository.GetByIdAsync(project.Id);
        return Result<ProjectResponseDto>.Success(ProjectService.MapToDto(updated ?? project));
    }

    public async Task<Result<ProjectResponseDto>> ResubmitAccreditationAsync(long id, ResubmitAccreditationDto dto, string uploadsRootPath)
    {
        var fileError = ValidateAccreditationFile(dto?.File, "Debe adjuntar la nueva constancia en archivo digital.");
        if (fileError != null) return Result<ProjectResponseDto>.Failure(fileError);

        var student = _currentUser.IsInRole(UserRole.Student)
            ? await _context.FindAccessibleStudentByEmailAsync(_currentUser, _currentUser.Email ?? string.Empty)
            : null;

        var project = await _repository.GetByIdAsync(id);
        if (project == null)
            return Result<ProjectResponseDto>.Failure("Proyecto no encontrado.", 404);

        if (!_currentUser.IsInRole(UserRole.Admin) && (student == null || project.StudentId != student.Id))
            return Result<ProjectResponseDto>.Failure("No tienes permiso para actualizar este expediente.", 403);

        if (project.ProjectType is not ("acreditacion_hackatec" or "acreditacion_innovatec"))
            return Result<ProjectResponseDto>.Failure("El proyecto indicado no es una acreditación de InnovaTecNM Nacional.", 400);

        if (project.Status == ProjectStatus.Completed)
            return Result<ProjectResponseDto>.Failure("El trámite de acreditación ya fue concluido y liberado.", 400);

        var (relativePath, contentType) = await SaveConstanciaFileAsync(dto!.File!, project.Id, uploadsRootPath);

        var pagedDocs = await _documentRepository.GetPagedByProjectIdAsync(project.Id, new PaginationQuery { PageNumber = 1, PageSize = 10 });
        var constanciaDoc = pagedDocs.Items.FirstOrDefault(d => d.DocumentType == DocumentType.ConstanciaAcreditacion && d.IsActive);

        if (constanciaDoc != null)
        {
            constanciaDoc.FileName = dto.File.FileName;
            constanciaDoc.FilePath = relativePath;
            constanciaDoc.FileSize = dto.File.Length;
            constanciaDoc.ContentType = contentType;
            constanciaDoc.Status = DocumentStatus.Uploaded;
            constanciaDoc.RejectionReason = null;
            constanciaDoc.UploadedAt = DateTime.UtcNow;
            constanciaDoc.UpdatedAt = DateTime.UtcNow;
            constanciaDoc.UpdatedBy = _currentUser.Email;
            await _documentRepository.UpdateAsync(constanciaDoc);
            await _documentRepository.SaveChangesAsync();
        }
        else
        {
            await _documentRepository.AddAsync(new Document
            {
                ProjectId = project.Id,
                DocumentType = DocumentType.ConstanciaAcreditacion,
                FileName = dto.File.FileName,
                FilePath = relativePath,
                FileSize = dto.File.Length,
                ContentType = contentType,
                Status = DocumentStatus.Uploaded,
                UploadedAt = DateTime.UtcNow,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.Email
            });
            await _documentRepository.SaveChangesAsync();
        }

        project.Status = ProjectStatus.UnderReview;
        project.ReviewComments = "Nueva constancia adjuntada por el estudiante. Pendiente de dictamen por Jefatura de Carrera.";
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        await _repository.UpdateAsync(project);
        var updated = await _repository.GetByIdAsync(project.Id);
        return Result<ProjectResponseDto>.Success(ProjectService.MapToDto(updated ?? project));
    }

    private static string? ValidateAccreditationFile(Microsoft.AspNetCore.Http.IFormFile? file, string requiredMessage)
    {
        if (file == null || file.Length == 0) return requiredMessage;
        if (file.Length > 5 * 1024 * 1024) return "El archivo excede el límite máximo permitido de 5MB.";
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            return "Solo se admiten constancias en formato PDF o imagen (JPG, PNG).";
        return null;
    }

    private async Task<long> ResolveInstitutionalCompanyIdAsync()
    {
        var allCompanies = await _companyRepository.GetAllAsync();
        var itmCompany = allCompanies.FirstOrDefault(c =>
            c.Name.Equals("INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA", StringComparison.OrdinalIgnoreCase) ||
            (c.LegalName != null && c.LegalName.Equals("INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA", StringComparison.OrdinalIgnoreCase)) ||
            c.Name.Contains("SUPERIOR DE MONCLOVA", StringComparison.OrdinalIgnoreCase));

        if (itmCompany != null) return itmCompany.Id;

        var institutional = new Company
        {
            Name = "INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA",
            LegalName = "Instituto Tecnológico Superior de Monclova",
            Rfc = "ITM980101AA1",
            Sector = "Educación Superior / Público",
            Address = "Av. Tecnológico s/n, Col. Tecnológico, Monclova, Coahuila",
            ContactName = "Jefatura de Vinculación y Residencias",
            ContactEmail = "vinculacion@monclova.tecnm.mx",
            ContactPhone = "866-639-1400",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await _companyRepository.AddAsync(institutional);
        return institutional.Id;
    }

    private static async Task<(string RelativePath, string ContentType)> SaveConstanciaFileAsync(Microsoft.AspNetCore.Http.IFormFile file, long projectId, string uploadsRootPath)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var docsDir = Path.Combine(uploadsRootPath, "documents");
        if (!Directory.Exists(docsDir)) Directory.CreateDirectory(docsDir);

        var uniqueFileName = $"{projectId}_constancia_acreditacion_{Guid.NewGuid()}{extension}";
        var relativePath = Path.Combine("documents", uniqueFileName).Replace('\\', '/');
        var fullPath = Path.Combine(docsDir, uniqueFileName);

        using (var stream = new FileStream(fullPath, FileMode.Create))
            await file.CopyToAsync(stream);

        var contentType = !string.IsNullOrEmpty(file.ContentType)
            ? file.ContentType
            : extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/pdf"
            };

        return (relativePath, contentType);
    }

    private async Task AssignAdvisorIfProvidedAsync(Project project, long? advisorId)
    {
        if (!advisorId.HasValue || advisorId.Value <= 0) return;
        var advisor = await _advisorRepository.GetByIdAsync(advisorId.Value);
        if (advisor == null) return;

        project.AdvisorId = advisor.Id;
        if (project.StudentId <= 0) return;

        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, project.StudentId);
        if (student == null) return;

        student.AdvisorId = advisor.Id;
        student.AdvisorAssignedAt = DateTime.UtcNow;
        student.UpdatedAt = DateTime.UtcNow;
        student.UpdatedBy = _currentUser.Email;
        _context.Students.Update(student);
        await _context.SaveChangesAsync();
    }

    private async Task UpdateConstanciaStatusAsync(Document? doc, string status, string? rejectionReason)
    {
        if (doc == null) return;
        doc.Status = status;
        doc.RejectionReason = rejectionReason;
        doc.UpdatedAt = DateTime.UtcNow;
        doc.UpdatedBy = _currentUser.Email;
        await _documentRepository.UpdateAsync(doc);
        await _documentRepository.SaveChangesAsync();
    }
}
