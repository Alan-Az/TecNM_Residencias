using System.ComponentModel.DataAnnotations;

namespace TecNM.Residency.Backups;

public class CreateBackupRequestDto
{
    [Required(ErrorMessage = "El tipo de respaldo es obligatorio.")]
    [MaxLength(32)]
    public string SnapshotType { get; set; } = "full_system";

    [MaxLength(500)]
    public string? Notes { get; set; }
}

public class BackupSnapshotDto
{
    public long Id { get; set; }
    public string SnapshotType { get; set; } = string.Empty;
    public string TriggerSource { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public string? RelativePath { get; set; }
    public string? AttachmentsFileName { get; set; }
    public string? BackupFormat { get; set; }
    public long? ParentSnapshotId { get; set; }
    public long SizeBytes { get; set; }
    public string? Sha256Checksum { get; set; }
    public long DurationMs { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? VerificationStatus { get; set; }
    public string? Notes { get; set; }
    public string? ErrorSummary { get; set; }
    public bool IsActive { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class BackupSummaryDto
{
    public DateTime? LastBackupAt { get; set; }
    public string? LastBackupStatus { get; set; }
    public string? LastBackupType { get; set; }
    public long? LastDurationMs { get; set; }
    public double? HoursSinceLastBackup { get; set; }
    public bool RpoCompliant { get; set; }
    public int RpoTargetHours { get; set; } = 24;
    public long? RtoLastObservedMs { get; set; }
    public long TotalDiskUsageBytes { get; set; }
    public int TotalBackupsCount { get; set; }
    public int CompletedBackupsCount { get; set; }
    public int FailedBackupsCount { get; set; }
    public bool IsBackupRunning { get; set; }
}

public class BackupVerificationDto
{
    public long Id { get; set; }
    public bool FileExists { get; set; }
    public bool ArchiveValid { get; set; }
    public bool ChecksumMatches { get; set; }
    public bool IsValid { get; set; }
    public string VerificationStatus { get; set; } = string.Empty;
    public string? ExpectedSha256 { get; set; }
    public string? ActualSha256 { get; set; }
    public DateTime VerifiedAt { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class BackupSyncResultDto
{
    public int AddedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<BackupSnapshotDto> AddedSnapshots { get; set; } = new();
}
