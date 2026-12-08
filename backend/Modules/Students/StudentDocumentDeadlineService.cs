using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Common;
using TecNM.Residency.Common.Settings;
using TecNM.Residency.Documents;
using TecNM.Residency.Projects;

namespace TecNM.Residency.Students;

public interface IStudentDocumentDeadlineService
{
    Task<Result<StudentDeadlineInfoDto>> GetStudentDocumentDeadlinesAsync(long id);
    Task<Result<StudentDeadlineInfoDto>> GetMyDocumentDeadlinesAsync(long userId);
    Task<Result<bool>> UpdateStudentDocumentDeadlinesAsync(long id, UpdateStudentDocumentDeadlinesDto dto);
    Task<Result<StudentFormatDocumentsDto>> GetStudentFormatDocumentsAsync(long id);
    Task<Result<GlobalDocumentDeadlinesDto>> GetGlobalDocumentDeadlinesAsync();
    Task<Result<bool>> UpdateGlobalDocumentDeadlinesAsync(GlobalDocumentDeadlinesDto dto, long userId);
}

public class StudentDocumentDeadlineService : IStudentDocumentDeadlineService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly ISystemSettingService _settingService;

    public StudentDocumentDeadlineService(
        AppDbContext context,
        ICurrentUserService currentUser,
        ISystemSettingService settingService)
    {
        _context = context;
        _currentUser = currentUser;
        _settingService = settingService;
    }

    public async Task<Result<StudentDeadlineInfoDto>> GetStudentDocumentDeadlinesAsync(long id)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, id);
        if (student is null)
            return Result<StudentDeadlineInfoDto>.Failure("Estudiante no encontrado", 404);

        return await BuildStudentDeadlineInfoAsync(student);
    }

    public async Task<Result<StudentDeadlineInfoDto>> GetMyDocumentDeadlinesAsync(long userId)
    {
        var email = (_currentUser.Email ?? string.Empty).Trim().ToLowerInvariant();
        var student = !string.IsNullOrWhiteSpace(email)
            ? await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == email && s.IsActive)
            : await _context.Students.FirstOrDefaultAsync(s => s.Id == userId && s.IsActive);

        if (student is null)
            return Result<StudentDeadlineInfoDto>.Failure("Perfil de estudiante no encontrado", 404);

        return await BuildStudentDeadlineInfoAsync(student);
    }

    public async Task<Result<bool>> UpdateStudentDocumentDeadlinesAsync(long id, UpdateStudentDocumentDeadlinesDto dto)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, id);
        if (student is null)
            return Result<bool>.Failure("Estudiante no encontrado", 404);

        if (dto.Formato29Deadline.HasValue)
            student.Formato29Deadline = dto.Formato29Deadline.Value;

        if (dto.Formato30Deadline.HasValue)
            student.Formato30Deadline = dto.Formato30Deadline.Value;

        _context.Students.Update(student);
        await _context.SaveChangesAsync();
        return Result<bool>.Success(true);
    }

    public async Task<Result<StudentFormatDocumentsDto>> GetStudentFormatDocumentsAsync(long id)
    {
        var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == id && s.IsActive);
        if (student == null)
            return Result<StudentFormatDocumentsDto>.Failure("Estudiante no encontrado.", 404);

        var project = await _context.Projects
            .Where(p => p.StudentId == student.Id && p.IsActive)
            .OrderByDescending(p => p.Id)
            .FirstOrDefaultAsync();

        var docs = project != null
            ? await _context.Documents.Where(d => d.ProjectId == project.Id && d.IsActive).OrderByDescending(d => d.Id).ToListAsync()
            : new List<Document>();

        var docDtos = docs.Select(d => new DocumentResponseDto
        {
            Id = d.Id,
            ProjectId = d.ProjectId,
            DocumentType = d.DocumentType,
            FileName = d.FileName,
            FilePath = d.FilePath,
            FileSize = d.FileSize,
            ContentType = d.ContentType,
            Status = d.Status,
            RejectionReason = d.RejectionReason,
            UploadedAt = d.UploadedAt,
            IsActive = d.IsActive,
            IsVisible = d.IsVisible,
            DisplayOrder = d.DisplayOrder,
            CreatedAt = d.CreatedAt,
            UpdatedAt = d.UpdatedAt,
            CreatedBy = d.CreatedBy,
            UpdatedBy = d.UpdatedBy,
            DeletedBy = d.DeletedBy,
            DeletedAt = d.DeletedAt
        }).ToList();

        return Result<StudentFormatDocumentsDto>.Success(new StudentFormatDocumentsDto
        {
            StudentId = student.Id,
            ControlNumber = student.ControlNumber,
            FullName = $"{student.FirstName} {student.LastName} {student.LastName2}".Trim().Replace("  ", " "),
            ProjectId = project?.Id,
            ProjectTitle = project?.Title,
            Documents = docDtos
        });
    }

    public async Task<Result<GlobalDocumentDeadlinesDto>> GetGlobalDocumentDeadlinesAsync() =>
        Result<GlobalDocumentDeadlinesDto>.Success(await _settingService.GetGlobalDocumentDeadlinesAsync());

    public Task<Result<bool>> UpdateGlobalDocumentDeadlinesAsync(GlobalDocumentDeadlinesDto dto, long userId) =>
        _settingService.UpdateGlobalDocumentDeadlinesAsync(dto, userId);

    private async Task<Result<StudentDeadlineInfoDto>> BuildStudentDeadlineInfoAsync(Student student)
    {
        var project = await _context.Projects
            .Where(p => p.StudentId == student.Id && p.IsActive)
            .OrderByDescending(p => p.Id)
            .FirstOrDefaultAsync();

        var docs = project != null
            ? await _context.Documents.Where(d => d.ProjectId == project.Id && d.IsActive).OrderByDescending(d => d.Id).ToListAsync()
            : new List<Document>();

        var f29 = docs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29, StringComparison.OrdinalIgnoreCase));
        var f29v2 = docs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato29V2, StringComparison.OrdinalIgnoreCase));
        var f30 = docs.FirstOrDefault(d => d.DocumentType.Equals(DocumentType.Formato30, StringComparison.OrdinalIgnoreCase));

        bool isAccreditation = project != null &&
            (project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec"
             || (!string.IsNullOrWhiteSpace(project.ProjectType) &&
                (project.ProjectType.Contains("innovatec", StringComparison.OrdinalIgnoreCase) || project.ProjectType.Contains("hackatec", StringComparison.OrdinalIgnoreCase))));

        bool hasApprovedProject = project != null &&
            (project.Status == ProjectStatus.Approved || project.Status == ProjectStatus.InProgress || project.Status == ProjectStatus.Completed);

        var acceptanceDoc = docs.FirstOrDefault(d =>
            (d.DocumentType.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase) ||
             d.DocumentType.Equals(DocumentType.CartaAprobacion, StringComparison.OrdinalIgnoreCase) ||
             d.DocumentType.Equals(DocumentType.ConstanciaAcreditacion, StringComparison.OrdinalIgnoreCase)) &&
            d.IsActive);

        bool hasApprovedAcceptanceLetter = acceptanceDoc != null &&
            string.Equals(acceptanceDoc.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);

        bool isEligibleForDeadlines = hasApprovedProject && hasApprovedAcceptanceLetter;
        bool canUploadSecondPhase = f29 != null && string.Equals(f29.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);

        bool isBlocked = false;
        string? blockedReason = null;

        var f29Deadline = student.Formato29Deadline;
        var f30Deadline = student.Formato30Deadline;
        if (!f29Deadline.HasValue || !f30Deadline.HasValue)
        {
            var global = await _settingService.GetGlobalDocumentDeadlinesAsync();
            if (!f29Deadline.HasValue) f29Deadline = global.Formato29Deadline;
            if (!f30Deadline.HasValue) f30Deadline = global.Formato30Deadline;
        }

        if (isEligibleForDeadlines)
        {
            if (f29Deadline.HasValue && DateTime.UtcNow > f29Deadline.Value
                && (f29 == null || !string.Equals(f29.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase)))
            {
                isBlocked = true;
                blockedReason = "La fecha límite del Formato 29 ha vencido y requiere validación de la coordinación.";
            }

            if (f30Deadline.HasValue && DateTime.UtcNow > f30Deadline.Value)
            {
                bool f29v2Ok = f29v2 != null && string.Equals(f29v2.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                bool f30Ok = f30 != null && string.Equals(f30.Status, DocumentStatus.Approved, StringComparison.OrdinalIgnoreCase);
                if (!f29v2Ok || !f30Ok)
                {
                    isBlocked = true;
                    blockedReason = "La fecha límite de entrega de los Formatos 29 (segunda entrega) y 30 ha vencido.";
                }
            }
        }

        return Result<StudentDeadlineInfoDto>.Success(new StudentDeadlineInfoDto
        {
            StudentId = student.Id,
            ControlNumber = student.ControlNumber,
            FirstName = student.FirstName,
            LastName = student.LastName,
            LastName2 = student.LastName2 ?? string.Empty,
            FullName = $"{student.FirstName} {student.LastName} {student.LastName2}".Trim().Replace("  ", " "),
            Formato29Deadline = f29Deadline,
            Formato30Deadline = f30Deadline,
            Formato29Status = f29?.Status ?? "not_uploaded",
            Formato29RejectionReason = f29?.RejectionReason,
            Formato29V2Status = f29v2?.Status ?? "not_uploaded",
            Formato29V2RejectionReason = f29v2?.RejectionReason,
            Formato30Status = f30?.Status ?? "not_uploaded",
            Formato30RejectionReason = f30?.RejectionReason,
            CanUploadSecondPhase = canUploadSecondPhase,
            HasApprovedProject = hasApprovedProject,
            HasApprovedAcceptanceLetter = hasApprovedAcceptanceLetter,
            IsAccreditation = isAccreditation,
            IsEligibleForFormatDeadlines = isEligibleForDeadlines,
            IsDocumentBlocked = isBlocked,
            BlockedReason = blockedReason
        });
    }
}
