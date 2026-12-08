using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Common;
using TecNM.Residency.Notifications;
using TecNM.Residency.Projects;

namespace TecNM.Residency.Documents;

public class DocumentRepository : IDocumentRepository
{
    private readonly AppDbContext _context;

    public DocumentRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Document?> GetByIdAsync(long id)
    {
        return await _context.Set<Document>()
            .FirstOrDefaultAsync(d => d.Id == id && d.DocumentType != DocumentType.Anteproyecto && d.DocumentType != DocumentType.CartaPresentacion);
    }

    public async Task<List<Document>> GetActiveByProjectIdAsync(long projectId)
    {
        return await _context.Set<Document>()
            .Where(d => d.ProjectId == projectId && d.IsActive)
            .OrderByDescending(d => d.Id)
            .ToListAsync();
    }

    public async Task<PaginatedResult<Document>> GetPagedByProjectIdAsync(long projectId, PaginationQuery query, bool includeInactive = false)
    {
        IQueryable<Document> q = _context.Set<Document>()
            .Where(d => d.ProjectId == projectId && d.DocumentType != DocumentType.Anteproyecto && d.DocumentType != DocumentType.CartaPresentacion);

        if (!includeInactive)
            q = q.Where(d => d.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(d => d.FileName.ToLower().Contains(term) || d.DocumentType.ToLower().Contains(term));
        }

        q = q.ApplySort(query.SortBy, query.SortDir,
            new[] { "FileName", "DocumentType", "UploadedAt", "FileSize", "Status", "CreatedAt" },
            "UploadedAt", defaultDescending: true);

        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    public async Task AddAsync(Document document)
    {
        await _context.Set<Document>().AddAsync(document);
    }

    public async Task UpdateAsync(Document document)
    {
        _context.Set<Document>().Update(document);
        await Task.CompletedTask;
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }

    public async Task<List<Document>> GetActiveByProjectAndTypeAsync(long projectId, string normalizedType)
    {
        return await _context.Documents
            .Where(d => d.ProjectId == projectId && d.DocumentType.ToLower() == normalizedType && d.IsActive)
            .ToListAsync();
    }

    public async Task AddNotificationAsync(Notification notification)
    {
        await _context.Notifications.AddAsync(notification);
        await _context.SaveChangesAsync();
    }

    public async Task<int> CountActiveAdvisorySessionsAsync(long projectId)
    {
        return await _context.AdvisorySessions
            .CountAsync(s => s.ProjectId == projectId && s.IsActive);
    }

    public async Task<Advisor?> GetActiveAdvisorByEmailAsync(string email)
    {
        var lower = (email ?? string.Empty).ToLower();
        return await _context.Advisors
            .FirstOrDefaultAsync(a => a.Email.ToLower() == lower && a.IsActive);
    }

    public async Task<List<long>> GetAcceptedProjectIdsAsync()
    {
        return await _context.Documents
            .Where(d => d.IsActive && (d.DocumentType == DocumentType.CartaAceptacion || d.DocumentType == DocumentType.CartaAprobacion))
            .Select(d => d.ProjectId)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<Project>> GetPendingAcceptanceProjectsAsync(long? careerId, long? advisorId, List<long> acceptedProjectIds)
    {
        var query = _context.Projects
            .Include(p => p.Student)
                .ThenInclude(s => s!.Advisor)
            .Include(p => p.Advisor)
            .Include(p => p.Company)
            .Where(p => p.IsActive && p.Student != null && p.Student.IsActive)
            .Where(p => p.ProjectType != "acreditacion_innovatec" && p.ProjectType != "acreditacion_hackatec")
            .Where(p => p.Status != ProjectStatus.Cancelled && p.Status != ProjectStatus.Draft);

        if (advisorId.HasValue)
        {
            query = query.Where(p => p.AdvisorId == advisorId.Value || p.Student!.AdvisorId == advisorId.Value);
        }

        if (careerId.HasValue && careerId.Value > 0)
        {
            query = query.Where(p => p.Student!.CareerId == careerId.Value);
        }

        return await query
            .Where(p => !acceptedProjectIds.Contains(p.Id))
            .OrderByDescending(p => p.CreatedAt)
            .Take(50)
            .ToListAsync();
    }

    public async Task<Dictionary<long, string>> GetCareersMapAsync()
    {
        return await _context.Careers.ToDictionaryAsync(c => c.Id, c => c.Name);
    }

    public async Task<List<Project>> GetProjectsForMatrixAsync(string? search, long? careerId, long? advisorId)
    {
        var q = _context.Projects
            .Include(p => p.Student)
                .ThenInclude(s => s!.Advisor)
            .Include(p => p.Advisor)
            .Include(p => p.Company)
            .Where(p => p.IsActive && p.Student != null && p.Student.IsActive)
            .Where(p => p.Status != ProjectStatus.Cancelled);

        if (advisorId.HasValue && advisorId.Value > 0)
        {
            q = q.Where(p => p.AdvisorId == advisorId.Value || (p.Student != null && p.Student.AdvisorId == advisorId.Value));
        }

        if (careerId.HasValue && careerId.Value > 0)
        {
            q = q.Where(p => p.Student!.CareerId == careerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(p =>
                p.Title.ToLower().Contains(term) ||
                p.Student!.FirstName.ToLower().Contains(term) ||
                p.Student!.LastName.ToLower().Contains(term) ||
                (p.Student.LastName2 != null && p.Student.LastName2.ToLower().Contains(term)) ||
                p.Student.ControlNumber.ToLower().Contains(term) ||
                (p.Advisor != null && p.Advisor.FullName.ToLower().Contains(term)) ||
                (p.Student.Advisor != null && p.Student.Advisor.FullName.ToLower().Contains(term)));
        }

        return await q.OrderByDescending(p => p.CreatedAt).ToListAsync();
    }

    public async Task<List<Document>> GetActiveDocumentsByProjectIdsForMatrixAsync(List<long> projectIds)
    {
        if (projectIds.Count == 0)
        {
            return new List<Document>();
        }

        return await _context.Documents
            .Where(d => d.IsActive && projectIds.Contains(d.ProjectId))
            .Where(d => d.DocumentType != DocumentType.Anteproyecto && d.DocumentType != DocumentType.CartaPresentacion)
            .ToListAsync();
    }

    public async Task<Project?> GetActiveProjectWithDetailsAsync(long projectId)
    {
        return await _context.Projects
            .Include(p => p.Student)
            .Include(p => p.Advisor)
            .Include(p => p.Company)
            .FirstOrDefaultAsync(p => p.Id == projectId && p.IsActive);
    }

    public async Task<string?> GetCareerNameByIdAsync(long careerId)
    {
        return await _context.Careers
            .Where(c => c.Id == careerId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync();
    }
}
