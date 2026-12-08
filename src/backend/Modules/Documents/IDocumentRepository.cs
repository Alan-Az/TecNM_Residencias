using TecNM.Residency.Advisors;
using TecNM.Residency.Common;
using TecNM.Residency.Notifications;
using TecNM.Residency.Projects;

namespace TecNM.Residency.Documents;

public interface IDocumentRepository
{
    Task<Document?> GetByIdAsync(long id);
    Task<List<Document>> GetActiveByProjectIdAsync(long projectId);
    Task<PaginatedResult<Document>> GetPagedByProjectIdAsync(long projectId, PaginationQuery query, bool includeInactive = false);
    Task AddAsync(Document document);
    Task UpdateAsync(Document document);
    Task SaveChangesAsync();
    Task<List<Document>> GetActiveByProjectAndTypeAsync(long projectId, string normalizedType);
    Task AddNotificationAsync(Notification notification);
    Task<int> CountActiveAdvisorySessionsAsync(long projectId);
    Task<Advisor?> GetActiveAdvisorByEmailAsync(string email);
    Task<List<long>> GetAcceptedProjectIdsAsync();
    Task<List<Project>> GetPendingAcceptanceProjectsAsync(long? careerId, long? advisorId, List<long> acceptedProjectIds);
    Task<Dictionary<long, string>> GetCareersMapAsync();
    Task<List<Project>> GetProjectsForMatrixAsync(string? search, long? careerId, long? advisorId);
    Task<List<Document>> GetActiveDocumentsByProjectIdsForMatrixAsync(List<long> projectIds);
    Task<Project?> GetActiveProjectWithDetailsAsync(long projectId);
    Task<string?> GetCareerNameByIdAsync(long careerId);
}
