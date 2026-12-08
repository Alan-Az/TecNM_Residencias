using TecNM.Residency.Searches.Dtos;

namespace TecNM.Residency.Searches;

public class SearchSourceConfig
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ViewName { get; set; } = string.Empty;
    public string KeyColumn { get; set; } = "id";
    public List<SearchColumnMetadataDto> Columns { get; set; } = new();
}

public class SearchRegistry
{
    private readonly Dictionary<string, SearchSourceConfig> _sources = new(StringComparer.OrdinalIgnoreCase);

    public SearchRegistry()
    {
        RegisterDefaultSources();
    }

    public void RegisterSource(SearchSourceConfig config)
    {
        _sources[config.Key] = config;
    }

    public SearchSourceConfig? GetSource(string key)
    {
        _sources.TryGetValue(key, out var source);
        return source;
    }

    public List<SearchSourceMetadataDto> GetAllMetadata()
    {
        return _sources.Values.Select(s => new SearchSourceMetadataDto
        {
            Key = s.Key,
            DisplayName = s.DisplayName,
            KeyColumn = s.KeyColumn,
            Columns = s.Columns
        }).ToList();
    }

    private void RegisterDefaultSources()
    {
        // 0. USERS
        RegisterSource(new SearchSourceConfig
        {
            Key = "USERS",
            DisplayName = "Usuarios",
            ViewName = "vw_search_users",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "user_id", DisplayName = "User ID", Type = "Integer", IsSearchable = false, IsDefaultVisible = false },
                new() { Name = "control_number", DisplayName = "No. Control", Type = "Text", IsSearchable = true },
                new() { Name = "full_name", DisplayName = "Nombre Completo", Type = "Text", IsSearchable = true },
                new() { Name = "email", DisplayName = "Correo Electrónico", Type = "Text", IsSearchable = true },
                new() { Name = "role", DisplayName = "Rol", Type = "Text", IsSearchable = true },
                new() { Name = "career_name", DisplayName = "Carrera", Type = "Text", IsSearchable = true }
            }
        });

        // 1. STUDENTS
        RegisterSource(new SearchSourceConfig
        {
            Key = "STUDENTS",
            DisplayName = "Alumnos",
            ViewName = "vw_search_students",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "user_id", DisplayName = "User ID", Type = "Integer", IsSearchable = false, IsDefaultVisible = false },
                new() { Name = "control_number", DisplayName = "No. Control", Type = "Text", IsSearchable = true },
                new() { Name = "full_name", DisplayName = "Nombre Completo", Type = "Text", IsSearchable = true },
                new() { Name = "email", DisplayName = "Correo Electrónico", Type = "Text", IsSearchable = true }
            }
        });

        // 2. ADVISORS
        RegisterSource(new SearchSourceConfig
        {
            Key = "ADVISORS",
            DisplayName = "Asesores / Docentes",
            ViewName = "vw_search_advisors",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "full_name", DisplayName = "Nombre Asesor", Type = "Text", IsSearchable = true },
                new() { Name = "title", DisplayName = "Título", Type = "Text", IsSearchable = true },
                new() { Name = "advisor_type", DisplayName = "Tipo Asesor", Type = "Text", IsSearchable = true },
                new() { Name = "email", DisplayName = "Correo", Type = "Text", IsSearchable = true },
                new() { Name = "assigned_students_count", DisplayName = "Alumnos Asignados", Type = "Integer", IsSearchable = true }
            }
        });

        // 3. PROJECTS
        RegisterSource(new SearchSourceConfig
        {
            Key = "PROJECTS",
            DisplayName = "Proyectos de Residencia",
            ViewName = "vw_search_projects",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "title", DisplayName = "Título de Proyecto", Type = "Text", IsSearchable = true },
                new() { Name = "project_type", DisplayName = "Tipo", Type = "Text", IsSearchable = true },
                new() { Name = "status", DisplayName = "Estado", Type = "Text", IsSearchable = true },
                new() { Name = "student_name", DisplayName = "Alumno", Type = "Text", IsSearchable = true },
                new() { Name = "advisor_name", DisplayName = "Asesor", Type = "Text", IsSearchable = true }
            }
        });

        // 4. COMPANIES
        RegisterSource(new SearchSourceConfig
        {
            Key = "COMPANIES",
            DisplayName = "Empresas y Convenios",
            ViewName = "vw_search_companies",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "name", DisplayName = "Razón Social / Nombre", Type = "Text", IsSearchable = true },
                new() { Name = "rfc", DisplayName = "RFC", Type = "Text", IsSearchable = true },
                new() { Name = "sector", DisplayName = "Sector", Type = "Text", IsSearchable = true },
                new() { Name = "contact_name", DisplayName = "Contacto", Type = "Text", IsSearchable = true },
                new() { Name = "contact_email", DisplayName = "Correo Contacto", Type = "Text", IsSearchable = true }
            }
        });

        // 5. CAREERS
        RegisterSource(new SearchSourceConfig
        {
            Key = "CAREERS",
            DisplayName = "Carreras",
            ViewName = "vw_search_careers",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "code", DisplayName = "Clave", Type = "Text", IsSearchable = true },
                new() { Name = "acronym", DisplayName = "Acrónimo", Type = "Text", IsSearchable = true },
                new() { Name = "name", DisplayName = "Nombre", Type = "Text", IsSearchable = true }
            }
        });

        // 6. ROLES
        RegisterSource(new SearchSourceConfig
        {
            Key = "ROLES",
            DisplayName = "Roles y Permisos",
            ViewName = "vw_search_roles",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "code", DisplayName = "Código", Type = "Text", IsSearchable = true },
                new() { Name = "name", DisplayName = "Nombre", Type = "Text", IsSearchable = true },
                new() { Name = "description", DisplayName = "Descripción", Type = "Text", IsSearchable = true }
            }
        });

        // 7. OFFICIAL_TEMPLATES
        RegisterSource(new SearchSourceConfig
        {
            Key = "OFFICIAL_TEMPLATES",
            DisplayName = "Formatos Oficiales",
            ViewName = "vw_search_official_templates",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "code", DisplayName = "Código", Type = "Text", IsSearchable = true },
                new() { Name = "name", DisplayName = "Nombre", Type = "Text", IsSearchable = true },
                new() { Name = "category", DisplayName = "Categoría", Type = "Text", IsSearchable = true },
                new() { Name = "description", DisplayName = "Descripción", Type = "Text", IsSearchable = true }
            }
        });

        // 8. DOCUMENTS
        RegisterSource(new SearchSourceConfig
        {
            Key = "DOCUMENTS",
            DisplayName = "Documentos Digitales",
            ViewName = "vw_search_documents",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "file_name", DisplayName = "Archivo", Type = "Text", IsSearchable = true },
                new() { Name = "document_type", DisplayName = "Tipo", Type = "Text", IsSearchable = true },
                new() { Name = "status", DisplayName = "Estatus", Type = "Text", IsSearchable = true },
                new() { Name = "student_name", DisplayName = "Estudiante", Type = "Text", IsSearchable = true },
                new() { Name = "control_number", DisplayName = "No. Control", Type = "Text", IsSearchable = true }
            }
        });

        // 9. NOTIFICATIONS
        RegisterSource(new SearchSourceConfig
        {
            Key = "NOTIFICATIONS",
            DisplayName = "Avisos y Notificaciones",
            ViewName = "vw_search_notifications",
            KeyColumn = "id",
            Columns = new List<SearchColumnMetadataDto>
            {
                new() { Name = "id", DisplayName = "ID", Type = "Integer", IsSearchable = false },
                new() { Name = "title", DisplayName = "Título", Type = "Text", IsSearchable = true },
                new() { Name = "description", DisplayName = "Descripción", Type = "Text", IsSearchable = true },
                new() { Name = "target_roles", DisplayName = "Roles", Type = "Text", IsSearchable = true },
                new() { Name = "type", DisplayName = "Tipo", Type = "Text", IsSearchable = true }
            }
        });
    }
}
