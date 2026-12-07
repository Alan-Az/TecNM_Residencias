using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Common;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Notifications;

public class NotificationRepository : INotificationRepository
{
    private readonly AppDbContext _context;

    public NotificationRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Notification> CreateAsync(Notification notification)
    {
        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();
        return notification;
    }

    public async Task<Notification?> GetByIdAsync(long id)
    {
        return await _context.Notifications
            .Include(n => n.Career)
            .Include(n => n.Reads)
            .FirstOrDefaultAsync(n => n.Id == id && n.IsActive);
    }

    public async Task<PaginatedResult<Notification>> GetHistoryAsync(NotificationHistoryQuery query)
    {
        IQueryable<Notification> q = _context.Notifications
            .AsNoTracking()
            .Include(n => n.Career)
            .Include(n => n.Reads)
            .Where(n => n.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(n => n.Title.ToLower().Contains(term) || n.Description.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var r = query.Role.Trim().ToLowerInvariant();
            q = q.Where(n => n.TargetRoles == "all" || n.TargetRoles.ToLower().Contains(r));
        }

        if (query.CareerId.HasValue && query.CareerId.Value > 0)
        {
            q = q.Where(n => n.CareerId == query.CareerId.Value || n.CareerId == null);
        }

        if (query.ActiveOnly.HasValue && query.ActiveOnly.Value)
        {
            var now = DateTime.UtcNow;
            q = q.Where(n => n.ExpiresAt >= now);
        }

        q = q.OrderByDescending(n => n.CreatedAt);

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    public async Task<List<Notification>> GetPendingForUserAsync(string userEmail, string role, long? careerId, string? residencyModality)
    {
        var now = DateTime.UtcNow;
        var normalizedRole = (role ?? string.Empty).Trim().ToLowerInvariant();
        var cleanEmail = (userEmail ?? string.Empty).Trim().ToLowerInvariant();

        var readNotificationIds = await _context.UserNotificationReads
            .Where(r => r.UserEmail.ToLower() == cleanEmail)
            .Select(r => r.NotificationId)
            .ToListAsync();

        var query = _context.Notifications
            .AsNoTracking()
            .Include(n => n.Career)
            .Where(n => n.IsActive && n.ExpiresAt >= now);

        if (readNotificationIds.Count > 0)
        {
            query = query.Where(n => !readNotificationIds.Contains(n.Id));
        }

        var candidates = await query.ToListAsync();

        return candidates.Where(n =>
        {
            if (!string.IsNullOrWhiteSpace(n.TargetEmail))
            {
                return string.Equals(n.TargetEmail.Trim(), cleanEmail, StringComparison.OrdinalIgnoreCase);
            }

            var targetRoles = n.TargetRoles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                           .Select(r => r.ToLowerInvariant());
            bool matchesRole = targetRoles.Contains("all") || targetRoles.Contains(normalizedRole);
            if (!matchesRole) return false;

            if (n.CareerId.HasValue && n.CareerId.Value > 0)
            {
                bool isGlobalRole = normalizedRole is "director" or "admin";
                if (!isGlobalRole && (!careerId.HasValue || careerId.Value != n.CareerId.Value))
                    return false;
            }

            if (!string.IsNullOrWhiteSpace(n.ResidencyModality))
            {
                var targetMod = n.ResidencyModality.Trim().ToLowerInvariant();
                bool isStudentAccreditation = !string.IsNullOrWhiteSpace(residencyModality) &&
                    (residencyModality.Contains("innovatec", StringComparison.OrdinalIgnoreCase) ||
                     residencyModality.Contains("hackatec", StringComparison.OrdinalIgnoreCase) ||
                     residencyModality.StartsWith("acreditacion", StringComparison.OrdinalIgnoreCase));

                if (targetMod is "acreditacion" or "innovatec" or "hackatec")
                {
                    if (!isStudentAccreditation) return false;
                }
                else if (targetMod is "regular")
                {
                    if (isStudentAccreditation) return false;
                }
                else if (!string.IsNullOrWhiteSpace(residencyModality) && !residencyModality.Contains(targetMod, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }).OrderByDescending(n => n.CreatedAt).ToList();
    }

    public async Task<bool> MarkAsReadAsync(long notificationId, string userEmail)
    {
        var cleanEmail = (userEmail ?? string.Empty).Trim().ToLowerInvariant();
        var alreadyRead = await _context.UserNotificationReads
            .AnyAsync(r => r.NotificationId == notificationId && r.UserEmail.ToLower() == cleanEmail);

        if (alreadyRead) return true;

        _context.UserNotificationReads.Add(new UserNotificationRead
        {
            NotificationId = notificationId,
            UserEmail = cleanEmail,
            ReadAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> HasUserReadAsync(long notificationId, string userEmail)
    {
        var cleanEmail = (userEmail ?? string.Empty).Trim().ToLowerInvariant();
        return await _context.UserNotificationReads
            .AnyAsync(r => r.NotificationId == notificationId && r.UserEmail.ToLower() == cleanEmail);
    }

    public async Task<bool> DeleteAsync(long id, long deletedBy)
    {
        var item = await _context.Notifications.FirstOrDefaultAsync(n => n.Id == id);
        if (item == null) return false;

        item.IsActive = false;
        item.DeletedAt = DateTime.UtcNow;
        item.DeletedBy = deletedBy > 0 ? deletedBy.ToString() : null;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<NotificationUserOptionDto>> SearchUsersAsync(string? search, string? role)
    {
        var results = new List<NotificationUserOptionDto>();
        var term = (search ?? string.Empty).Trim().ToLowerInvariant();
        var roleFilter = (role ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrEmpty(roleFilter) || roleFilter == "student")
        {
            var stQuery = _context.Students.AsNoTracking().Where(s => s.IsActive);
            if (!string.IsNullOrEmpty(term))
            {
                stQuery = stQuery.Where(s =>
                    s.Email.ToLower().Contains(term) ||
                    s.ControlNumber.ToLower().Contains(term) ||
                    (s.FirstName + " " + s.LastName + " " + (s.LastName2 ?? "")).ToLower().Contains(term));
            }
            var students = await stQuery.Take(15).Select(s => new NotificationUserOptionDto
            {
                Id = s.Id,
                FullName = $"{s.FirstName} {s.LastName} {s.LastName2}".Trim(),
                Email = s.Email,
                Role = "Student",
                ControlNumber = s.ControlNumber
            }).ToListAsync();
            results.AddRange(students);
        }

        if (string.IsNullOrEmpty(roleFilter) || roleFilter == "advisor")
        {
            var advQuery = _context.Advisors.AsNoTracking().Where(a => a.IsActive);
            if (!string.IsNullOrEmpty(term))
            {
                advQuery = advQuery.Where(a => a.Email.ToLower().Contains(term) || a.FullName.ToLower().Contains(term));
            }
            var advisors = await advQuery.Take(15).Select(a => new NotificationUserOptionDto
            {
                Id = a.Id,
                FullName = a.FullName,
                Email = a.Email,
                Role = "Advisor"
            }).ToListAsync();
            results.AddRange(advisors);
        }

        if (string.IsNullOrEmpty(roleFilter) || (roleFilter != "student" && roleFilter != "advisor"))
        {
            var roleQuery = _context.UserRoles.Include(ur => ur.Role).AsNoTracking().Where(ur => ur.IsActive && ur.Role != null);
            if (!string.IsNullOrEmpty(term))
            {
                roleQuery = roleQuery.Where(ur => ur.Email.ToLower().Contains(term));
            }
            if (!string.IsNullOrEmpty(roleFilter))
            {
                roleQuery = roleQuery.Where(ur => ur.Role!.Code.ToLower() == roleFilter);
            }
            var staff = await roleQuery.Take(15).Select(ur => new NotificationUserOptionDto
            {
                Id = ur.Id,
                FullName = ur.Email,
                Email = ur.Email,
                Role = ur.Role!.Name
            }).ToListAsync();
            foreach (var st in staff)
            {
                if (!results.Any(r => r.Email.Equals(st.Email, StringComparison.OrdinalIgnoreCase)))
                    results.Add(st);
            }
        }

        return results.OrderBy(r => r.FullName).Take(30).ToList();
    }

    public async Task<string?> ResolveUserEmailByIdAsync(long targetUserId)
    {
        return await _context.Students.Where(s => s.Id == targetUserId).Select(s => s.Email).FirstOrDefaultAsync()
            ?? await _context.Advisors.Where(a => a.Id == targetUserId).Select(a => a.Email).FirstOrDefaultAsync()
            ?? await _context.UserRoles.Where(ur => ur.Id == targetUserId).Select(ur => ur.Email).FirstOrDefaultAsync();
    }

    public async Task<Student?> GetActiveStudentByEmailAsync(string normalizedEmail)
    {
        return await _context.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Email.ToLower() == normalizedEmail && s.IsActive);
    }

    public async Task<Project?> GetActiveProjectByStudentIdAsync(long studentId)
    {
        return await _context.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.IsActive);
    }

    public async Task<bool> HasActiveDocumentAsync(long projectId, params string[] documentTypes)
    {
        return await _context.Documents
            .AnyAsync(d => d.ProjectId == projectId && d.IsActive && documentTypes.Contains(d.DocumentType));
    }

    public async Task<HashSet<string>> GetBroadcastRecipientEmailsAsync(List<string> targetRoles, long? careerId, string? residencyModality)
    {
        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool includeAll = targetRoles.Contains("all");
        bool includeStudents = includeAll || targetRoles.Contains("student");
        bool includeAdvisors = includeAll || targetRoles.Contains("advisor");
        bool includeAcademic = includeAll || targetRoles.Contains("academic") || targetRoles.Contains("jefecarrera") || targetRoles.Contains("coordinadora") || targetRoles.Contains("vinculacion");
        bool includeDirector = includeAll || targetRoles.Contains("director") || targetRoles.Contains("admin");

        if (includeStudents)
        {
            var studentQuery = _context.Students
                .AsNoTracking()
                .Where(s => s.IsActive && !string.IsNullOrWhiteSpace(s.Email));

            if (careerId.HasValue && careerId.Value > 0)
            {
                studentQuery = studentQuery.Where(s => s.CareerId == careerId.Value);
            }

            if (!string.IsNullOrWhiteSpace(residencyModality) && residencyModality.Trim().ToLowerInvariant() != "all")
            {
                var mod = residencyModality.Trim().ToLowerInvariant();
                if (mod is "acreditacion" or "innovatec" or "hackatec")
                {
                    studentQuery = studentQuery.Where(s => _context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.ProjectType != null &&
                        (p.ProjectType.ToLower().Contains("innovatec") || p.ProjectType.ToLower().Contains("hackatec") || p.ProjectType.ToLower().StartsWith("acreditacion"))));
                }
                else if (mod is "regular")
                {
                    studentQuery = studentQuery.Where(s => !_context.Projects.Any(p => p.StudentId == s.Id && p.IsActive && p.ProjectType != null &&
                        (p.ProjectType.ToLower().Contains("innovatec") || p.ProjectType.ToLower().Contains("hackatec") || p.ProjectType.ToLower().StartsWith("acreditacion"))));
                }
            }

            var studentEmails = await studentQuery.Select(s => s.Email).ToListAsync();
            foreach (var em in studentEmails)
            {
                if (!string.IsNullOrWhiteSpace(em)) emails.Add(em.Trim());
            }
        }

        if (includeAdvisors)
        {
            var advisorQuery = _context.Advisors
                .AsNoTracking()
                .Where(a => a.IsActive && !string.IsNullOrWhiteSpace(a.Email));

            if (careerId.HasValue && careerId.Value > 0)
            {
                advisorQuery = advisorQuery.Where(a => a.DepartmentId == careerId.Value ||
                    _context.UserCareers.Any(uc => uc.Email.ToLower() == a.Email.ToLower() && uc.CareerId == careerId.Value));
            }

            var advisorEmails = await advisorQuery.Select(a => a.Email).ToListAsync();
            foreach (var em in advisorEmails)
            {
                if (!string.IsNullOrWhiteSpace(em)) emails.Add(em.Trim());
            }
        }

        if (includeAcademic)
        {
            var academicRoleCodes = new[] { "academic", "academico", "jefecarrera", "careerhead", "coordinadora", "coordinator", "vinculacion" };
            var academicQuery = _context.UserRoles
                .Include(ur => ur.Role)
                .AsNoTracking()
                .Where(ur => ur.IsActive && ur.Role != null && academicRoleCodes.Contains(ur.Role.Code.ToLower()));

            if (careerId.HasValue && careerId.Value > 0)
            {
                academicQuery = academicQuery.Where(ur =>
                    _context.CareerHeads.Any(ch => ch.Email.ToLower() == ur.Email.ToLower() && ch.CareerId == careerId.Value) ||
                    _context.UserCareers.Any(uc => uc.Email.ToLower() == ur.Email.ToLower() && uc.CareerId == careerId.Value));
            }

            var academicEmails = await academicQuery.Select(ur => ur.Email).Distinct().ToListAsync();
            foreach (var em in academicEmails)
            {
                if (!string.IsNullOrWhiteSpace(em)) emails.Add(em.Trim());
            }
        }

        if (includeDirector)
        {
            var directorEmails = await _context.UserRoles
                .Include(ur => ur.Role)
                .AsNoTracking()
                .Where(ur => ur.IsActive && ur.Role != null && (ur.Role.Code.ToLower() == "director" || ur.Role.Code.ToLower() == "admin" || ur.IsAdmin))
                .Select(ur => ur.Email)
                .Distinct()
                .ToListAsync();

            foreach (var em in directorEmails)
            {
                if (!string.IsNullOrWhiteSpace(em)) emails.Add(em.Trim());
            }
        }

        return emails;
    }
}
