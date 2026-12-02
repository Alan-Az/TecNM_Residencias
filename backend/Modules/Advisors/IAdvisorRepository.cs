using TecNM.Residency.Common;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Advisors;

public interface IAdvisorRepository
{
    Task<PaginatedResult<Advisor>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, long? departmentId = null);
    Task<List<Advisor>> GetAllForExportAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false, long? departmentId = null);
    Task<List<Advisor>> GetOptionsAsync();
    Task<Advisor?> GetByIdAsync(long id);
    Task<Advisor?> GetByEmailAsync(string email);
    Task<Advisor> AddAsync(Advisor advisor);
    Task UpdateAsync(Advisor advisor);
    Task EnsureAdvisorDepartmentAsync(long advisorId, long departmentId, long? createdBy);
    Task<bool> HasValidAcceptanceDocumentAsync(long projectId, bool isAccreditation);
    Task<List<Student>> GetAssignedStudentsAsync(long advisorId);
    Task<List<Project>> GetActiveProjectsByStudentIdsAsync(List<long> studentIds);
    Task<Dictionary<long, int>> GetAdvisorySessionCountsByProjectIdsAsync(long advisorId, List<long> projectIds);
}
