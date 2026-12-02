using TecNM.Residency.Common;
using TecNM.Residency.Documents;
using TecNM.Residency.Projects;

namespace TecNM.Residency.Students;

public interface IStudentRepository
{
    Task<PaginatedResult<Student>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, bool onlyApprovedProject = false, long? careerId = null, bool excludeEvaluated = false, string? assignmentStatus = null, string? acceptanceLetterStatus = null, string? residencyStage = null, long? advisorId = null);
    Task<List<Student>> GetAllForExportAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false, bool onlyApprovedProject = false, long? careerId = null, bool excludeEvaluated = false, string? assignmentStatus = null, string? acceptanceLetterStatus = null, string? residencyStage = null, long? advisorId = null);
    Task<List<Student>> GetOptionsAsync();
    Task<Student?> GetByIdAsync(long id);
    Task<Student?> GetByControlNumberAsync(string controlNumber);
    Task<Student?> GetByEmailAsync(string email);
    Task<Student> AddAsync(Student student);
    Task UpdateAsync(Student student);

    Task<StudentBlock?> GetActiveBlockAsync(long studentId);
    Task<StudentBlock> AddBlockAsync(StudentBlock block);
    Task UpdateBlockAsync(StudentBlock block);
    Task<List<StudentBlock>> GetBlockHistoryAsync(long studentId);

    Task<Student?> GetActiveWithRequirementsByIdAsync(long studentId, CancellationToken ct = default);
    Task<List<EligibilityRequirement>> GetActiveEligibilityRequirementsAsync(CancellationToken ct = default);
    void AddRequirementStatus(StudentRequirementStatus status);
    Task SaveChangesAsync(CancellationToken ct = default);

    Task<List<Project>> GetActiveProjectsByStudentIdsAsync(List<long> studentIds);
    Task<List<Document>> GetActiveDocumentsByProjectIdsAsync(List<long> projectIds, params string[] documentTypes);
    Task<Dictionary<long, string>> GetCareerNamesByIdsAsync(List<long> careerIds);
    Task<string?> GetCareerNameByIdAsync(long careerId);
    Task<Document?> GetFirstActiveDocumentByProjectAndTypesAsync(long projectId, params string[] documentTypes);
    Task<bool> HasActiveDocumentByProjectAndTypesAsync(long projectId, params string[] documentTypes);
    Task<Student?> GetByControlNumberWithRequirementsAsync(string normalizedControlNumber);
    Task<bool> ExistsByEmailExcludingStudentAsync(string normalizedEmail, long excludeStudentId);
    Task<List<Student>> GetActiveStudentsPendingPresentationLetterAsync();
    Task<Student?> GetActiveByIdAsync(long studentId);
    Task<Student?> GetActiveByEmailAsync(string normalizedEmail);
    Task<Project?> GetActiveProjectWithCompanyByStudentIdAsync(long studentId);
    Task<Project?> GetLatestActiveProjectByStudentIdAsync(long studentId);
    Task<List<Document>> GetActiveDocumentsByProjectIdAsync(long projectId);
    Task<List<EligibilityRequirement>> EnsureDefaultEligibilityRequirementsAsync();
    Task<List<StudentRequirementStatus>> GetRequirementStatusesByStudentIdAsync(long studentId);
}
