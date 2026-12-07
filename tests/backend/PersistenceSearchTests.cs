using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Common;
using TecNM.Residency.Searches;

namespace RTecNM_V2_Backend.Tests;

public class PersistenceSearchTests
{
    [Fact]
    public void EveryRegisteredSourceIsAKeylessViewWithItsPublicColumns()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=unused").Options);
        var registry = new SearchRegistry();
        foreach (var source in registry.GetAllMetadata())
        {
            var viewName = registry.GetSource(source.Key)!.ViewName;
            var view = Assert.Single(db.Model.GetEntityTypes(), entity => entity.GetViewName() == viewName);
            Assert.Null(view.FindPrimaryKey());
            foreach (var column in source.Columns)
                Assert.NotNull(view.FindProperty(column.Name));
            Assert.NotNull(view.FindProperty("is_active"));
        }
    }
}
