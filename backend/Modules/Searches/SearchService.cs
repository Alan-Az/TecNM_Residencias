using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Searches.Dtos;

namespace TecNM.Residency.Searches;

public class SearchService(
    AppDbContext context,
    SearchRegistry registry,
    ICurrentUserService currentUser,
    IAdvisorRepository advisorRepository) : ISearchService
{
    private bool HasStaffAccess => currentUser.IsInRole(UserRole.Admin)
        || currentUser.IsInRole(UserRole.Director) || currentUser.IsInRole(UserRole.Academic)
        || currentUser.IsInRole(UserRole.Vinculacion) || currentUser.IsInRole(UserRole.DepartmentHead);

    private bool CanSearch(string key)
    {
        if (HasStaffAccess) return true;
        if (currentUser.IsInRole(UserRole.Student)) return key is "COMPANIES" or "OFFICIAL_TEMPLATES";
        if (currentUser.IsInRole(UserRole.Advisor)) return key is "COMPANIES" or "OFFICIAL_TEMPLATES" or "PROJECTS" or "DOCUMENTS";
        return true;
    }

    public List<SearchSourceMetadataDto> GetAvailableSources() =>
        registry.GetAllMetadata().Where(source => CanSearch(source.Key)).ToList();

    public async Task<PagedSearchResponseDto> SearchPagedAsync(PagedSearchRequestDto request, CancellationToken cancellationToken = default)
    {
        var source = registry.GetSource(request.SourceKey)
            ?? throw new UnknownSearchSourceException(request.SourceKey);
        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize, 1, 50);
        PagedSearchResponseDto Empty() => new()
        {
            Source = new SearchSourceMetadataDto { Key = request.SourceKey },
            Pagination = PaginatedResult<Dictionary<string, object?>>.Create([], 0, page, size),
            Rows = []
        };

        if (!CanSearch(source.Key)) return Empty();
        var query = context.Set<Dictionary<string, object?>>(source.ViewName).AsNoTracking();
        if (!HasStaffAccess && currentUser.IsInRole(UserRole.Advisor))
        {
            var advisor = await advisorRepository.GetByEmailAsync(currentUser.Email ?? string.Empty);
            if (advisor is null) return Empty();
            if (source.Key is "PROJECTS" or "DOCUMENTS")
                query = query.Where(row => EF.Property<long?>(row, "advisor_id") == advisor.Id);
        }

        if (currentUser.IsInRole(UserRole.CareerHead))
        {
            if (source.Key is "STUDENTS" or "PROJECTS")
            {
                if (currentUser.CareerId is not long careerId) return Empty();
                query = query.Where(row => EF.Property<long?>(row, "career_id") == careerId);
            }
            if (source.Key == "ADVISORS")
                query = query.Where(row => new[] { "1", "internal", "Internal" }.Contains(EF.Property<string>(row, "advisor_type")));
        }
        else if (currentUser.IsInRole(UserRole.Coordinator) && source.Key is ("STUDENTS" or "PROJECTS"))
        {
            var careers = currentUser.CareerIds.ToArray();
            if (careers.Length == 0) return Empty();
            query = query.Where(row => EF.Property<long?>(row, "career_id").HasValue
                && careers.Contains(EF.Property<long?>(row, "career_id")!.Value));
        }

        if (!string.Equals(request.StatusFilter, "all", StringComparison.OrdinalIgnoreCase))
        {
            var active = !string.Equals(request.StatusFilter, "inactive", StringComparison.OrdinalIgnoreCase);
            query = query.Where(row => EF.Property<bool>(row, "is_active") == active);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchText))
            query = query.Where(MatchColumns(source, request));

        var count = await query.CountAsync(cancellationToken);
        var sort = source.Columns.FirstOrDefault(c => c.Name.Equals(request.SortColumn, StringComparison.OrdinalIgnoreCase))?.Name ?? source.KeyColumn;
        var ordered = string.Equals(request.SortDirection, "DESC", StringComparison.OrdinalIgnoreCase)
            ? query.OrderByDescending(row => EF.Property<object>(row, sort))
            : query.OrderBy(row => EF.Property<object>(row, sort));
        var offset = ((long)page - 1) * size;
        var rows = offset >= count ? new List<Dictionary<string, object?>>()
            : await ordered.ThenBy(row => EF.Property<long>(row, "id")).Skip((int)offset).Take(size).ToListAsync(cancellationToken);
        return new PagedSearchResponseDto
        {
            Source = new SearchSourceMetadataDto { Key = source.Key, DisplayName = source.DisplayName, KeyColumn = source.KeyColumn, Columns = source.Columns },
            Pagination = PaginatedResult<Dictionary<string, object?>>.Create(rows, count, page, size),
            Rows = rows
        };
    }

    private static Expression<Func<Dictionary<string, object?>, bool>> MatchColumns(SearchSourceConfig source, PagedSearchRequestDto request)
    {
        var columns = source.Columns.Where(column => column.IsSearchable).ToList();
        if (!string.IsNullOrWhiteSpace(request.SearchColumn) && request.SearchColumn != "*"
            && !request.SearchColumn.Equals("_all", StringComparison.OrdinalIgnoreCase))
            columns = [columns.FirstOrDefault(c => c.Name.Equals(request.SearchColumn, StringComparison.OrdinalIgnoreCase)) ?? columns.First()];

        var pattern = request.MatchOption switch
        {
            "StartsWith" => $"{request.SearchText}%",
            "EndsWith" => $"%{request.SearchText}",
            "Exact" => request.SearchText,
            _ => $"%{request.SearchText}%"
        };
        var row = Expression.Parameter(typeof(Dictionary<string, object?>), "row");
        Expression<Func<string, bool>> matches = request.MatchOption == "Exact"
            ? value => value == pattern
            : value => EF.Functions.ILike(value, pattern);
        Expression predicate = Expression.Constant(false);
        foreach (var column in columns)
        {
            var name = column.Name;
            Expression<Func<Dictionary<string, object?>, string>> value = column.Type == "Integer"
                ? item => EF.Property<int>(item, name).ToString()
                : item => EF.Property<string>(item, name);
            predicate = Expression.OrElse(predicate, Expression.Invoke(matches, Expression.Invoke(value, row)));
        }
        return Expression.Lambda<Func<Dictionary<string, object?>, bool>>(predicate, row);
    }
}

internal sealed class UnknownSearchSourceException(string key)
    : ArgumentException($"La fuente de búsqueda '{key}' no existe o no está registrada.");
