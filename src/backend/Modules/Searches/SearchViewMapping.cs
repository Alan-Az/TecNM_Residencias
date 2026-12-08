using Microsoft.EntityFrameworkCore;

namespace TecNM.Residency.Searches;

internal static class SearchViewMapping
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        var registry = new SearchRegistry();
        foreach (var metadata in registry.GetAllMetadata())
        {
            var source = registry.GetSource(metadata.Key)!;
            var view = modelBuilder.SharedTypeEntity<Dictionary<string, object?>>(source.ViewName);
            view.HasNoKey().ToView(source.ViewName);
            view.IndexerProperty<bool>("is_active");
            foreach (var column in source.Columns)
            {
                if (column.Name is "id" or "user_id")
                    view.IndexerProperty<long>(column.Name);
                else if (column.Type == "Integer")
                    view.IndexerProperty<int>(column.Name);
                else
                    view.IndexerProperty<string>(column.Name).IsRequired(false);
            }

            if (source.Key is "STUDENTS" or "PROJECTS" or "DOCUMENTS" or "NOTIFICATIONS")
                view.IndexerProperty<long?>("career_id");
            if (source.Key is "PROJECTS" or "DOCUMENTS")
                view.IndexerProperty<long?>("advisor_id");
            if (source.Key == "PROJECTS")
                view.IndexerProperty<string>("company_name");
            if (source.Key == "ADVISORS")
            {
                view.IndexerProperty<string>("employee_code");
                view.IndexerProperty<long?>("department_id");
            }
        }
    }
}
