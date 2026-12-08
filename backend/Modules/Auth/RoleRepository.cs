using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Common;
using TecNM.Residency.Students;

namespace TecNM.Residency.Auth;

public class RoleRepository : IRoleRepository
{
    private readonly AppDbContext _context;

    public RoleRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginUserWriteAsync() =>
        _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable)
            : null;

    public async Task<PaginatedResult<Role>> GetPagedRolesAsync(PaginationQuery query, bool includeInactive = false)
    {
        IQueryable<Role> q = _context.Roles
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                    .ThenInclude(p => p!.Module);

        if (!includeInactive)
            q = q.Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(r => r.Name.ToLower().Contains(term) || r.Code.ToLower().Contains(term));
        }

        q = q.ApplySort(query.SortBy, query.SortDir,
            new[] { "Name", "Code", "CreatedAt" },
            "Name");

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    public async Task<Role?> GetRoleByIdAsync(long id)
    {
        return await _context.Roles
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                    .ThenInclude(p => p!.Module)
            .FirstOrDefaultAsync(r => r.Id == id && r.IsActive);
    }

    public async Task<Role?> GetRoleByCodeAsync(string code)
    {
        return await _context.Roles
            .FirstOrDefaultAsync(r => r.Code.ToLower() == code.ToLower() && r.IsActive);
    }

    public async Task<Role> CreateRoleAsync(Role role, List<long> permissionIds)
    {
        _context.Roles.Add(role);
        await _context.SaveChangesAsync();

        if (permissionIds.Count > 0)
        {
            var validPermissionIds = await _context.Permissions
                .Where(p => permissionIds.Contains(p.Id) && p.IsActive)
                .Select(p => p.Id)
                .ToListAsync();

            foreach (var permId in validPermissionIds)
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
        }

        return await GetRoleByIdAsync(role.Id) ?? role;
    }

    public async Task<Role> UpdateRoleAsync(Role role, List<long> permissionIds)
    {
        _context.Roles.Update(role);

        var existingRolePermissions = await _context.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .ToListAsync();

        var existingByPermId = existingRolePermissions.ToDictionary(rp => rp.PermissionId);
        var validPermissionIds = permissionIds.Count > 0
            ? await _context.Permissions
                .Where(p => permissionIds.Contains(p.Id) && p.IsActive)
                .Select(p => p.Id)
                .ToListAsync()
            : new List<long>();
        var validSet = validPermissionIds.ToHashSet();

        foreach (var existingRp in existingRolePermissions.Where(rp => !validSet.Contains(rp.PermissionId)))
        {
            existingRp.IsActive = false;
            existingRp.DeletedAt = DateTime.UtcNow;
        }

        foreach (var permId in validPermissionIds)
        {
            if (existingByPermId.TryGetValue(permId, out var existingRp))
            {
                existingRp.IsActive = true;
                existingRp.DeletedAt = null;
                existingRp.DeletedBy = null;
            }
            else
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();

        return await GetRoleByIdAsync(role.Id) ?? role;
    }

    public async Task<bool> SoftDeleteRoleAsync(long id, long deletedByUserId)
    {
        var role = await _context.Roles.FindAsync(id);
        if (role == null) return false;

        role.IsActive = false;
        role.DeletedAt = DateTime.UtcNow;
        role.DeletedBy = null;
        role.UpdatedAt = DateTime.UtcNow;
        role.UpdatedBy = null;
        _context.Roles.Update(role);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<Module>> GetModulesWithPermissionsAsync()
    {
        return await _context.Modules
            .Include(m => m.Permissions)
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .ToListAsync();
    }

    public async Task<PaginatedResult<FederatedUserRecord>> GetUsersForManagementPagedAsync(PaginationQuery query, string? roleFilter, string? search, bool includeInactive = false)
    {
        var all = await BuildFederatedRecordsAsync(roleFilter, search, includeInactive);

        var ordered = (query.SortBy ?? "Email").ToLowerInvariant() switch
        {
            "createdat" => string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase)
                ? all.OrderByDescending(u => u.CreatedAt).ToList()
                : all.OrderBy(u => u.CreatedAt).ToList(),
            _ => string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase)
                ? all.OrderByDescending(u => u.Email).ToList()
                : all.OrderBy(u => u.Email).ToList()
        };

        var totalCount = ordered.Count;
        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize < 1 ? 10 : query.PageSize;
        var items = ordered.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

        return PaginatedResult<FederatedUserRecord>.Create(items, totalCount, pageNumber, pageSize);
    }

    public async Task<List<FederatedUserRecord>> GetUsersForManagementListAsync(string? roleFilter, string? search, bool includeInactive = false)
    {
        return await BuildFederatedRecordsAsync(roleFilter, search, includeInactive);
    }

    private async Task<List<FederatedUserRecord>> BuildFederatedRecordsAsync(string? roleFilter, string? search, bool includeInactive)
    {
        var assignments = await _context.UserRoles
            .Include(ur => ur.Role)
            .AsNoTracking()
            .ToListAsync();

        if (!includeInactive)
            assignments = assignments.Where(ur => ur.IsActive).ToList();

        var students = await _context.Students.AsNoTracking().ToListAsync();
        var advisors = await _context.Advisors.AsNoTracking().ToListAsync();
        var careerHeads = await _context.CareerHeads.AsNoTracking().ToListAsync();

        var studentByEmail = students.GroupBy(s => s.Email.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        var advisorByEmail = advisors.GroupBy(a => a.Email.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        var chByEmail = careerHeads.GroupBy(c => c.Email.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());

        var records = assignments
            .GroupBy(ur => ur.Email.ToLowerInvariant())
            .Select(g =>
            {
                var first = g.OrderBy(x => x.Id).First();
                var primaryRoleCode = g.OrderByDescending(x => x.IsAdmin || (x.Role?.Code == "admin")).FirstOrDefault()?.Role?.Code ?? "student";
                return new FederatedUserRecord
                {
                    Id = first.Id,
                    Email = first.Email,
                    Role = MapStringToUserRole(primaryRoleCode) ?? UserRole.Student,
                    IsAdmin = g.Any(x => x.IsAdmin || (x.Role?.Code == "admin")),
                    IsActive = g.Any(x => x.IsActive),
                    IsVisible = true,
                    DisplayOrder = 0,
                    CreatedAt = g.Min(x => x.CreatedAt),
                    UpdatedAt = g.Max(x => x.UpdatedAt),
                    CreatedBy = first.CreatedBy,
                    UpdatedBy = first.UpdatedBy,
                    DeletedBy = first.DeletedBy,
                    DeletedAt = first.DeletedAt,
                    UserRoles = g.ToList()
                };
            })
            .ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            records = records.Where(u =>
            {
                var emailKey = u.Email.ToLowerInvariant();
                if (emailKey.Contains(term)) return true;
                if (studentByEmail.TryGetValue(emailKey, out var st) &&
                    ($"{st.FirstName} {st.LastName} {st.LastName2}".ToLowerInvariant().Contains(term) || st.ControlNumber.ToLowerInvariant().Contains(term)))
                    return true;
                if (advisorByEmail.TryGetValue(emailKey, out var adv) && adv.FullName.ToLowerInvariant().Contains(term))
                    return true;
                if (chByEmail.TryGetValue(emailKey, out var ch) && ch.FullName.ToLowerInvariant().Contains(term))
                    return true;
                return false;
            }).ToList();
        }

        if (roleFilter == "with_role")
            records = records.Where(u => u.UserRoles.Any(ur => ur.IsActive)).ToList();
        else if (roleFilter == "without_role")
            records = records.Where(u => !u.UserRoles.Any(ur => ur.IsActive)).ToList();
        else if (!string.IsNullOrWhiteSpace(roleFilter) && roleFilter != "all")
        {
            var rf = roleFilter.Trim().ToLowerInvariant();
            var enumVal = MapStringToUserRole(rf);
            records = records.Where(u =>
                u.UserRoles.Any(ur => ur.IsActive && ur.Role != null && (ur.Role.Code.ToLower() == rf || ur.Role.Name.ToLower().Contains(rf)))
                || (enumVal.HasValue && u.Role == enumVal.Value)).ToList();
        }

        return records.OrderBy(r => r.Email).ToList();
    }

    public async Task<bool> AssignUserRolesAsync(long userId, List<long> roleIds, long performedByUserId)
    {
        var distinctRoles = (roleIds ?? new List<long>()).Distinct().ToList();
        if (distinctRoles.Count > 1)
            throw new InvalidOperationException("Cada usuario solo puede tener un rol asignado.");

        var anchor = await _context.UserRoles.FindAsync(userId);
        if (anchor == null || !anchor.IsActive) return false;
        var rows = await _context.UserRoles.Include(r => r.Role).Where(r => r.Email.ToLower() == anchor.Email.ToLower()).ToListAsync();
        var isAdmin = rows.Any(r => r.IsActive && r.IsAdmin);
        var roles = await ValidateRolesAsync(roleIds, isAdmin);
        var wasCareerHead = rows.Any(r => r.IsActive && CareerHeadRole.IsCode(r.Role?.Code));
        if (wasCareerHead != roles.Any(r => CareerHeadRole.IsCode(r.Code)))
            throw new RoleAssignmentException("Usa la edición de usuario para cambiar el rol de jefe de carrera.");
        await ReplaceRolesAsync(rows, roles, anchor.Email, anchor.LoginControlUserId, isAdmin);
        return true;
    }

    private async Task<List<Role>> ValidateRolesAsync(List<long> ids, bool isAdmin)
    {
        var roles = await _context.Roles.Where(r => r.IsActive && ids.Contains(r.Id)).ToListAsync();
        if (roles.Count != ids.Distinct().Count())
            throw new RoleAssignmentException("Uno de los roles seleccionados no existe o está inactivo.");
        if (roles.Any(r => CareerHeadRole.IsCode(r.Code)) && (roles.Count != 1 || isAdmin))
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        return roles;
    }

    private async Task ReplaceRolesAsync(List<UserRoleAssignment> rows, List<Role> roles, string email, Guid? centralId, bool isAdmin)
    {
        foreach (var row in rows)
        {
            row.Email = email;
            row.IsAdmin = isAdmin;
            if (row.IsActive && roles.All(r => r.Id != row.RoleId)) _context.UserRoles.Remove(row);
        }
        foreach (var role in roles)
        {
            var row = rows.FirstOrDefault(r => r.RoleId == role.Id);
            if (row == null)
            {
                row = new UserRoleAssignment { Email = email, RoleId = role.Id };
                _context.UserRoles.Add(row);
            }
            row.IsAdmin = isAdmin;
            row.LoginControlUserId ??= centralId;
            row.IsActive = true;
            row.DeletedAt = null;
            row.DeletedBy = null;
        }
        await _context.SaveChangesAsync();
    }

    public async Task<bool> ToggleUserAdminStatusAsync(long userId, bool isAdmin, long updatedByUserId)
    {
        var anchor = await _context.UserRoles.FindAsync(userId);
        if (anchor == null || !anchor.IsActive) return false;

        var lower = anchor.Email.Trim().ToLowerInvariant();
        var rows = await _context.UserRoles.Include(ur => ur.Role).Where(ur => ur.Email.ToLower() == lower).ToListAsync();
        if (isAdmin && rows.Any(r => r.IsActive && CareerHeadRole.IsCode(r.Role?.Code)))
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        foreach (var row in rows)
        {
            row.IsAdmin = isAdmin;
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedBy = null;
        }
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<FederatedUserRecord?> GetUserByIdAsync(long userId)
    {
        var anchor = await _context.UserRoles.AsNoTracking().FirstOrDefaultAsync(ur => ur.Id == userId);
        if (anchor == null) return null;

        var lower = anchor.Email.Trim().ToLowerInvariant();
        var rows = await _context.UserRoles
            .Include(ur => ur.Role)
            .AsNoTracking()
            .Where(ur => ur.Email.ToLower() == lower && ur.IsActive)
            .ToListAsync();

        if (rows.Count == 0) return null;

        var first = rows.OrderBy(x => x.Id).First();
        var primaryCode = rows.OrderByDescending(x => x.IsAdmin || (x.Role?.Code == "admin")).FirstOrDefault()?.Role?.Code ?? "student";

        return new FederatedUserRecord
        {
            Id = first.Id,
            Email = first.Email,
            Role = MapStringToUserRole(primaryCode) ?? UserRole.Student,
            IsAdmin = rows.Any(x => x.IsAdmin || (x.Role?.Code == "admin")),
            IsActive = true,
            CreatedAt = rows.Min(x => x.CreatedAt),
            UpdatedAt = rows.Max(x => x.UpdatedAt),
            UserRoles = rows
        };
    }

    public async Task<FederatedUserRecord> CreateUserAsync(string email, bool isAdmin, List<long> roleIds, long performedByUserId)
    {
        var distinctRoles = (roleIds ?? new List<long>()).Distinct().ToList();
        if (distinctRoles.Count > 1)
            throw new InvalidOperationException("Cada usuario solo puede tener un rol asignado.");

        var cleanEmail = email.Trim().ToLowerInvariant();
        var roles = await ValidateRolesAsync(roleIds, isAdmin);
        var prior = await _context.UserRoles.Where(ur => ur.Email.ToLower() == cleanEmail).ToListAsync();
        if (prior.Any(r => r.IsActive)) throw new RoleAssignmentException("El correo electrónico ya se encuentra registrado.");
        await ReplaceRolesAsync(prior, roles, cleanEmail, null, isAdmin);
        var id = await _context.UserRoles.Where(r => r.Email.ToLower() == cleanEmail && r.IsActive).MinAsync(r => r.Id);
        return (await GetUserByIdAsync(id))!;
    }

    public async Task<FederatedUserRecord> UpdateUserAsync(long userId, string email, bool isAdmin, List<long> roleIds, long performedByUserId)
    {
        var anchor = await _context.UserRoles.FindAsync(userId);
        if (anchor == null || !anchor.IsActive) throw new RoleAssignmentException("Usuario no encontrado o inactivo.");
        var roles = await ValidateRolesAsync(roleIds, isAdmin);
        var oldEmail = anchor.Email.Trim().ToLowerInvariant();
        var cleanEmail = email.Trim().ToLowerInvariant();

        if (oldEmail != cleanEmail)
        {
            var st = await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == oldEmail);
            if (st != null) st.Email = cleanEmail;
            var adv = await _context.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == oldEmail);
            if (adv != null) adv.Email = cleanEmail;
            var ch = await _context.CareerHeads.FirstOrDefaultAsync(c => c.Email.ToLower() == oldEmail);
            if (ch != null) ch.Email = cleanEmail;
            var ucs = await _context.UserCareers.Where(uc => uc.Email.ToLower() == oldEmail).ToListAsync();
            foreach (var uc in ucs) uc.Email = cleanEmail;
        }

        var existing = await _context.UserRoles.Where(ur => ur.Email.ToLower() == oldEmail).ToListAsync();
        await ReplaceRolesAsync(existing, roles, cleanEmail, anchor.LoginControlUserId, isAdmin);
        var id = await _context.UserRoles.Where(r => r.Email.ToLower() == cleanEmail && r.IsActive).MinAsync(r => r.Id);
        return (await GetUserByIdAsync(id))!;
    }

    public async Task<Student?> GetStudentByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == lower && s.IsActive);
    }

    public async Task<Advisor?> GetAdvisorByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == lower && a.IsActive);
    }

    public async Task<CareerHead?> GetCareerHeadByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.CareerHeads.FirstOrDefaultAsync(c => c.Email.ToLower() == lower && c.IsActive);
    }

    public async Task<bool> IsEmailInUseAsync(string email, string? excludeEmail = null)
    {
        var cleanEmail = (email ?? "").Trim().ToLowerInvariant();
        var cleanExclude = excludeEmail?.Trim().ToLowerInvariant();
        if (cleanExclude != null && cleanEmail == cleanExclude) return false;

        return await _context.UserRoles.AnyAsync(ur => ur.Email.ToLower() == cleanEmail && ur.IsActive)
            || await _context.Students.AnyAsync(s => s.Email.ToLower() == cleanEmail && s.IsActive)
            || await _context.Advisors.AnyAsync(a => a.Email.ToLower() == cleanEmail && a.IsActive)
            || await _context.CareerHeads.AnyAsync(c => c.Email.ToLower() == cleanEmail && c.IsActive);
    }

    public async Task<bool> IsControlNumberInUseAsync(string controlNumber, string? excludeEmail = null)
    {
        var cleanControlNum = StringSanitizer.SanitizeControlNumber(controlNumber);
        if (string.IsNullOrEmpty(cleanControlNum)) return false;
        var cleanExclude = excludeEmail?.Trim().ToLowerInvariant();
        return await _context.Students.AnyAsync(s => s.ControlNumber.ToUpper() == cleanControlNum && (cleanExclude == null || s.Email.ToLower() != cleanExclude));
    }

    public async Task EnsureUserRoleAsync(string email, string roleCode, long performedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(lower)) return;

        // 1 usuario = 1 rol: si ya tiene un rol asignado, no se agrega un segundo registro.
        var existing = await _context.UserRoles.FirstOrDefaultAsync(ur => ur.Email.ToLower() == lower);
        if (existing != null) return;

        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Code.ToLower() == roleCode.ToLower() && r.IsActive);
        if (role == null) return;

        var assignments = await _context.UserRoles.Include(r => r.Role).Where(r => r.Email.ToLower() == lower).ToListAsync();
        if (assignments.Any(r => r.IsActive && CareerHeadRole.IsCode(r.Role?.Code)))
        {
            if (role.Code is "advisor" or "asesor" || CareerHeadRole.IsCode(role.Code)) return;
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        }
        if (CareerHeadRole.IsCode(role.Code) && assignments.Any(r => r.IsActive))
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        existing = assignments.FirstOrDefault(r => r.RoleId == role.Id);
        if (existing != null)
        {
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                existing.DeletedBy = null;
                existing.DeletedAt = null;
                await _context.SaveChangesAsync();
            }
            return;
        }
        _context.UserRoles.Add(new UserRoleAssignment
        {
            Email = lower,
            RoleId = role.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = null
        });
        await _context.SaveChangesAsync();
    }

    public async Task<List<UserOptionDto>> GetUserOptionsAsync()
    {
        var advisorEmails = await _context.Advisors.Select(a => a.Email.ToLower()).ToListAsync();
        return await _context.UserRoles
            .Where(ur => ur.IsActive && !advisorEmails.Contains(ur.Email.ToLower()))
            .GroupBy(ur => ur.Email.ToLower())
            .Select(g => new UserOptionDto { Id = g.Min(x => x.Id), Email = g.Key })
            .OrderBy(u => u.Email)
            .ToListAsync();
    }

    public async Task<List<Role>> GetAllRolesForExportAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        IQueryable<Role> q = _context.Roles.AsNoTracking();

        if (!includeInactive)
            q = q.Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(r => r.Name.ToLower().Contains(term) || r.Code.ToLower().Contains(term));
        }

        q = q.ApplySort(sortBy, sortDir,
            new[] { "Name", "Code", "CreatedAt" },
            "Name");

        return await q.Take(1000).ToListAsync();
    }

    public async Task<List<FederatedUserRecord>> GetAllUsersForExportAsync(string? search, string? roleFilter, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        var list = await BuildFederatedRecordsAsync(roleFilter, search, includeInactive);
        return list.Take(1000).ToList();
    }

    public async Task EnsureStudentProfileAsync(string email, string? controlNum, string? firstName, string? lastName, string? lastName2, long? careerId, int? academicPeriodId, long? createdByUserId, long? updatedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existingStudent = await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == lower);
        var namePart = StringSanitizer.SanitizeEmail(email).Split('@')[0];
        var finalControlNum = !string.IsNullOrWhiteSpace(controlNum)
            ? StringSanitizer.SanitizeControlNumber(controlNum)
            : ("26" + Math.Abs(lower.GetHashCode() % 1000000).ToString("D6"));

        if (existingStudent == null)
        {
            _context.Students.Add(new Student
            {
                Email = lower,
                ControlNumber = finalControlNum,
                FirstName = !string.IsNullOrWhiteSpace(firstName) ? StringSanitizer.SanitizeText(firstName) : namePart,
                LastName = !string.IsNullOrWhiteSpace(lastName) ? StringSanitizer.SanitizeText(lastName) : "Alumno",
                LastName2 = string.IsNullOrWhiteSpace(lastName2) ? null : StringSanitizer.SanitizeText(lastName2),
                CareerId = careerId > 0 ? careerId.Value : 1,
                AcademicPeriodId = academicPeriodId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(controlNum)) existingStudent.ControlNumber = StringSanitizer.SanitizeControlNumber(controlNum);
            if (!string.IsNullOrWhiteSpace(firstName)) existingStudent.FirstName = StringSanitizer.SanitizeText(firstName);
            if (!string.IsNullOrWhiteSpace(lastName)) existingStudent.LastName = StringSanitizer.SanitizeText(lastName);
            if (lastName2 != null) existingStudent.LastName2 = string.IsNullOrWhiteSpace(lastName2) ? null : StringSanitizer.SanitizeText(lastName2);
            if (academicPeriodId.HasValue) existingStudent.AcademicPeriodId = academicPeriodId.Value;
            if (careerId > 0) existingStudent.CareerId = careerId.Value;
            existingStudent.UpdatedAt = DateTime.UtcNow;
            existingStudent.UpdatedBy = null;
            _context.Students.Update(existingStudent);
        }
        await _context.SaveChangesAsync();
    }

    public async Task EnsureAdvisorProfileAsync(string email, string? fullName, string? title, long? departmentId, int? advisorType, long? createdByUserId, long? updatedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existingAdvisor = await _context.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == lower);
        var namePart = lower.Split('@')[0];

        long savedAdvisorId = 0;
        long savedDeptId = departmentId > 0 ? departmentId.Value : 1;

        if (existingAdvisor == null)
        {
            var newAdvisor = new Advisor
            {
                Email = lower,
                FullName = !string.IsNullOrWhiteSpace(fullName) ? fullName.Trim() : namePart,
                Title = !string.IsNullOrWhiteSpace(title) ? title.Trim() : "Asesor Académico",
                DepartmentId = savedDeptId,
                AdvisorType = (advisorType.HasValue && advisorType.Value == 2) ? AdvisorType.External : AdvisorType.Internal,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            };
            _context.Advisors.Add(newAdvisor);
            await _context.SaveChangesAsync();
            savedAdvisorId = newAdvisor.Id;
        }
        else
        {
            existingAdvisor.IsActive = true;
            existingAdvisor.DeletedAt = null;
            existingAdvisor.DeletedBy = null;
            if (!string.IsNullOrWhiteSpace(fullName)) existingAdvisor.FullName = fullName.Trim();
            if (!string.IsNullOrWhiteSpace(title)) existingAdvisor.Title = title.Trim();
            if (departmentId > 0) existingAdvisor.DepartmentId = departmentId.Value;
            if (advisorType.HasValue && advisorType.Value > 0) existingAdvisor.AdvisorType = advisorType.Value == 2 ? AdvisorType.External : AdvisorType.Internal;
            existingAdvisor.UpdatedAt = DateTime.UtcNow;
            existingAdvisor.UpdatedBy = null;
            _context.Advisors.Update(existingAdvisor);
            await _context.SaveChangesAsync();
            savedAdvisorId = existingAdvisor.Id;
            savedDeptId = existingAdvisor.DepartmentId;
        }

        var deptLink = await _context.AdvisorDepartments.FirstOrDefaultAsync(ad => ad.AdvisorId == savedAdvisorId && ad.DepartmentId == savedDeptId);
        if (deptLink == null)
        {
            _context.AdvisorDepartments.Add(new AdvisorDepartment
            {
                AdvisorId = savedAdvisorId,
                DepartmentId = savedDeptId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
            await _context.SaveChangesAsync();
        }
    }

    public async Task EnsureCareerHeadProfileAsync(string email, string? fullName, string? title, long careerId, long? createdByUserId, long? updatedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existing = await _context.CareerHeads.FirstOrDefaultAsync(c => c.Email.ToLower() == lower);
        var namePart = lower.Split('@')[0];
        string resolvedFullName;
        string resolvedTitle;
        long resolvedCareerId = careerId > 0 ? careerId : 1;

        if (existing == null)
        {
            resolvedFullName = !string.IsNullOrWhiteSpace(fullName) ? fullName.Trim() : namePart;
            resolvedTitle = !string.IsNullOrWhiteSpace(title) ? title.Trim() : "Jefe de Carrera";

            _context.CareerHeads.Add(new CareerHead
            {
                Email = lower,
                FullName = resolvedFullName,
                Title = resolvedTitle,
                CareerId = resolvedCareerId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
        }
        else
        {
            existing.IsActive = true;
            existing.DeletedAt = null;
            existing.DeletedBy = null;
            if (!string.IsNullOrWhiteSpace(fullName)) existing.FullName = fullName.Trim();
            if (!string.IsNullOrWhiteSpace(title)) existing.Title = title.Trim();
            if (careerId > 0) existing.CareerId = careerId;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = null;
            _context.CareerHeads.Update(existing);

            resolvedFullName = existing.FullName;
            resolvedTitle = existing.Title ?? "Jefe de Carrera";
            resolvedCareerId = existing.CareerId > 0 ? existing.CareerId : 1;
        }
        await _context.SaveChangesAsync();

        await EnsureAdvisorProfileAsync(
            lower,
            resolvedFullName,
            resolvedTitle,
            resolvedCareerId,
            (int)AdvisorType.Internal,
            createdByUserId,
            updatedByUserId);
    }

    public async Task CleanupProfilesForEmailAsync(string email, UserRole role)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        if (role != UserRole.Advisor && role != UserRole.Academic && role != UserRole.CareerHead)
        {
            var advisors = await _context.Advisors.Where(a => a.Email.ToLower() == lower).ToListAsync();
            if (advisors.Any()) _context.Advisors.RemoveRange(advisors);
        }

        if (role != UserRole.Student)
        {
            var students = await _context.Students.Where(s => s.Email.ToLower() == lower).ToListAsync();
            if (students.Any()) _context.Students.RemoveRange(students);
        }

        if (role != UserRole.CareerHead)
        {
            var careerHeads = await _context.CareerHeads.Where(c => c.Email.ToLower() == lower).ToListAsync();
            if (careerHeads.Any()) _context.CareerHeads.RemoveRange(careerHeads);
        }

        if (role != UserRole.Coordinator)
        {
            var userCareers = await _context.UserCareers.Where(uc => uc.Email.ToLower() == lower).ToListAsync();
            if (userCareers.Any()) _context.UserCareers.RemoveRange(userCareers);
        }

        await _context.SaveChangesAsync();
    }

    public async Task<List<long>> GetUserCareerIdsAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.UserCareers
            .AsNoTracking()
            .Where(uc => uc.Email.ToLower() == lower && uc.IsActive)
            .Select(uc => uc.CareerId)
            .ToListAsync();
    }

    public async Task SyncUserCareersAsync(string email, List<long> careerIds, long performedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existing = await _context.UserCareers.Where(uc => uc.Email.ToLower() == lower).ToListAsync();
        if (existing.Any()) _context.UserCareers.RemoveRange(existing);

        var distinct = careerIds.Where(cid => cid > 0).Distinct().ToList();
        foreach (var cid in distinct)
        {
            _context.UserCareers.Add(new UserCareer
            {
                Email = lower,
                CareerId = cid,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
        }

        await _context.SaveChangesAsync();
    }

    private static UserRole? MapStringToUserRole(string str) => (str ?? "").ToLowerInvariant().Replace("_", "") switch
    {
        "student" or "estudiante" => UserRole.Student,
        "advisor" or "asesor" => UserRole.Advisor,
        "academico" or "academic" or "departmenthead" or "jefatura" => UserRole.Academic,
        "vinculacion" => UserRole.Vinculacion,
        "director" => UserRole.Director,
        "admin" or "administrador" or "superadmin" => UserRole.Admin,
        "jefecarrera" or "careerhead" => UserRole.CareerHead,
        "coordinadora" or "coordinador" or "coordinator" => UserRole.Coordinator,
        _ => null
    };
}
