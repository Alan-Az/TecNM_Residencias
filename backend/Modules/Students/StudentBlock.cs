using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

public class StudentBlock : BaseEntity
{
    public long StudentId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string BlockedByEmail { get; set; } = string.Empty;
    public DateTime BlockedAt { get; set; } = DateTime.UtcNow;
    public new bool IsActive { get; set; } = true;
    public DateTime? UnblockedAt { get; set; }
    public string? UnblockedByEmail { get; set; }

    public Student? Student { get; set; }
}
