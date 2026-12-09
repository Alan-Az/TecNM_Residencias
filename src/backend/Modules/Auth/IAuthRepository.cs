using TecNM.Residency.Advisors;
using TecNM.Residency.Students;

namespace TecNM.Residency.Auth;

public interface IAuthRepository
{
    Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds);
    Task<List<UserRoleAssignment>> GetActiveRoleAssignmentsAsync(Guid centralId);
    Task<Advisor?> GetActiveAdvisorByCentralIdAsync(Guid centralId);
    Task<CareerHead?> GetActiveCareerHeadByCentralIdAsync(Guid centralId);
    Task<Student?> GetStudentForLoginByCentralIdAsync(Guid centralId);
    Task<Student?> AutoRegisterStudentAsync(Guid centralId, string email, string? firstNames, string? paternalLastName, string? maternalLastName);
    Task SaveChangesAsync();
    Task SyncStaffIdentityAsync(Guid centralId, string? firstNames, string? paternalLastName, string? maternalLastName);
    Task<(long Id, string FullName)?> GetActiveAdvisorSummaryByCentralIdAsync(Guid centralId);
    Task<(string FullName, long CareerId)?> GetActiveCareerHeadSummaryByCentralIdAsync(Guid centralId);
    Task<List<UserCareer>> GetActiveUserCareersByCentralIdAsync(Guid centralId);
    Task<List<string>> GetActivePermissionSlugsByRoleIdsAsync(List<long> roleIds);
    Task<List<string>> GetActivePermissionSlugsByRoleCodeAsync(string roleCode);
}
