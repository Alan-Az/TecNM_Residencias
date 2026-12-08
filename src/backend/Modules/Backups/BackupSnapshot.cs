using TecNM.Residency.Common;

namespace TecNM.Residency.Backups;

public class BackupSnapshot : BaseEntity
{
    public string SnapshotType { get; set; } = "full_db";
    public string TriggerSource { get; set; } = "manual";
    public string Status { get; set; } = "running";
    public string? FileName { get; set; }
    public string? RelativePath { get; set; }
    public string? AttachmentsFileName { get; set; }
    public string? BackupFormat { get; set; }
    public long? ParentSnapshotId { get; set; }
    public long SizeBytes { get; set; }
    public string? Sha256Checksum { get; set; }
    public long DurationMs { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? VerificationStatus { get; set; }
    public string? Notes { get; set; }
    public string? ErrorSummary { get; set; }
}
