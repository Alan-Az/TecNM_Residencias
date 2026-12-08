using TecNM.Residency.Advisors;
using TecNM.Residency.Students;

namespace TecNM.Residency.Auth;

public interface IAuthRepository
{
    Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds);
    Task<List<UserRoleAssignment>> GetActiveRoleAssignmentsAsync(Guid centralId, string[] normalizedEmails);
    Task<Advisor?> GetActiveAdvisorByCentralIdOrEmailsAsync(Guid centralId, string[] normalizedEmails);
    Task<CareerHead?> GetActiveCareerHeadByCentralIdOrEmailsAsync(Guid centralId, string[] normalizedEmails);
    Task<Student?> GetStudentForLoginByCentralIdAsync(Guid centralId);
    Task<List<Student>> GetStudentsForLoginByEmailsAsync(string[] normalizedEmails);
    Task<Student?> AutoRegisterStudentAsync(Guid centralId, string email, string? firstNames, string? paternalLastName, string? maternalLastName);
    Task SaveChangesAsync();
    Task SyncStaffIdentityAsync(string email, Guid centralId, string? firstNames, string? paternalLastName, string? maternalLastName);
    Task<(long Id, string FullName)?> GetActiveAdvisorSummaryByEmailAsync(string normalizedEmail);
    Task<(string FullName, long CareerId)?> GetActiveCareerHeadSummaryByEmailAsync(string normalizedEmail);
    Task<List<UserCareer>> GetActiveUserCareersByEmailAsync(string normalizedEmail);
    Task<List<string>> GetActivePermissionSlugsByRoleIdsAsync(List<long> roleIds);
    Task<List<string>> GetActivePermissionSlugsByRoleCodeAsync(string roleCode);
}
