using Microsoft.EntityFrameworkCore;

namespace TecNM.Residency.Common;

/// <summary>
/// Contexto de solo lectura enrutado a la réplica PostgreSQL (ReadReplicaConnection)
/// para reportes, métricas y consultas analíticas sin cargar el nodo maestro.
/// </summary>
public class AppReadDbContext : AppDbContext
{
    public AppReadDbContext(DbContextOptions<AppReadDbContext> options) : base(options)
    {
        ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
    }
}
