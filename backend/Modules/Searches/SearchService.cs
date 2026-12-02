using System.Data;
using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Searches.Dtos;

namespace TecNM.Residency.Searches;

public class SearchService : ISearchService
{
    private readonly AppDbContext _context;
    private readonly SearchRegistry _registry;
    private readonly ICurrentUserService _currentUser;
    private readonly IAdvisorRepository _advisorRepository;

    private static bool _viewsCreated = false;
    private static readonly SemaphoreSlim _viewLock = new SemaphoreSlim(1, 1);

    public SearchService(
        AppDbContext context,
        SearchRegistry registry,
        ICurrentUserService currentUser,
        IAdvisorRepository advisorRepository)
    {
        _context = context;
        _registry = registry;
        _currentUser = currentUser;
        _advisorRepository = advisorRepository;
    }

    public List<SearchSourceMetadataDto> GetAvailableSources()
    {
        var all = _registry.GetAllMetadata();
        if (_currentUser.IsInRole(UserRole.Student) &&
            !_currentUser.IsInRole(UserRole.Admin) &&
            !_currentUser.IsInRole(UserRole.Director) &&
            !_currentUser.IsInRole(UserRole.Academic) &&
            !_currentUser.IsInRole(UserRole.Vinculacion) &&
            !_currentUser.IsInRole(UserRole.DepartmentHead))
        {
            return all.Where(s => s.Key.Equals("COMPANIES", StringComparison.OrdinalIgnoreCase) ||
                                  s.Key.Equals("OFFICIAL_TEMPLATES", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (_currentUser.IsInRole(UserRole.Advisor) &&
            !_currentUser.IsInRole(UserRole.Admin) &&
            !_currentUser.IsInRole(UserRole.Director) &&
            !_currentUser.IsInRole(UserRole.Academic) &&
            !_currentUser.IsInRole(UserRole.Vinculacion) &&
            !_currentUser.IsInRole(UserRole.DepartmentHead))
        {
            return all.Where(s => s.Key.Equals("PROJECTS", StringComparison.OrdinalIgnoreCase) ||
                                  s.Key.Equals("DOCUMENTS", StringComparison.OrdinalIgnoreCase) ||
                                  s.Key.Equals("COMPANIES", StringComparison.OrdinalIgnoreCase) ||
                                  s.Key.Equals("OFFICIAL_TEMPLATES", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return all;
    }

    public async Task<PagedSearchResponseDto> SearchPagedAsync(PagedSearchRequestDto request, CancellationToken cancellationToken = default)
    {
        await EnsureViewsExistAsync(cancellationToken);

        var sourceConfig = _registry.GetSource(request.SourceKey);
        if (sourceConfig == null)
        {
            throw new ArgumentException($"La fuente de búsqueda '{request.SourceKey}' no existe o no está registrada.");
        }

        // Whitelist validation for SearchColumn (supports "*" / "_all" / empty for multi-column table search)
        var searchableColumns = sourceConfig.Columns.Where(c => c.IsSearchable).ToList();
        if (searchableColumns.Count == 0)
        {
            searchableColumns.Add(sourceConfig.Columns.First());
        }
        var searchAllColumns = string.IsNullOrWhiteSpace(request.SearchColumn)
            || request.SearchColumn == "*"
            || request.SearchColumn.Equals("_all", StringComparison.OrdinalIgnoreCase);
        var searchCol = searchAllColumns
            ? null
            : (searchableColumns.FirstOrDefault(c => c.Name.Equals(request.SearchColumn, StringComparison.OrdinalIgnoreCase)) ?? searchableColumns.First());

        // Whitelist validation for SortColumn
        var sortCol = sourceConfig.Columns.FirstOrDefault(c => c.Name.Equals(request.SortColumn, StringComparison.OrdinalIgnoreCase))?.Name ?? sourceConfig.KeyColumn;
        var sortDir = request.SortDirection.Equals("DESC", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";

        // Pagination clamping
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        // Pattern matching parameter
        string matchPattern = request.MatchOption switch
        {
            "StartsWith" => $"{request.SearchText}%",
            "EndsWith" => $"%{request.SearchText}",
            "Exact" => request.SearchText,
            _ => $"%{request.SearchText}%"
        };

        var operatorClause = request.MatchOption == "Exact" ? "=" : "ILIKE";
        var hasSearchText = !string.IsNullOrWhiteSpace(request.SearchText);

        var statusCondition = request.StatusFilter?.ToLower() switch
        {
            "inactive" => "\"is_active\" = FALSE",
            "all" => null,
            _ => "\"is_active\" = TRUE"
        };

        var whereConditions = new List<string>();
        if (!string.IsNullOrEmpty(statusCondition))
        {
            whereConditions.Add(statusCondition);
        }
        if (hasSearchText)
        {
            if (searchAllColumns)
            {
                var orParts = searchableColumns.Select(c => $"\"{c.Name}\"::text {operatorClause} @searchPattern");
                whereConditions.Add("(" + string.Join(" OR ", orParts) + ")");
            }
            else
            {
                whereConditions.Add($"\"{searchCol!.Name}\"::text {operatorClause} @searchPattern");
            }
        }

        // Seguridad RBAC: Si el usuario es Estudiante, limitar búsquedas a catálogo público de empresas y formatos oficiales.
        if (_currentUser.IsInRole(UserRole.Student) &&
            !_currentUser.IsInRole(UserRole.Admin) &&
            !_currentUser.IsInRole(UserRole.Director) &&
            !_currentUser.IsInRole(UserRole.Academic) &&
            !_currentUser.IsInRole(UserRole.Vinculacion) &&
            !_currentUser.IsInRole(UserRole.DepartmentHead))
        {
            if (!request.SourceKey.Equals("COMPANIES", StringComparison.OrdinalIgnoreCase) &&
                !request.SourceKey.Equals("OFFICIAL_TEMPLATES", StringComparison.OrdinalIgnoreCase))
            {
                return new PagedSearchResponseDto
                {
                    Source = new SearchSourceMetadataDto { Key = request.SourceKey },
                    Pagination = PaginatedResult<Dictionary<string, object?>>.Create(new List<Dictionary<string, object?>>(), 0, request.PageNumber, request.PageSize),
                    Rows = new()
                };
            }
        }

        // Seguridad RBAC: Si el usuario es Asesor, limitar estrictamente sus búsquedas a sus anteproyectos/documentos asignados, empresas o formatos.
        if (_currentUser.IsInRole(UserRole.Advisor) &&
            !_currentUser.IsInRole(UserRole.Admin) &&
            !_currentUser.IsInRole(UserRole.Director) &&
            !_currentUser.IsInRole(UserRole.Academic) &&
            !_currentUser.IsInRole(UserRole.Vinculacion) &&
            !_currentUser.IsInRole(UserRole.DepartmentHead))
        {
            var advisorProfile = await _advisorRepository.GetByEmailAsync(_currentUser.Email ?? string.Empty);
            if (advisorProfile == null)
            {
                return new PagedSearchResponseDto
                {
                    Source = new SearchSourceMetadataDto { Key = request.SourceKey },
                    Pagination = PaginatedResult<Dictionary<string, object?>>.Create(new List<Dictionary<string, object?>>(), 0, request.PageNumber, request.PageSize),
                    Rows = new()
                };
            }

            if (request.SourceKey.Equals("PROJECTS", StringComparison.OrdinalIgnoreCase) ||
                request.SourceKey.Equals("DOCUMENTS", StringComparison.OrdinalIgnoreCase))
            {
                whereConditions.Add($"\"advisor_id\"::text = '{advisorProfile.Id}'");
            }
            else if (!request.SourceKey.Equals("COMPANIES", StringComparison.OrdinalIgnoreCase) &&
                     !request.SourceKey.Equals("OFFICIAL_TEMPLATES", StringComparison.OrdinalIgnoreCase))
            {
                return new PagedSearchResponseDto
                {
                    Source = new SearchSourceMetadataDto { Key = request.SourceKey },
                    Pagination = PaginatedResult<Dictionary<string, object?>>.Create(new List<Dictionary<string, object?>>(), 0, request.PageNumber, request.PageSize),
                    Rows = new()
                };
            }
        }

        // Seguridad RBAC: Si el usuario es Jefe de Carrera, aislar búsquedas de Alumnos, Asesores y Proyectos a su carrera/departamento.
        if (_currentUser.IsInRole(UserRole.CareerHead) && _currentUser.CareerId.HasValue)
        {
            if (request.SourceKey.Equals("STUDENTS", StringComparison.OrdinalIgnoreCase))
            {
                whereConditions.Add($"\"career_id\"::text = '{_currentUser.CareerId.Value}'");
            }
            else if (request.SourceKey.Equals("ADVISORS", StringComparison.OrdinalIgnoreCase))
            {
                whereConditions.Add("(\"advisor_type\"::text = '1' OR \"advisor_type\"::text = 'internal' OR \"advisor_type\"::text = 'Internal')");
            }
            else if (request.SourceKey.Equals("PROJECTS", StringComparison.OrdinalIgnoreCase))
            {
                whereConditions.Add($"\"career_id\"::text = '{_currentUser.CareerId.Value}'");
            }
        }
        else if (_currentUser.IsInRole(UserRole.Coordinator))
        {
            var careerIds = _currentUser.CareerIds;
            var careerIdsListStr = careerIds.Count > 0 ? string.Join(",", careerIds) : "0";
            if (request.SourceKey.Equals("STUDENTS", StringComparison.OrdinalIgnoreCase))
            {
                whereConditions.Add($"\"career_id\" IN ({careerIdsListStr})");
            }
            else if (request.SourceKey.Equals("PROJECTS", StringComparison.OrdinalIgnoreCase))
            {
                whereConditions.Add($"\"career_id\" IN ({careerIdsListStr})");
            }
        }

        var whereClause = whereConditions.Count > 0 ? "WHERE " + string.Join(" AND ", whereConditions) : "";

        var countSql = $"SELECT COUNT(*) FROM \"{sourceConfig.ViewName}\" {whereClause};";
        var querySql = $@"
            SELECT * FROM ""{sourceConfig.ViewName}""
            {whereClause}
            ORDER BY ""{sortCol}"" {sortDir}
            OFFSET @offset LIMIT @limit;";

        var connection = _context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        int totalRows = 0;
        var rows = new List<Dictionary<string, object?>>();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = countSql;
            if (hasSearchText)
            {
                var param = command.CreateParameter();
                param.ParameterName = "@searchPattern";
                param.Value = matchPattern;
                command.Parameters.Add(param);
            }

            var result = await command.ExecuteScalarAsync(cancellationToken);
            totalRows = Convert.ToInt32(result);
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = querySql;
            if (hasSearchText)
            {
                var param = command.CreateParameter();
                param.ParameterName = "@searchPattern";
                param.Value = matchPattern;
                command.Parameters.Add(param);
            }

            var offsetParam = command.CreateParameter();
            offsetParam.ParameterName = "@offset";
            offsetParam.Value = (pageNumber - 1) * pageSize;
            command.Parameters.Add(offsetParam);

            var limitParam = command.CreateParameter();
            limitParam.ParameterName = "@limit";
            limitParam.Value = pageSize;
            command.Parameters.Add(limitParam);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var colName = reader.GetName(i);
                    var value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    row[colName] = value;
                }
                rows.Add(row);
            }
        }

        var sourceMetadata = new SearchSourceMetadataDto
        {
            Key = sourceConfig.Key,
            DisplayName = sourceConfig.DisplayName,
            KeyColumn = sourceConfig.KeyColumn,
            Columns = sourceConfig.Columns
        };

        var pagination = PaginatedResult<Dictionary<string, object?>>.Create(rows, totalRows, pageNumber, pageSize);

        return new PagedSearchResponseDto
        {
            Source = sourceMetadata,
            Pagination = pagination,
            Rows = rows
        };
    }

    private async Task EnsureViewsExistAsync(CancellationToken cancellationToken)
    {
        if (_viewsCreated) return;

        await _viewLock.WaitAsync(cancellationToken);
        try
        {
            if (_viewsCreated) return;

            var viewStatements = new string[]
            {
                "DROP VIEW IF EXISTS vw_search_students CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_students AS
                SELECT 
                    s.id AS id,
                    s.id AS user_id,
                    s.control_number AS control_number,
                    CONCAT(s.first_name, ' ', s.last_name_1, COALESCE(' ' || s.last_name_2, '')) AS full_name,
                    s.email AS email,
                    s.career_id AS career_id,
                    s.is_active AS is_active
                FROM students s;",

                "DROP VIEW IF EXISTS vw_search_users CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_users AS
                SELECT
                    MIN(ur.id) AS id,
                    MIN(ur.id) AS user_id,
                    COALESCE(MAX(s.control_number), MAX(a.employee_code), MAX(ch.employee_code), '') AS control_number,
                    COALESCE(
                        NULLIF(MAX(CONCAT(s.first_name, ' ', s.last_name_1, COALESCE(' ' || s.last_name_2, ''))), ''),
                        NULLIF(MAX(a.full_name), ''),
                        NULLIF(MAX(ch.full_name), ''),
                        ur.email
                    ) AS full_name,
                    ur.email AS email,
                    STRING_AGG(DISTINCT r.code, ',') AS role,
                    COALESCE(MAX(c.name), '') AS career_name,
                    BOOL_OR(ur.is_active) AS is_active
                FROM user_roles ur
                JOIN roles r ON ur.role_id = r.id
                LEFT JOIN students s ON LOWER(s.email) = LOWER(ur.email)
                LEFT JOIN advisors a ON LOWER(a.email) = LOWER(ur.email)
                LEFT JOIN career_heads ch ON LOWER(ch.email) = LOWER(ur.email)
                LEFT JOIN careers c ON c.id = COALESCE(s.career_id, ch.career_id, a.department_id)
                GROUP BY ur.email;",

                "DROP VIEW IF EXISTS vw_search_advisors CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_advisors AS
                SELECT 
                    a.id AS id,
                    a.full_name AS full_name,
                    COALESCE(a.title, '') AS title,
                    COALESCE(a.employee_code, '') AS employee_code,
                    a.advisor_type::text AS advisor_type,
                    a.department_id AS department_id,
                    a.email AS email,
                    (SELECT COUNT(*)::int FROM students s WHERE s.advisor_id = a.id AND s.is_active = true) AS assigned_students_count,
                    a.is_active AS is_active
                FROM advisors a;",

                "DROP VIEW IF EXISTS vw_search_projects CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_projects AS
                SELECT 
                    p.id AS id,
                    p.title AS title,
                    COALESCE(p.project_type, '') AS project_type,
                    p.status::text AS status,
                    CONCAT(s.first_name, ' ', s.last_name_1) AS student_name,
                    COALESCE(a.full_name, 'Sin Asignar') AS advisor_name,
                    COALESCE(c.name, 'Sin Empresa') AS company_name,
                    COALESCE(p.advisor_id, s.advisor_id) AS advisor_id,
                    s.career_id AS career_id,
                    p.is_active AS is_active
                FROM projects p
                LEFT JOIN students s ON p.student_id = s.id
                LEFT JOIN advisors a ON COALESCE(p.advisor_id, s.advisor_id) = a.id
                LEFT JOIN companies c ON p.company_id = c.id
                WHERE p.status::text <> 'draft';",

                "DROP VIEW IF EXISTS vw_search_companies CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_companies AS
                SELECT 
                    c.id AS id,
                    c.name AS name,
                    COALESCE(c.rfc, '') AS rfc,
                    COALESCE(c.sector, '') AS sector,
                    COALESCE(c.contact_name, '') AS contact_name,
                    COALESCE(c.contact_email, '') AS contact_email,
                    c.is_active AS is_active
                FROM companies c;",

                "DROP VIEW IF EXISTS vw_search_careers CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_careers AS
                SELECT
                    c.id AS id,
                    c.code AS code,
                    COALESCE(c.acronym, '') AS acronym,
                    c.name AS name,
                    c.is_active AS is_active
                FROM careers c;",

                "DROP VIEW IF EXISTS vw_search_roles CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_roles AS
                SELECT
                    r.id AS id,
                    r.code AS code,
                    r.name AS name,
                    COALESCE(r.description, '') AS description,
                    r.is_active AS is_active
                FROM roles r;",

                "DROP VIEW IF EXISTS vw_search_official_templates CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_official_templates AS
                SELECT
                    t.id AS id,
                    t.code AS code,
                    t.name AS name,
                    COALESCE(t.category, '') AS category,
                    COALESCE(t.description, '') AS description,
                    t.is_active AS is_active
                FROM official_templates t;",

                "DROP VIEW IF EXISTS vw_search_documents CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_documents AS
                SELECT
                    d.id AS id,
                    d.file_name AS file_name,
                    d.document_type::text AS document_type,
                    d.status::text AS status,
                    CONCAT(s.first_name, ' ', s.last_name_1) AS student_name,
                    COALESCE(s.control_number, '') AS control_number,
                    COALESCE(p.advisor_id, s.advisor_id) AS advisor_id,
                    s.career_id AS career_id,
                    d.is_active AS is_active
                FROM documents d
                LEFT JOIN projects p ON d.project_id = p.id
                LEFT JOIN students s ON p.student_id = s.id;",

                "DROP VIEW IF EXISTS vw_search_notifications CASCADE;",
                @"CREATE OR REPLACE VIEW vw_search_notifications AS
                SELECT
                    n.id AS id,
                    n.title AS title,
                    COALESCE(n.description, '') AS description,
                    COALESCE(n.target_roles, '') AS target_roles,
                    n.type::text AS type,
                    n.career_id AS career_id,
                    n.is_active AS is_active
                FROM notifications n;"
            };

            foreach (var stmt in viewStatements)
            {
                await _context.Database.ExecuteSqlRawAsync(stmt, cancellationToken);
            }

            _viewsCreated = true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SearchService Warning] Error creando vistas de búsqueda: {ex.Message}");
        }
        finally
        {
            _viewLock.Release();
        }
    }
}
