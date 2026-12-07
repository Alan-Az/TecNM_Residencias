using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Documents;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Advisors;

public class AdvisorRepository : IAdvisorRepository
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public AdvisorRepository(AppDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<PaginatedResult<Advisor>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, long? departmentId = null)
    {
        IQueryable<Advisor> q = _context.Advisors.AsNoTracking();

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            q = q.Where(a => a.AdvisorType == AdvisorType.Internal);
        }

        if (departmentId.HasValue && departmentId.Value > 0)
        {
            q = q.Where(a => a.DepartmentId == departmentId.Value);
        }

        if (status == "active")
            q = q.Where(a => a.IsActive);
        else if (status == "inactive")
            q = q.Where(a => !a.IsActive);
        else if (!includeInactive && status != "all")
            q = q.Where(a => a.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(a => a.FullName.ToLower().Contains(term)
                             || (a.Title != null && a.Title.ToLower().Contains(term)));
        }

        q = q.ApplySort(query.SortBy, query.SortDir,
            new[] { "FullName", "Title", "AdvisorType", "CreatedAt", "IsActive", "DepartmentId" },
            "CreatedAt", defaultDescending: true);

        var result = await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
        if (result.Items.Any())
        {
            var advisorIds = result.Items.Select(a => a.Id).ToList();
            var counts = await _context.Students
                .Where(s => s.AdvisorId.HasValue && advisorIds.Contains(s.AdvisorId.Value) && s.IsActive)
                .GroupBy(s => s.AdvisorId!.Value)
                .Select(g => new { AdvisorId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AdvisorId, x => x.Count);

            foreach (var advisor in result.Items)
            {
                advisor.AssignedStudentsCount = counts.TryGetValue(advisor.Id, out var count) ? count : 0;
            }
        }

        return result;
    }

    public async Task<List<Advisor>> GetAllForExportAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false, long? departmentId = null)
    {
        IQueryable<Advisor> q = _context.Advisors.AsNoTracking();

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            q = q.Where(a => a.AdvisorType == AdvisorType.Internal);
        }

        if (departmentId.HasValue && departmentId.Value > 0)
        {
            q = q.Where(a => a.DepartmentId == departmentId.Value);
        }

        if (!includeInactive)
            q = q.Where(a => a.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(a => a.FullName.ToLower().Contains(term)
                             || (a.Title != null && a.Title.ToLower().Contains(term)));
        }

        q = q.ApplySort(sortBy, sortDir,
            new[] { "FullName", "Title", "AdvisorType", "CreatedAt" },
            "CreatedAt", defaultDescending: true);

        return await q.Take(1000).ToListAsync();
    }

    public async Task<List<Advisor>> GetOptionsAsync()
    {
        IQueryable<Advisor> q = _context.Advisors.AsNoTracking();

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            q = q.Where(a => a.AdvisorType == AdvisorType.Internal);
        }

        var advisors = await q.OrderBy(a => a.FullName).ToListAsync();
        if (advisors.Count > 0)
        {
            var advisorIds = advisors.Select(a => a.Id).ToList();
            var counts = await _context.Students
                .Where(s => s.AdvisorId.HasValue && advisorIds.Contains(s.AdvisorId.Value) && s.IsActive)
                .GroupBy(s => s.AdvisorId!.Value)
                .Select(g => new { AdvisorId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AdvisorId, x => x.Count);

            foreach (var advisor in advisors)
            {
                advisor.AssignedStudentsCount = counts.TryGetValue(advisor.Id, out var count) ? count : 0;
            }
        }

        return advisors;
    }

    public async Task<Advisor?> GetByIdAsync(long id)
    {
        var advisor = await _context.Advisors
            .FirstOrDefaultAsync(a => a.Id == id);

        if (advisor != null && _currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            if (advisor.AdvisorType != AdvisorType.Internal) return null;
        }

        if (advisor != null)
        {
            advisor.AssignedStudentsCount = await _context.Students
                .CountAsync(s => s.AdvisorId == advisor.Id && s.IsActive);
        }

        return advisor;
    }

    public async Task<Advisor?> GetByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var advisor = await _context.Advisors
            .FirstOrDefaultAsync(a => a.Email.ToLower() == lower);

        if (advisor != null && _currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            if (advisor.AdvisorType != AdvisorType.Internal) return null;
        }

        if (advisor != null)
        {
            advisor.AssignedStudentsCount = await _context.Students
                .CountAsync(s => s.AdvisorId == advisor.Id && s.IsActive);
        }

        return advisor;
    }

    public async Task<Advisor> AddAsync(Advisor advisor)
    {
        _context.Advisors.Add(advisor);
        await _context.SaveChangesAsync();
        return advisor;
    }

    public async Task UpdateAsync(Advisor advisor)
    {
        _context.Advisors.Update(advisor);
        await _context.SaveChangesAsync();
    }

    public async Task EnsureAdvisorDepartmentAsync(long advisorId, long departmentId, long? createdBy)
    {
        var deptLink = await _context.AdvisorDepartments
            .FirstOrDefaultAsync(ad => ad.AdvisorId == advisorId && ad.DepartmentId == departmentId);

        if (deptLink == null)
        {
            _context.AdvisorDepartments.Add(new AdvisorDepartment
            {
                AdvisorId = advisorId,
                DepartmentId = departmentId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = createdBy.HasValue && createdBy.Value > 0 ? createdBy.Value.ToString() : null
            });
            await _context.SaveChangesAsync();
        }
    }

    public async Task<bool> HasValidAcceptanceDocumentAsync(long projectId, bool isAccreditation)
    {
        if (isAccreditation)
        {
            return await _context.Documents.AnyAsync(d =>
                d.ProjectId == projectId &&
                d.IsActive &&
                d.DocumentType == DocumentType.ConstanciaAcreditacion);
        }

        return await _context.Documents.AnyAsync(d =>
            d.ProjectId == projectId &&
            d.IsActive &&
            (d.DocumentType == DocumentType.CartaAceptacion || d.DocumentType == DocumentType.CartaAprobacion));
    }

    public async Task<List<Student>> GetAssignedStudentsAsync(long advisorId)
    {
        IQueryable<Student> query = _context.Students
            .Where(s => s.AdvisorId == advisorId && s.IsActive);

        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
        {
            query = query.Where(s => s.CareerId == _currentUser.CareerId.Value);
        }
        else if (_currentUser.Role == UserRole.Coordinator)
        {
            query = query.Where(s => _currentUser.CareerIds.Contains(s.CareerId));
        }

        return await query.ToListAsync();
    }

    public async Task<List<Project>> GetActiveProjectsByStudentIdsAsync(List<long> studentIds)
    {
        if (studentIds.Count == 0)
        {
            return new List<Project>();
        }

        return await _context.Projects
            .Include(p => p.Company)
            .Where(p => studentIds.Contains(p.StudentId) && p.IsActive)
            .ToListAsync();
    }

    public async Task<Dictionary<long, int>> GetAdvisorySessionCountsByProjectIdsAsync(long advisorId, List<long> projectIds)
    {
        if (projectIds.Count == 0)
        {
            return new Dictionary<long, int>();
        }

        return await _context.AdvisorySessions
            .Where(a => a.AdvisorId == advisorId && projectIds.Contains(a.ProjectId))
            .GroupBy(a => a.ProjectId)
            .Select(g => new { ProjectId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ProjectId, x => x.Count);
    }
}
