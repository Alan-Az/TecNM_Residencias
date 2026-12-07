using TecNM.Residency.Advisors;
using TecNM.Residency.Common;
using TecNM.Residency.Students;

namespace TecNM.Residency.Auth;

public interface IRoleRepository
{
    Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginUserWriteAsync();
    Task<PaginatedResult<Role>> GetPagedRolesAsync(PaginationQuery query, bool includeInactive = false);
    Task<Role?> GetRoleByIdAsync(long id);
    Task<Role?> GetRoleByCodeAsync(string code);
    Task<Role> CreateRoleAsync(Role role, List<long> permissionIds);
    Task<Role> UpdateRoleAsync(Role role, List<long> permissionIds);
    Task<bool> SoftDeleteRoleAsync(long id, long deletedByUserId);
    Task<List<Module>> GetModulesWithPermissionsAsync();
    Task<PaginatedResult<FederatedUserRecord>> GetUsersForManagementPagedAsync(PaginationQuery query, string? roleFilter, string? search, bool includeInactive = false);
    Task<List<FederatedUserRecord>> GetUsersForManagementListAsync(string? roleFilter, string? search, bool includeInactive = false);
    Task<bool> AssignUserRolesAsync(long userId, List<long> roleIds, long performedByUserId);
    Task<bool> ToggleUserAdminStatusAsync(long userId, bool isAdmin, long updatedByUserId);
    Task<FederatedUserRecord?> GetUserByIdAsync(long userId);
    Task<FederatedUserRecord> CreateUserAsync(string email, bool isAdmin, List<long> roleIds, long performedByUserId);
    Task<FederatedUserRecord> UpdateUserAsync(long userId, string email, bool isAdmin, List<long> roleIds, long performedByUserId);
    Task<Student?> GetStudentByEmailAsync(string email);
    Task<Advisor?> GetAdvisorByEmailAsync(string email);
    Task<CareerHead?> GetCareerHeadByEmailAsync(string email);
    Task<bool> IsEmailInUseAsync(string email, string? excludeEmail = null);
    Task<bool> IsControlNumberInUseAsync(string controlNumber, string? excludeEmail = null);
    Task EnsureUserRoleAsync(string email, string roleCode, long performedByUserId);
    Task<List<UserOptionDto>> GetUserOptionsAsync();
    Task<List<Role>> GetAllRolesForExportAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false);
    Task<List<FederatedUserRecord>> GetAllUsersForExportAsync(string? search, string? roleFilter, string? sortBy, string? sortDir, bool includeInactive = false);
    Task EnsureStudentProfileAsync(string email, string? controlNum, string? firstName, string? lastName, string? lastName2, long? careerId, int? academicPeriodId, long? createdByUserId, long? updatedByUserId);
    Task EnsureAdvisorProfileAsync(string email, string? fullName, string? title, long? departmentId, int? advisorType, long? createdByUserId, long? updatedByUserId);
    Task EnsureCareerHeadProfileAsync(string email, string? fullName, string? title, long careerId, long? createdByUserId, long? updatedByUserId);
    Task CleanupProfilesForEmailAsync(string email, UserRole role);
    Task<List<long>> GetUserCareerIdsAsync(string email);
    Task SyncUserCareersAsync(string email, List<long> careerIds, long performedByUserId);
}
