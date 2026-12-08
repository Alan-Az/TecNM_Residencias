using TecNM.Residency.Common;

namespace TecNM.Residency.Backups;

public interface IBackupService
{
    Task<Result<PaginatedResult<BackupSnapshotDto>>> GetPagedAsync(PaginationQuery query, bool includeInactive = false, CancellationToken ct = default);
    Task<Result<BackupSummaryDto>> GetSummaryAsync(CancellationToken ct = default);
    Task<Result<BackupSnapshotDto>> CreateManualBackupAsync(CreateBackupRequestDto request, CancellationToken ct = default);
    Task<Result<BackupSyncResultDto>> SyncDiskBackupsAsync(CancellationToken ct = default);
    Task<Result<BackupVerificationDto>> VerifySnapshotAsync(long id, CancellationToken ct = default);
    Task<Result<(Stream Stream, string ContentType, string FileName)>> OpenDownloadStreamAsync(long id, CancellationToken ct = default);
    Task<Result<(Stream Stream, string ContentType, string FileName)>> OpenBackupChainDownloadStreamAsync(long id, CancellationToken ct = default);
    Task<Result<bool>> SoftDeleteSnapshotAsync(long id, CancellationToken ct = default);
}

public interface IBackupProcessRunner
{
    Task<(int ExitCode, string ErrorOutput)> RunPgDumpToGzipAsync(
        string host,
        string port,
        string database,
        string username,
        string password,
        string outputGzipPath,
        CancellationToken ct = default);

    Task<(int ExitCode, string ErrorOutput)> RunPgBaseBackupAsync(
        string host,
        string port,
        string username,
        string password,
        string outputDirectory,
        string? incrementalManifestPath,
        CancellationToken ct = default);

    Task<(int ExitCode, string ErrorOutput)> RunPgVerifyBackupAsync(
        string backupDirectory,
        CancellationToken ct = default);

    Task<string?> CheckPhysicalBackupReadinessAsync(
        string host,
        string port,
        string database,
        string username,
        string password,
        CancellationToken ct = default);
}
