using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Common;
using TecNM.Residency.Students;

namespace TecNM.Residency.Auth;

public class AuthRepository : IAuthRepository
{
    private readonly AppDbContext _context;

    public AuthRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds)
    {
        var ids = (userIds ?? new List<long>()).Where(id => id > 0).Distinct().ToList();
        var result = new Dictionary<long, string>();

        if (ids.Count == 0) return result;

        var advisorNames = await _context.Advisors
            .Where(a => ids.Contains(a.Id) && a.IsActive)
            .Select(a => new { a.Id, a.FullName })
            .ToDictionaryAsync(a => a.Id, a => a.FullName);

        var studentNames = await _context.Students
            .Where(s => ids.Contains(s.Id) && s.IsActive)
            .Select(s => new { s.Id, Name = (s.FirstName + " " + s.LastName).Trim() })
            .ToDictionaryAsync(s => s.Id, s => s.Name);

        var roleEmails = await _context.UserRoles
            .Where(ur => ids.Contains(ur.Id))
            .Select(ur => new { ur.Id, ur.Email })
            .ToDictionaryAsync(ur => ur.Id, ur => ur.Email);

        foreach (var id in ids)
        {
            if (advisorNames.TryGetValue(id, out var advisorName))
                result[id] = advisorName;
            else if (studentNames.TryGetValue(id, out var studentName))
                result[id] = studentName;
            else if (roleEmails.TryGetValue(id, out var email))
                result[id] = email;
        }

        return result;
    }

    public async Task<List<UserRoleAssignment>> GetActiveRoleAssignmentsAsync(Guid centralId)
    {
        return await _context.UserRoles
            .Include(ur => ur.Role)
            .Where(ur => ur.IsActive && ur.Role != null && ur.Role.IsActive &&
                         ur.LoginControlUserId == centralId)
            .ToListAsync();
    }

    public async Task<Advisor?> GetActiveAdvisorByCentralIdAsync(Guid centralId)
    {
        return await _context.Advisors
            .FirstOrDefaultAsync(a => a.IsActive && a.LoginControlUserId == centralId);
    }

    public async Task<CareerHead?> GetActiveCareerHeadByCentralIdAsync(Guid centralId)
    {
        return await _context.CareerHeads
            .FirstOrDefaultAsync(ch => ch.IsActive && ch.LoginControlUserId == centralId);
    }

    public async Task<Student?> GetStudentForLoginByCentralIdAsync(Guid centralId)
    {
        return await _context.Students
            .Include(s => s.Blocks)
            .Include(s => s.RequirementStatuses)
                .ThenInclude(rs => rs.Requirement)
            .SingleOrDefaultAsync(s => s.LoginControlUserId == centralId);
    }

    public async Task<Student?> AutoRegisterStudentAsync(Guid centralId, string email, string? firstNames, string? paternalLastName, string? maternalLastName)
    {
        var careerId = await _context.Careers.OrderBy(c => c.Id).Select(c => c.Id).FirstOrDefaultAsync();
        if (careerId == 0)
            return null;

        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _context.Students.AnyAsync(s => s.Email.ToLower() == normalizedEmail)
            || await _context.UserRoles.AnyAsync(ur => ur.Email.ToLower() == normalizedEmail && ur.LoginControlUserId != centralId)
            || await _context.Advisors.AnyAsync(a => a.Email.ToLower() == normalizedEmail)
            || await _context.CareerHeads.AnyAsync(ch => ch.Email.ToLower() == normalizedEmail))
            return null;
        var localPart = normalizedEmail.Split('@')[0];
        var cleanLocal = new string(localPart.Where(char.IsLetterOrDigit).ToArray());
        var controlNumber = string.IsNullOrWhiteSpace(cleanLocal)
            ? $"LC{centralId:N}"[..16]
            : cleanLocal.Length > 20 ? cleanLocal[..20] : cleanLocal;

        if (await _context.Students.AnyAsync(s => s.ControlNumber == controlNumber))
            controlNumber = $"LC{centralId:N}"[..16];

        var requirements = await _context.EligibilityRequirements.ToListAsync();
        var now = DateTime.UtcNow;

        var student = new Student
        {
            Email = normalizedEmail,
            LoginControlUserId = centralId,
            ControlNumber = controlNumber,
            FirstName = string.IsNullOrWhiteSpace(firstNames) ? localPart : firstNames.Trim(),
            LastName = string.IsNullOrWhiteSpace(paternalLastName) ? "Pendiente" : paternalLastName.Trim(),
            LastName2 = string.IsNullOrWhiteSpace(maternalLastName) ? null : maternalLastName.Trim(),
            CareerId = careerId,
            IsActive = true,
            IsVisible = true,
            RequirementStatuses = requirements.Select(r => new StudentRequirementStatus
            {
                RequirementId = r.Id,
                IsMet = true,
                Source = "external_api",
                VerifiedAt = now,
                VerifiedByEmail = normalizedEmail
            }).ToList()
        };

        _context.Students.Add(student);
        await _context.SaveChangesAsync();
        return await GetStudentForLoginByCentralIdAsync(centralId);
    }

    public Task SaveChangesAsync()
    {
        return _context.SaveChangesAsync();
    }

    public async Task SyncStaffIdentityAsync(Guid centralId, string? firstNames, string? paternalLastName, string? maternalLastName)
    {
        var composedName = $"{firstNames} {paternalLastName} {maternalLastName}".Trim();

        var student = await _context.Students.FirstOrDefaultAsync(s => s.LoginControlUserId == centralId && s.IsActive);
        if (student != null)
        {
            student.IsActive = false;
            student.IsVisible = false;
            student.DeletedAt = DateTime.UtcNow;
            student.UpdatedAt = DateTime.UtcNow;
            student.UpdatedBy = "role_change";
            student.DeletedBy = "role_change";
        }

        var advisor = await _context.Advisors.FirstOrDefaultAsync(a => a.LoginControlUserId == centralId);
        if (advisor != null)
        {
            if (!string.IsNullOrWhiteSpace(composedName) && string.IsNullOrWhiteSpace(advisor.FullName))
                advisor.FullName = composedName;
        }

        var ch = await _context.CareerHeads.FirstOrDefaultAsync(c => c.LoginControlUserId == centralId);
        if (ch != null)
        {
            if (!string.IsNullOrWhiteSpace(composedName) && string.IsNullOrWhiteSpace(ch.FullName))
                ch.FullName = composedName;
        }

        await _context.SaveChangesAsync();
    }

    public async Task<(long Id, string FullName)?> GetActiveAdvisorSummaryByCentralIdAsync(Guid centralId)
    {
        var adv = await _context.Advisors.AsNoTracking()
            .Where(a => a.LoginControlUserId == centralId && a.IsActive)
            .Select(a => new { a.Id, a.FullName })
            .FirstOrDefaultAsync();

        return adv == null ? null : (adv.Id, adv.FullName);
    }

    public async Task<(string FullName, long CareerId)?> GetActiveCareerHeadSummaryByCentralIdAsync(Guid centralId)
    {
        var ch = await _context.CareerHeads.AsNoTracking()
            .Where(c => c.LoginControlUserId == centralId && c.IsActive)
            .Select(c => new { c.FullName, c.CareerId })
            .FirstOrDefaultAsync();

        return ch == null ? null : (ch.FullName, ch.CareerId);
    }

    public async Task<List<UserCareer>> GetActiveUserCareersByCentralIdAsync(Guid centralId)
    {
        return await _context.UserCareers
            .AsNoTracking()
            .Include(uc => uc.Career)
            .Where(uc => uc.LoginControlUserId == centralId && uc.IsActive)
            .ToListAsync();
    }

    public async Task<List<string>> GetActivePermissionSlugsByRoleIdsAsync(List<long> roleIds)
    {
        return await _context.RolePermissions
            .Where(rp => roleIds.Contains(rp.RoleId) && rp.IsActive && rp.Permission!.IsActive && rp.Permission!.Module!.IsActive)
            .Select(rp => rp.Permission!.Slug)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<string>> GetActivePermissionSlugsByRoleCodeAsync(string roleCode)
    {
        return await _context.RolePermissions
            .Where(rp => rp.Role != null && rp.Role.Code == roleCode && rp.Role.IsActive && rp.IsActive && rp.Permission!.IsActive && rp.Permission!.Module!.IsActive)
            .Select(rp => rp.Permission!.Slug)
            .Distinct()
            .ToListAsync();
    }
}
