using System.Collections.Concurrent;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using TecNM.Residency.Common;

namespace TecNM.Residency.Backups;

public class PgDumpProcessRunner : IBackupProcessRunner
{
    public async Task<(int ExitCode, string ErrorOutput)> RunPgDumpToGzipAsync(
        string host,
        string port,
        string database,
        string username,
        string password,
        string outputGzipPath,
        CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "pg_dump",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        psi.ArgumentList.Add("-h");
        psi.ArgumentList.Add(host);
        psi.ArgumentList.Add("-p");
        psi.ArgumentList.Add(port);
        psi.ArgumentList.Add("-U");
        psi.ArgumentList.Add(username);
        psi.ArgumentList.Add("-d");
        psi.ArgumentList.Add(database);
        psi.ArgumentList.Add("--no-owner");
        psi.ArgumentList.Add("--no-acl");
        psi.ArgumentList.Add("--format=plain");

        // PGPASSWORD se inyecta únicamente en el entorno del proceso hijo
        if (!string.IsNullOrEmpty(password))
        {
            psi.Environment["PGPASSWORD"] = password;
        }

        using var process = new Process { StartInfo = psi };
        if (!process.Start())
        {
            return (-1, "No se pudo iniciar el proceso pg_dump.");
        }

        var errorTask = process.StandardError.ReadToEndAsync(ct);

        await using (var fs = new FileStream(outputGzipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        await using (var gzip = new GZipStream(fs, CompressionLevel.Optimal, leaveOpen: false))
        {
            await process.StandardOutput.BaseStream.CopyToAsync(gzip, ct);
        }

        await process.WaitForExitAsync(ct);
        var errorOutput = await errorTask;

        return (process.ExitCode, errorOutput);
    }

    public Task<(int ExitCode, string ErrorOutput)> RunPgBaseBackupAsync(
        string host,
        string port,
        string username,
        string password,
        string outputDirectory,
        string? incrementalManifestPath,
        CancellationToken ct = default)
    {
        var args = new List<string>
        {
            "--host", host,
            "--port", port,
            "--username", username,
            "--pgdata", outputDirectory,
            "--format=plain",
            "--wal-method=stream",
            "--manifest-checksums=SHA256",
            "--progress",
            "--verbose"
        };
        if (!string.IsNullOrWhiteSpace(incrementalManifestPath))
            args.Add($"--incremental={incrementalManifestPath}");

        return RunProcessAsync("pg_basebackup", args, password, ct);
    }

    public Task<(int ExitCode, string ErrorOutput)> RunPgVerifyBackupAsync(
        string backupDirectory,
        CancellationToken ct = default) =>
        RunProcessAsync("pg_verifybackup", [backupDirectory], null, ct);

    public async Task<string?> CheckPhysicalBackupReadinessAsync(
        string host,
        string port,
        string database,
        string username,
        string password,
        CancellationToken ct = default)
    {
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = int.TryParse(port, out var parsedPort) ? parsedPort : 5432,
            Database = database,
            Username = username,
            Password = password,
            Timeout = 10,
            CommandTimeout = 10
        }.ConnectionString;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT current_setting('summarize_wal'),
                   current_setting('wal_level'),
                   (SELECT rolsuper OR rolreplication FROM pg_roles WHERE rolname = current_user),
                   (SELECT count(*) FROM pg_tablespace WHERE spcname NOT IN ('pg_default', 'pg_global')),
                   (SELECT count(*) FROM pg_database WHERE NOT datistemplate AND datname NOT IN (current_database(), 'postgres'))
            """;
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return "No se pudo comprobar la configuración de PostgreSQL para respaldos físicos.";

        var summarizeWal = reader.GetString(0);
        var walLevel = reader.GetString(1);
        var canReplicate = !reader.IsDBNull(2) && reader.GetBoolean(2);
        var extraTablespaces = reader.GetInt64(3);
        var otherApplicationDatabases = reader.GetInt64(4);
        if (!string.Equals(summarizeWal, "on", StringComparison.OrdinalIgnoreCase))
            return "PostgreSQL requiere summarize_wal=on. Reinicia el servicio de base de datos con la configuración del proyecto y genera un nuevo respaldo completo.";
        if (string.Equals(walLevel, "minimal", StringComparison.OrdinalIgnoreCase))
            return "PostgreSQL requiere wal_level=replica o logical para respaldos físicos incrementales.";
        if (!canReplicate)
            return "La cuenta configurada para respaldos requiere el atributo REPLICATION en PostgreSQL.";
        if (extraTablespaces > 0)
            return "El clúster usa tablespaces adicionales; configura su mapeo antes de generar un respaldo físico para evitar escribir en rutas externas.";
        if (otherApplicationDatabases > 0)
            return "El clúster contiene otras bases de aplicaciones. Un respaldo físico incluye todo el clúster; usa una instancia dedicada a Residencias para no incluir datos de LoginControl u otros sistemas.";
        return null;
    }

    private static async Task<(int ExitCode, string ErrorOutput)> RunProcessAsync(
        string fileName,
        IEnumerable<string> arguments,
        string? password,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            psi.ArgumentList.Add(argument);
        if (!string.IsNullOrEmpty(password))
            psi.Environment["PGPASSWORD"] = password;

        using var process = new Process { StartInfo = psi };
        if (!process.Start())
            return (-1, $"No se pudo iniciar {fileName}.");

        var errorTask = process.StandardError.ReadToEndAsync(ct);
        var outputTask = process.StandardOutput.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        var errorOutput = await errorTask;
        var standardOutput = await outputTask;
        return (process.ExitCode, string.Join(Environment.NewLine, errorOutput, standardOutput).Trim());
    }
}

public class BackupService : IBackupService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DirectoryLocks = new(StringComparer.Ordinal);
    private static readonly string[] AllowedSortFields =
    [
        nameof(BackupSnapshot.Id),
        nameof(BackupSnapshot.StartedAt),
        nameof(BackupSnapshot.CompletedAt),
        nameof(BackupSnapshot.SizeBytes),
        nameof(BackupSnapshot.DurationMs),
        nameof(BackupSnapshot.Status),
        nameof(BackupSnapshot.SnapshotType),
        nameof(BackupSnapshot.CreatedAt)
    ];

    private static readonly HashSet<string> AllowedSnapshotTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "full_system",
        "incremental",
        "full_db",
        "attachments",
        "full_snapshot"
    };

    private readonly AppDbContext _dbContext;
    private readonly AppReadDbContext _readContext;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly IBackupProcessRunner _processRunner;
    private readonly ILogger<BackupService> _logger;

    public BackupService(
        AppDbContext dbContext,
        AppReadDbContext readContext,
        IConfiguration configuration,
        IHostEnvironment environment,
        IBackupProcessRunner processRunner,
        ILogger<BackupService> logger)
    {
        _dbContext = dbContext;
        _readContext = readContext;
        _configuration = configuration;
        _environment = environment;
        _processRunner = processRunner;
        _logger = logger;
    }

    private string BackupRootPath
    {
        get
        {
            var configured = _configuration["Backups:Directory"];
            if (string.IsNullOrWhiteSpace(configured))
                configured = "/app/backups";

            return Path.GetFullPath(
                Path.IsPathRooted(configured)
                    ? configured
                    : Path.Combine(_environment.ContentRootPath, configured));
        }
    }

    private string UploadsRootPath
    {
        get
        {
            var configured = _configuration["Uploads:Path"] ?? "uploads";
            return Path.GetFullPath(
                Path.IsPathRooted(configured)
                    ? configured
                    : Path.Combine(_environment.ContentRootPath, configured));
        }
    }

    public async Task<Result<PaginatedResult<BackupSnapshotDto>>> GetPagedAsync(
        PaginationQuery query,
        bool includeInactive = false,
        CancellationToken ct = default)
    {
        var q = _readContext.BackupSnapshots.AsNoTracking();

        if (!includeInactive)
        {
            q = q.Where(b => b.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(b =>
                (b.FileName != null && b.FileName.ToLower().Contains(term)) ||
                b.SnapshotType.ToLower().Contains(term) ||
                b.Status.ToLower().Contains(term) ||
                (b.Notes != null && b.Notes.ToLower().Contains(term)) ||
                (b.Sha256Checksum != null && b.Sha256Checksum.ToLower().Contains(term)) ||
                (b.CreatedBy != null && b.CreatedBy.ToLower().Contains(term)));
        }

        q = q.ApplySort(
            query.SortBy,
            query.SortDir,
            AllowedSortFields,
            nameof(BackupSnapshot.StartedAt),
            defaultDescending: true);

        var projected = q.Select(b => ToDto(b));
        var paged = await projected.ToPaginatedAsync(query.PageNumber, query.PageSize);
        return Result<PaginatedResult<BackupSnapshotDto>>.Success(paged);
    }

    public async Task<Result<BackupSummaryDto>> GetSummaryAsync(CancellationToken ct = default)
    {
        var active = await _readContext.BackupSnapshots
            .AsNoTracking()
            .Where(b => b.IsActive)
            .OrderByDescending(b => b.StartedAt)
            .ToListAsync(ct);

        var latest = active.FirstOrDefault();
        var lastCompleted = active
            .Where(b => b.Status == "completed" && b.CompletedAt.HasValue)
            .OrderByDescending(b => b.CompletedAt)
            .FirstOrDefault();

        double? hoursSinceLast = null;
        var rpoCompliant = false;
        const int rpoTargetHours = 24;

        if (lastCompleted?.CompletedAt is DateTime completedAt)
        {
            hoursSinceLast = Math.Round((DateTime.UtcNow - completedAt).TotalHours, 2);
            rpoCompliant = hoursSinceLast <= rpoTargetHours;
        }

        var summary = new BackupSummaryDto
        {
            LastBackupAt = lastCompleted?.CompletedAt,
            LastBackupStatus = latest?.Status,
            LastBackupType = lastCompleted?.SnapshotType ?? latest?.SnapshotType,
            LastDurationMs = lastCompleted?.DurationMs,
            HoursSinceLastBackup = hoursSinceLast,
            RpoCompliant = rpoCompliant,
            RpoTargetHours = rpoTargetHours,
            RtoLastObservedMs = lastCompleted?.DurationMs,
            TotalDiskUsageBytes = active.Where(b => b.Status == "completed").Sum(b => b.SizeBytes),
            TotalBackupsCount = active.Count,
            CompletedBackupsCount = active.Count(b => b.Status == "completed"),
            FailedBackupsCount = active.Count(b => b.Status == "failed"),
            IsBackupRunning = active.Any(b => b.Status == "running")
        };

        return Result<BackupSummaryDto>.Success(summary);
    }

    public async Task<Result<BackupSnapshotDto>> CreateManualBackupAsync(
        CreateBackupRequestDto request,
        CancellationToken ct = default)
    {
        var snapshotType = request.SnapshotType?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!AllowedSnapshotTypes.Contains(snapshotType))
        {
            return Result<BackupSnapshotDto>.Failure(
                "Tipo de respaldo inválido. Valores permitidos: full_system, incremental, full_db, attachments, full_snapshot.",
                400);
        }

        var backupRoot = BackupRootPath;
        var dirLock = DirectoryLocks.GetOrAdd(backupRoot, _ => new SemaphoreSlim(1, 1));
        if (!await dirLock.WaitAsync(0, ct))
        {
            return Result<BackupSnapshotDto>.Failure(
                "Ya existe un respaldo en ejecución. Espera a que concluya antes de iniciar otro.",
                409);
        }

        try
        {
            var runningExists = await _dbContext.BackupSnapshots
                .AnyAsync(b => b.IsActive && b.Status == "running", ct);

            if (runningExists)
            {
                return Result<BackupSnapshotDto>.Failure(
                    "Ya existe un respaldo en ejecución. Espera a que concluya antes de iniciar otro.",
                    409);
            }

            var snapshot = new BackupSnapshot
            {
                SnapshotType = snapshotType,
                TriggerSource = "manual",
                Status = "running",
                StartedAt = DateTime.UtcNow,
                VerificationStatus = "unverified",
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : Truncate(request.Notes.Trim(), 500)
            };

            BackupSnapshot? incrementalParent = null;
            if (snapshotType == "incremental")
            {
                incrementalParent = await _dbContext.BackupSnapshots
                    .Where(b => b.IsActive && b.Status == "completed" && b.BackupFormat == "pg_physical_v1")
                    .OrderByDescending(b => b.StartedAt)
                    .FirstOrDefaultAsync(ct);

                if (incrementalParent is null)
                {
                    return Result<BackupSnapshotDto>.Failure(
                        "Primero genera un respaldo completo del sistema para iniciar la cadena incremental.",
                        409);
                }

                snapshot.ParentSnapshotId = incrementalParent.Id;
            }

            _dbContext.BackupSnapshots.Add(snapshot);

            try
            {
                await _dbContext.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Result<BackupSnapshotDto>.Failure(
                    "Ya existe un respaldo en ejecución. Espera a que concluya antes de iniciar otro.",
                    409);
            }

            Directory.CreateDirectory(backupRoot);
            var sw = Stopwatch.StartNew();
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            var tempFiles = new List<string>();

            try
            {
                string primaryFileName;
                string primaryFinalPath;
                string? attachmentsFileName = null;
                long totalSize = 0;

                if (snapshotType is "full_system" or "incremental")
                {
                    var generated = await CreatePhysicalBackupAsync(
                        snapshotType,
                        incrementalParent,
                        timestamp,
                        backupRoot,
                        tempFiles,
                        ct);
                    primaryFileName = generated.FileName;
                    primaryFinalPath = generated.FinalPath;
                    totalSize = generated.SizeBytes;
                    snapshot.BackupFormat = "pg_physical_v1";
                }
                else if (snapshotType is "full_db" or "full_snapshot")
                {
                    primaryFileName = $"backup_db_{timestamp}.sql.gz";
                    primaryFinalPath = ResolveSafePath(backupRoot, primaryFileName);
                    var tempDbPath = Path.Combine(backupRoot, $".{primaryFileName}.{Guid.NewGuid():N}.tmp");
                    tempFiles.Add(tempDbPath);

                    await RunDatabaseDumpAsync(tempDbPath, ct);

                    if (!await ValidateGzipAsync(tempDbPath, ct))
                    {
                        throw new InvalidDataException("El archivo comprimido de base de datos no superó la validación gzip.");
                    }

                    File.Move(tempDbPath, primaryFinalPath, overwrite: false);
                    tempFiles.Remove(tempDbPath);
                    totalSize += new FileInfo(primaryFinalPath).Length;

                    if (snapshotType == "full_snapshot")
                    {
                        attachmentsFileName = $"backup_attachments_{timestamp}.tar.gz";
                        var attFinalPath = ResolveSafePath(backupRoot, attachmentsFileName);
                        var tempAttPath = Path.Combine(backupRoot, $".{attachmentsFileName}.{Guid.NewGuid():N}.tmp");
                        tempFiles.Add(tempAttPath);

                        await CreateAttachmentsTarGzAsync(UploadsRootPath, tempAttPath, ct);

                        if (!await ValidateTarGzipAsync(tempAttPath, ct))
                        {
                            throw new InvalidDataException("El archivo de adjuntos no superó la validación tar.gz.");
                        }

                        File.Move(tempAttPath, attFinalPath, overwrite: false);
                        tempFiles.Remove(tempAttPath);
                        totalSize += new FileInfo(attFinalPath).Length;
                    }
                }
                else
                {
                    primaryFileName = $"backup_attachments_{timestamp}.tar.gz";
                    primaryFinalPath = ResolveSafePath(backupRoot, primaryFileName);
                    var tempAttPath = Path.Combine(backupRoot, $".{primaryFileName}.{Guid.NewGuid():N}.tmp");
                    tempFiles.Add(tempAttPath);

                    await CreateAttachmentsTarGzAsync(UploadsRootPath, tempAttPath, ct);

                    if (!await ValidateTarGzipAsync(tempAttPath, ct))
                    {
                        throw new InvalidDataException("El archivo de adjuntos no superó la validación tar.gz.");
                    }

                    File.Move(tempAttPath, primaryFinalPath, overwrite: false);
                    tempFiles.Remove(tempAttPath);
                    totalSize += new FileInfo(primaryFinalPath).Length;
                }

                // Mantener los archivos publicados bajo limpieza hasta confirmar el registro final.
                tempFiles.Add(primaryFinalPath);
                if (!string.IsNullOrWhiteSpace(attachmentsFileName))
                {
                    var attachmentsPath = ResolveSafePath(backupRoot, attachmentsFileName);
                    if (File.Exists(attachmentsPath))
                        tempFiles.Add(attachmentsPath);
                }

                var sha256 = await ComputeSha256Async(primaryFinalPath, ct);
                sw.Stop();

                snapshot.FileName = primaryFileName;
                snapshot.RelativePath = primaryFileName;
                snapshot.AttachmentsFileName = attachmentsFileName;
                snapshot.SizeBytes = totalSize;
                snapshot.Sha256Checksum = sha256;
                snapshot.DurationMs = sw.ElapsedMilliseconds;
                snapshot.CompletedAt = DateTime.UtcNow;
                snapshot.VerifiedAt = DateTime.UtcNow;
                snapshot.VerificationStatus = "valid";
                snapshot.Status = "completed";

                await _dbContext.SaveChangesAsync(ct);
                tempFiles.Remove(primaryFinalPath);
                if (!string.IsNullOrWhiteSpace(attachmentsFileName))
                    tempFiles.Remove(ResolveSafePath(backupRoot, attachmentsFileName));
                return Result<BackupSnapshotDto>.Success(ToDto(snapshot));
            }
            catch (Exception ex)
            {
                sw.Stop();
                CleanupTempFiles(tempFiles);
                _logger.LogError(ex, "Error al generar el respaldo {SnapshotId} ({SnapshotType})", snapshot.Id, snapshotType);

                snapshot.Status = "failed";
                snapshot.CompletedAt = DateTime.UtcNow;
                snapshot.DurationMs = sw.ElapsedMilliseconds;
                snapshot.VerificationStatus = "invalid";
                snapshot.ErrorSummary = Truncate(ex.Message, 500);

                await _dbContext.SaveChangesAsync(CancellationToken.None);
                return Result<BackupSnapshotDto>.Failure($"Error al generar el respaldo: {Truncate(ex.Message, 200)}", 500);
            }
        }
        finally
        {
            dirLock.Release();
        }
    }

    public async Task<Result<BackupSyncResultDto>> SyncDiskBackupsAsync(CancellationToken ct = default)
    {
        var backupRoot = BackupRootPath;
        Directory.CreateDirectory(backupRoot);

        var existingNames = await _dbContext.BackupSnapshots
            .AsNoTracking()
            .Select(b => new { b.FileName, b.AttachmentsFileName })
            .ToListAsync(ct);

        var knownFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in existingNames)
        {
            if (!string.IsNullOrWhiteSpace(entry.FileName))
                knownFiles.Add(entry.FileName);
            if (!string.IsNullOrWhiteSpace(entry.AttachmentsFileName))
                knownFiles.Add(entry.AttachmentsFileName);
        }

        var result = new BackupSyncResultDto();
        var addedEntities = new List<BackupSnapshot>();

        var files = Directory.EnumerateFiles(backupRoot, "*", SearchOption.TopDirectoryOnly)
            .Where(f => !Path.GetFileName(f).StartsWith(".", StringComparison.Ordinal))
            .Where(f => IsSupportedBackupExtension(f))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

        foreach (var filePath in files)
        {
            var fileName = Path.GetFileName(filePath);
            if (knownFiles.Contains(fileName))
            {
                result.SkippedCount++;
                continue;
            }

            // Validar que la ruta resuelta permanece estrictamente dentro de backupRoot
            ResolveSafePath(backupRoot, fileName);

            var info = new FileInfo(filePath);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget != null)
            {
                result.SkippedCount++;
                continue;
            }

            var isValidArchive = await ValidateArchiveByExtensionAsync(filePath, ct);
            var sha256 = await ComputeSha256Async(filePath, ct);

            var snapshotType = fileName.EndsWith(".sql.gz", StringComparison.OrdinalIgnoreCase)
                ? "full_db"
                : "attachments";

            var entity = new BackupSnapshot
            {
                SnapshotType = snapshotType,
                TriggerSource = "disk_sync",
                Status = "completed",
                FileName = fileName,
                RelativePath = fileName,
                SizeBytes = info.Length,
                Sha256Checksum = sha256,
                DurationMs = 0,
                StartedAt = info.CreationTimeUtc,
                CompletedAt = info.LastWriteTimeUtc,
                VerifiedAt = DateTime.UtcNow,
                VerificationStatus = isValidArchive ? "valid" : "invalid",
                Notes = "Sincronizado automáticamente desde disco."
            };

            _dbContext.BackupSnapshots.Add(entity);
            addedEntities.Add(entity);
        }

        if (addedEntities.Count > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
            result.AddedCount = addedEntities.Count;
            result.AddedSnapshots = addedEntities.Select(ToDto).ToList();
        }

        return Result<BackupSyncResultDto>.Success(result);
    }

    public async Task<Result<BackupVerificationDto>> VerifySnapshotAsync(long id, CancellationToken ct = default)
    {
        var snapshot = await _dbContext.BackupSnapshots
            .FirstOrDefaultAsync(b => b.Id == id && b.IsActive, ct);

        if (snapshot is null)
        {
            return Result<BackupVerificationDto>.Failure("Respaldo no encontrado.", 404);
        }

        var relativeTarget = snapshot.RelativePath ?? snapshot.FileName;
        if (string.IsNullOrWhiteSpace(relativeTarget))
        {
            return Result<BackupVerificationDto>.Failure("El respaldo no tiene un archivo asociado.", 400);
        }

        string fullPath;
        try
        {
            fullPath = ResolveSafePath(BackupRootPath, relativeTarget);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Result<BackupVerificationDto>.Failure(ex.Message, 403);
        }

        var now = DateTime.UtcNow;
        if (!File.Exists(fullPath))
        {
            snapshot.VerifiedAt = now;
            snapshot.VerificationStatus = "missing";
            await _dbContext.SaveChangesAsync(ct);

            return Result<BackupVerificationDto>.Success(new BackupVerificationDto
            {
                Id = snapshot.Id,
                FileExists = false,
                ArchiveValid = false,
                ChecksumMatches = false,
                IsValid = false,
                VerificationStatus = "missing",
                ExpectedSha256 = snapshot.Sha256Checksum,
                ActualSha256 = null,
                VerifiedAt = now,
                Message = "El archivo del respaldo no existe en disco."
            });
        }

        var archiveValid = await ValidateArchiveByExtensionAsync(fullPath, ct);

        if (!string.IsNullOrWhiteSpace(snapshot.AttachmentsFileName))
        {
            try
            {
                var attPath = ResolveSafePath(BackupRootPath, snapshot.AttachmentsFileName);
                if (!File.Exists(attPath) || !await ValidateArchiveByExtensionAsync(attPath, ct))
                {
                    archiveValid = false;
                }
            }
            catch (UnauthorizedAccessException)
            {
                archiveValid = false;
            }
        }

        if (snapshot.BackupFormat == "pg_physical_v1")
            archiveValid &= await VerifyPhysicalBundleAsync(fullPath, snapshot.SnapshotType, ct);

        var actualSha256 = await ComputeSha256Async(fullPath, ct);
        var checksumMatches = string.IsNullOrWhiteSpace(snapshot.Sha256Checksum) ||
                              string.Equals(snapshot.Sha256Checksum, actualSha256, StringComparison.OrdinalIgnoreCase);

        var isValid = archiveValid && checksumMatches;
        var status = isValid ? "valid" : "invalid";

        snapshot.VerifiedAt = now;
        snapshot.VerificationStatus = status;
        await _dbContext.SaveChangesAsync(ct);

        var message = isValid
            ? "Verificación exitosa: archivo íntegro y checksum SHA-256 coincidente."
            : !checksumMatches
                ? "Fallo de integridad: el checksum SHA-256 no coincide con el registrado."
                : "Fallo de integridad: el archivo comprimido está dañado o incompleto.";

        return Result<BackupVerificationDto>.Success(new BackupVerificationDto
        {
            Id = snapshot.Id,
            FileExists = true,
            ArchiveValid = archiveValid,
            ChecksumMatches = checksumMatches,
            IsValid = isValid,
            VerificationStatus = status,
            ExpectedSha256 = snapshot.Sha256Checksum,
            ActualSha256 = actualSha256,
            VerifiedAt = now,
            Message = message
        });
    }

    public async Task<Result<(Stream Stream, string ContentType, string FileName)>> OpenDownloadStreamAsync(
        long id,
        CancellationToken ct = default)
    {
        var snapshot = await _readContext.BackupSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id && b.IsActive, ct);

        if (snapshot is null)
        {
            return Result<(Stream, string, string)>.Failure("Respaldo no encontrado.", 404);
        }

        var relativeTarget = snapshot.RelativePath ?? snapshot.FileName;
        if (string.IsNullOrWhiteSpace(relativeTarget))
        {
            return Result<(Stream, string, string)>.Failure("El respaldo no tiene un archivo descargable.", 404);
        }

        string fullPath;
        try
        {
            fullPath = ResolveSafePath(BackupRootPath, relativeTarget);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Result<(Stream, string, string)>.Failure(ex.Message, 403);
        }

        if (!File.Exists(fullPath))
        {
            return Result<(Stream, string, string)>.Failure("El archivo del respaldo no se encuentra en disco.", 404);
        }

        var fileName = Path.GetFileName(fullPath);
        var contentType = fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
            ? "application/zip"
            : "application/gzip";

        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Result<(Stream, string, string)>.Success((stream, contentType, fileName));
    }

    public async Task<Result<(Stream Stream, string ContentType, string FileName)>> OpenBackupChainDownloadStreamAsync(
        long id,
        CancellationToken ct = default)
    {
        var chain = new List<BackupSnapshot>();
        var seen = new HashSet<long>();
        var current = await _readContext.BackupSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id && b.IsActive, ct);
        if (current is null)
            return Result<(Stream, string, string)>.Failure("Respaldo no encontrado.", 404);

        while (current is not null)
        {
            if (!seen.Add(current.Id))
                return Result<(Stream, string, string)>.Failure("La cadena de respaldos contiene una referencia circular.", 409);
            if (current.BackupFormat != "pg_physical_v1" || current.Status != "completed")
                return Result<(Stream, string, string)>.Failure("Este respaldo no pertenece a una cadena física restaurable.", 400);

            chain.Add(current);
            if (current.ParentSnapshotId is null)
                break;
            current = await _readContext.BackupSnapshots.AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == current.ParentSnapshotId.Value, ct);
            if (current is null)
                return Result<(Stream, string, string)>.Failure("Falta un respaldo padre requerido por la cadena.", 409);
        }

        chain.Reverse();
        if (chain.Count == 0 || chain[0].SnapshotType != "full_system")
            return Result<(Stream, string, string)>.Failure("La cadena no inicia con un respaldo físico completo.", 409);

        var archivePath = Path.Combine(BackupRootPath, $".restore-chain-{Guid.NewGuid():N}.zip");
        var keepArchive = false;
        try
        {
            await using (var output = new FileStream(archivePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true))
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                var instructions = new StringBuilder()
                    .AppendLine("Cadena de respaldo físico de Residencias")
                    .AppendLine("Extraiga todos los archivos .tar.gz en orden por ID (de menor a mayor).")
                    .AppendLine("Reconstruya database/ con pg_combinebackup desde el completo hasta el incremental deseado.")
                    .AppendLine("Ejecute pg_verifybackup sobre el resultado. Para uploads/, extraiga el completo y aplique los deltas en el mismo orden: elimine las rutas listadas en uploads-deleted.json y sobrescriba con las rutas de uploads/.")
                    .AppendLine("Consulte docs/database/backup-incremental-postgresql19.md para el procedimiento detallado.")
                    .ToString();
                var readme = archive.CreateEntry("RESTORE.txt", CompressionLevel.Optimal);
                await using (var readmeStream = readme.Open())
                await using (var writer = new StreamWriter(readmeStream, leaveOpen: false))
                    await writer.WriteAsync(instructions.AsMemory(), ct);

                foreach (var item in chain)
                {
                    ct.ThrowIfCancellationRequested();
                    var filePath = ResolveSafePath(BackupRootPath, item.RelativePath ?? item.FileName ?? string.Empty);
                    if (!File.Exists(filePath))
                        return Result<(Stream, string, string)>.Failure($"Falta el archivo requerido del respaldo #{item.Id}.", 404);
                    var checksum = await ComputeSha256Async(filePath, ct);
                    if (!string.Equals(checksum, item.Sha256Checksum, StringComparison.OrdinalIgnoreCase))
                        return Result<(Stream, string, string)>.Failure($"El checksum del respaldo #{item.Id} no coincide; se canceló la descarga de la cadena.", 409);

                    var entry = archive.CreateEntry($"{item.Id}_{Path.GetFileName(filePath)}", CompressionLevel.NoCompression);
                    await using var entryStream = entry.Open();
                    await using var source = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                    await source.CopyToAsync(entryStream, ct);
                }
            }

            var stream = new DeleteAfterDisposeStream(archivePath);
            keepArchive = true;
            return Result<(Stream, string, string)>.Success((stream, "application/zip", $"backup-chain-{id}.zip"));
        }
        finally
        {
            if (!keepArchive)
            {
                try { if (File.Exists(archivePath)) File.Delete(archivePath); } catch { }
            }
        }
    }

    public async Task<Result<bool>> SoftDeleteSnapshotAsync(long id, CancellationToken ct = default)
    {
        var snapshot = await _dbContext.BackupSnapshots
            .FirstOrDefaultAsync(b => b.Id == id && b.IsActive, ct);

        if (snapshot is null)
        {
            return Result<bool>.Failure("Respaldo no encontrado.", 404);
        }

        if (snapshot.Status == "running")
        {
            return Result<bool>.Failure("No se puede dar de baja un respaldo que está en ejecución.", 409);
        }

        var hasDependentIncremental = await _dbContext.BackupSnapshots
            .AnyAsync(b => b.ParentSnapshotId == id && b.Status == "completed", ct);
        if (hasDependentIncremental)
        {
            return Result<bool>.Failure(
                "No se puede dar de baja: otro respaldo incremental depende de este archivo. Da de baja la cadena desde el último incremental hacia el respaldo completo.",
                409);
        }

        snapshot.IsActive = false;
        await _dbContext.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    public static string ResolveSafePath(string rootDirectory, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.IndexOf('\0') >= 0)
        {
            throw new UnauthorizedAccessException("Ruta de respaldo inválida.");
        }

        if (Path.IsPathRooted(relativePath))
        {
            throw new UnauthorizedAccessException("Acceso denegado: no se permiten rutas absolutas.");
        }

        if (relativePath.Contains('\\', StringComparison.Ordinal) ||
            relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(seg => seg == ".."))
        {
            throw new UnauthorizedAccessException("Acceso denegado: ruta fuera del directorio de respaldos.");
        }

        var normalizedRoot = Path.GetFullPath(rootDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootWithSep = normalizedRoot + Path.DirectorySeparatorChar;
        var combined = Path.GetFullPath(Path.Combine(normalizedRoot, relativePath));

        if (!combined.StartsWith(rootWithSep, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Acceso denegado: ruta fuera del directorio de respaldos.");
        }

        return combined;
    }

    private async Task RunDatabaseDumpAsync(string tempGzipPath, CancellationToken ct)
    {
        var (host, port, database, username, password) = ResolveDatabaseConnectionParams();

        var (exitCode, errorOutput) = await _processRunner.RunPgDumpToGzipAsync(
            host,
            port,
            database,
            username,
            password,
            tempGzipPath,
            ct);

        if (exitCode != 0)
        {
            var sanitized = string.IsNullOrWhiteSpace(errorOutput)
                ? $"pg_dump finalizó con código {exitCode}."
                : Truncate(errorOutput.Trim(), 350);
            throw new InvalidOperationException(sanitized);
        }
    }

    private async Task<(string FileName, string FinalPath, long SizeBytes)> CreatePhysicalBackupAsync(
        string snapshotType,
        BackupSnapshot? parent,
        string timestamp,
        string backupRoot,
        List<string> tempFiles,
        CancellationToken ct)
    {
        var (host, port, _, username, password) = ResolveDatabaseConnectionParams();
        var readinessError = await _processRunner.CheckPhysicalBackupReadinessAsync(
            host,
            port,
            _configuration["Backups:Database"] ?? "postgre_recidencias",
            username,
            password,
            ct);
        if (!string.IsNullOrWhiteSpace(readinessError))
            throw new InvalidOperationException(readinessError);

        var workspace = Path.Combine(backupRoot, $".physical-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);
        try
        {
            var bundleRoot = Path.Combine(workspace, "bundle");
            var databaseRoot = Path.Combine(bundleRoot, "database");
            var uploadsRoot = Path.Combine(bundleRoot, "uploads");
            Directory.CreateDirectory(databaseRoot);
            Directory.CreateDirectory(uploadsRoot);

            string? parentManifest = null;
            Dictionary<string, string> previousAttachmentState = new(StringComparer.Ordinal);
            if (snapshotType == "incremental")
            {
                if (parent is null || parent.BackupFormat != "pg_physical_v1" || string.IsNullOrWhiteSpace(parent.FileName))
                    throw new InvalidOperationException("El respaldo padre no es una copia física válida para la cadena incremental.");

                var parentPath = ResolveSafePath(backupRoot, parent.RelativePath ?? parent.FileName);
                if (!File.Exists(parentPath) || !await ValidateTarGzipAsync(parentPath, ct))
                    throw new InvalidDataException("El archivo del respaldo padre falta o está dañado. La cadena incremental no puede continuar.");

                var parentChecksum = await ComputeSha256Async(parentPath, ct);
                if (!string.Equals(parentChecksum, parent.Sha256Checksum, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("El checksum del respaldo padre no coincide. La cadena incremental no puede continuar.");

                var extractedParent = Path.Combine(workspace, "parent");
                await ExtractTarGzipSafelyAsync(parentPath, extractedParent, ct);
                parentManifest = Path.Combine(extractedParent, "database", "backup_manifest");
                var parentStatePath = Path.Combine(extractedParent, "uploads-state.json");
                if (!File.Exists(parentManifest) || !File.Exists(parentStatePath))
                    throw new InvalidDataException("El respaldo padre no contiene el manifiesto necesario para crear el incremental.");

                previousAttachmentState = await ReadAttachmentStateAsync(parentStatePath, ct);
            }

            var (baseBackupExit, baseBackupOutput) = await _processRunner.RunPgBaseBackupAsync(
                host, port, username, password, databaseRoot, parentManifest, ct);
            if (baseBackupExit != 0)
                throw new InvalidOperationException(FormatProcessFailure("pg_basebackup", baseBackupExit, baseBackupOutput));

            var (verifyExit, verifyOutput) = await _processRunner.RunPgVerifyBackupAsync(databaseRoot, ct);
            if (verifyExit != 0)
                throw new InvalidDataException(FormatProcessFailure("pg_verifybackup", verifyExit, verifyOutput));

            var currentAttachmentState = await BuildAttachmentStateAsync(UploadsRootPath, ct);
            var changedPaths = snapshotType == "incremental"
                ? currentAttachmentState
                    .Where(pair => !previousAttachmentState.TryGetValue(pair.Key, out var oldHash) || !string.Equals(oldHash, pair.Value, StringComparison.OrdinalIgnoreCase))
                    .Select(pair => pair.Key)
                    .ToHashSet(StringComparer.Ordinal)
                : currentAttachmentState.Keys.ToHashSet(StringComparer.Ordinal);
            var deletedPaths = snapshotType == "incremental"
                ? previousAttachmentState.Keys.Where(path => !currentAttachmentState.ContainsKey(path)).Order(StringComparer.Ordinal).ToArray()
                : [];

            foreach (var relativePath in changedPaths.Order(StringComparer.Ordinal))
            {
                ct.ThrowIfCancellationRequested();
                var sourcePath = ResolveSafePath(UploadsRootPath, relativePath);
                var targetPath = ResolveSafePath(uploadsRoot, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                await CopyAndCheckAttachmentAsync(sourcePath, targetPath, currentAttachmentState[relativePath], ct);
            }

            await File.WriteAllTextAsync(
                Path.Combine(bundleRoot, "uploads-state.json"),
                JsonSerializer.Serialize(currentAttachmentState),
                ct);
            if (snapshotType == "incremental")
            {
                await File.WriteAllTextAsync(
                    Path.Combine(bundleRoot, "uploads-deleted.json"),
                    JsonSerializer.Serialize(deletedPaths),
                    ct);
            }

            var fileName = snapshotType == "full_system"
                ? $"backup_system_full_{timestamp}.tar.gz"
                : $"backup_system_incremental_{timestamp}.tar.gz";
            var finalPath = ResolveSafePath(backupRoot, fileName);
            var tempArchive = Path.Combine(backupRoot, $".{fileName}.{Guid.NewGuid():N}.tmp");
            tempFiles.Add(tempArchive);
            await CreateTarGzipFromDirectoryAsync(bundleRoot, tempArchive, ct);
            if (!await ValidateTarGzipAsync(tempArchive, ct))
                throw new InvalidDataException("El archivo físico empaquetado no superó la validación tar.gz.");

            File.Move(tempArchive, finalPath, overwrite: false);
            tempFiles.Remove(tempArchive);
            return (fileName, finalPath, new FileInfo(finalPath).Length);
        }
        finally
        {
            try
            {
                if (Directory.Exists(workspace))
                    Directory.Delete(workspace, recursive: true);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "No se pudo eliminar el directorio temporal del respaldo físico.");
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "No se pudo eliminar el directorio temporal del respaldo físico.");
            }
        }
    }

    private async Task<Dictionary<string, string>> BuildAttachmentStateAsync(string uploadsRoot, CancellationToken ct)
    {
        if (!Directory.Exists(uploadsRoot))
            throw new DirectoryNotFoundException("El directorio de archivos adjuntos no existe.");

        var state = new Dictionary<string, string>(StringComparer.Ordinal);
        var root = Path.GetFullPath(uploadsRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootInfo = new DirectoryInfo(root);
        if (rootInfo.Attributes.HasFlag(FileAttributes.ReparsePoint) || rootInfo.LinkTarget is not null)
            throw new UnauthorizedAccessException("Se rechazó un enlace simbólico en la raíz de adjuntos.");

        var directories = new Stack<DirectoryInfo>();
        directories.Push(rootInfo);
        while (directories.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var directory = directories.Pop();
            foreach (var childDirectory in directory.EnumerateDirectories())
            {
                if (childDirectory.Attributes.HasFlag(FileAttributes.ReparsePoint) || childDirectory.LinkTarget is not null)
                    throw new UnauthorizedAccessException($"Se rechazó un enlace simbólico en adjuntos: {childDirectory.Name}");
                directories.Push(childDirectory);
            }
            foreach (var file in directory.EnumerateFiles())
            {
                ct.ThrowIfCancellationRequested();
                if (file.Attributes.HasFlag(FileAttributes.ReparsePoint) || file.LinkTarget is not null)
                    throw new UnauthorizedAccessException($"Se rechazó un enlace simbólico en adjuntos: {file.Name}");
                var relative = Path.GetRelativePath(root, file.FullName).Replace('\\', '/');
                EnsureSafeArchivePath(relative);
                state.Add(relative, await ComputeSha256Async(file.FullName, ct));
            }
        }
        return state;
    }

    private static async Task<Dictionary<string, string>> ReadAttachmentStateAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var state = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(stream, cancellationToken: ct);
        return state is null
            ? throw new InvalidDataException("El manifiesto de adjuntos está vacío.")
            : new Dictionary<string, string>(state, StringComparer.Ordinal);
    }

    private static async Task CopyAndCheckAttachmentAsync(string source, string destination, string expectedHash, CancellationToken ct)
    {
        await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        await using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await input.CopyToAsync(output, ct);

        var copiedHash = await ComputeSha256Async(destination, ct);
        if (!string.Equals(copiedHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Un archivo adjunto cambió mientras se generaba el respaldo; vuelve a intentarlo.");
    }

    private static async Task CreateTarGzipFromDirectoryAsync(string root, string outputPath, CancellationToken ct)
    {
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootWithSeparator = normalizedRoot + Path.DirectorySeparatorChar;
        await using var file = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await using var gzip = new GZipStream(file, CompressionLevel.Optimal, leaveOpen: false);
        await using var writer = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: false);

        foreach (var directory in Directory.EnumerateDirectories(normalizedRoot, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var info = new DirectoryInfo(directory);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null)
                throw new UnauthorizedAccessException("Se rechazó un enlace simbólico dentro del respaldo físico.");
            var name = Path.GetRelativePath(normalizedRoot, directory).Replace('\\', '/') + "/";
            EnsureSafeArchivePath(name);
            await writer.WriteEntryAsync(directory, name, ct);
        }

        foreach (var path in Directory.EnumerateFiles(normalizedRoot, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var info = new FileInfo(path);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null)
                throw new UnauthorizedAccessException("Se rechazó un enlace simbólico dentro del respaldo físico.");
            var fullPath = Path.GetFullPath(path);
            if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("Se rechazó una ruta fuera del paquete de respaldo.");
            var name = Path.GetRelativePath(normalizedRoot, fullPath).Replace('\\', '/');
            EnsureSafeArchivePath(name);
            await writer.WriteEntryAsync(fullPath, name, ct);
        }
    }

    private static async Task ExtractTarGzipSafelyAsync(string archivePath, string destinationRoot, CancellationToken ct)
    {
        var root = Path.GetFullPath(destinationRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        Directory.CreateDirectory(root);
        var rootWithSeparator = root + Path.DirectorySeparatorChar;
        await using var file = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress, leaveOpen: false);
        await using var reader = new TarReader(gzip);
        TarEntry? entry;
        while ((entry = await reader.GetNextEntryAsync(copyData: false, ct)) is not null)
        {
            ct.ThrowIfCancellationRequested();
            var relative = entry.Name.Replace('\\', '/').TrimEnd('/');
            if (string.IsNullOrEmpty(relative))
                continue;
            EnsureSafeArchivePath(relative);
            var target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(rootWithSeparator, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("Se rechazó una ruta fuera del paquete de respaldo.");

            if (entry.EntryType == TarEntryType.Directory)
            {
                Directory.CreateDirectory(target);
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(target, (UnixFileMode)entry.Mode);
                continue;
            }
            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                throw new InvalidDataException("El respaldo contiene un tipo de entrada tar no permitido.");

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            if (entry.DataStream is not null)
                await entry.DataStream.CopyToAsync(output, ct);
            await output.FlushAsync(ct);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(target, (UnixFileMode)entry.Mode);
        }
    }

    private async Task<bool> VerifyPhysicalBundleAsync(string archivePath, string snapshotType, CancellationToken ct)
    {
        var workspace = Path.Combine(BackupRootPath, $".verify-{Guid.NewGuid():N}");
        try
        {
            await ExtractTarGzipSafelyAsync(archivePath, workspace, ct);
            var databaseRoot = Path.Combine(workspace, "database");
            var statePath = Path.Combine(workspace, "uploads-state.json");
            if (!File.Exists(Path.Combine(databaseRoot, "backup_manifest")) || !File.Exists(statePath))
                return false;

            var (exitCode, verifyOutput) = await _processRunner.RunPgVerifyBackupAsync(databaseRoot, ct);
            if (exitCode != 0)
            {
                _logger.LogWarning("VerifyPhysicalBundleAsync: pg_verifybackup falló (exit {ExitCode}): {Output}", exitCode, verifyOutput);
                return false;
            }

            var expectedState = await ReadAttachmentStateAsync(statePath, ct);
            var uploadsWorkspace = Path.Combine(workspace, "uploads");
            var includedState = Directory.Exists(uploadsWorkspace)
                ? await BuildAttachmentStateAsync(uploadsWorkspace, ct)
                : new Dictionary<string, string>(StringComparer.Ordinal);
            if (includedState.Any(item => !expectedState.TryGetValue(item.Key, out var hash) || !string.Equals(hash, item.Value, StringComparison.OrdinalIgnoreCase)))
            {
                _logger.LogWarning("VerifyPhysicalBundleAsync: discrepancia de hash en uploads incluidos.");
                return false;
            }
            if (snapshotType == "full_system" && includedState.Count != expectedState.Count)
            {
                _logger.LogWarning("VerifyPhysicalBundleAsync: conteo de uploads ({Included}) != esperado ({Expected}).", includedState.Count, expectedState.Count);
                return false;
            }

            if (snapshotType == "incremental")
            {
                var deletedPath = Path.Combine(workspace, "uploads-deleted.json");
                if (!File.Exists(deletedPath))
                    return false;
                await using var deletedStream = new FileStream(deletedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                var deleted = await JsonSerializer.DeserializeAsync<string[]>(deletedStream, cancellationToken: ct);
                if (deleted is null || deleted.Any(path => string.IsNullOrWhiteSpace(path) || !IsSafeArchivePath(path) || expectedState.ContainsKey(path)))
                    return false;
            }
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "VerifyPhysicalBundleAsync falló al verificar {ArchivePath}", archivePath);
            return false;
        }
        finally
        {
            try { if (Directory.Exists(workspace)) Directory.Delete(workspace, recursive: true); } catch { }
        }
    }

    private static void EnsureSafeArchivePath(string relativePath)
    {
        if (Path.IsPathRooted(relativePath) || relativePath.Split('/').Any(segment => segment is ".." or "."))
            throw new UnauthorizedAccessException("El paquete contiene una ruta relativa no permitida.");
    }

    private static bool IsSafeArchivePath(string relativePath) =>
        !Path.IsPathRooted(relativePath) && !relativePath.Contains('\\') &&
        !relativePath.Split('/').Any(segment => segment is ".." or ".");

    private static string FormatProcessFailure(string processName, int exitCode, string errorOutput)
    {
        var details = string.IsNullOrWhiteSpace(errorOutput) ? $"código {exitCode}" : Truncate(errorOutput.Trim(), 350);
        return $"{processName} falló ({details}).";
    }

    private (string Host, string Port, string Database, string Username, string Password) ResolveDatabaseConnectionParams()
    {
        var host = _configuration["Backups:Host"];
        var port = _configuration["Backups:Port"];
        var database = _configuration["Backups:Database"];
        var username = _configuration["Backups:Username"];
        var password = _configuration["Backups:Password"];

        var defaultConn = _configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(defaultConn))
        {
            var builder = new NpgsqlConnectionStringBuilder(defaultConn);
            host = string.IsNullOrWhiteSpace(host) ? builder.Host : host;
            port = string.IsNullOrWhiteSpace(port) ? builder.Port.ToString() : port;
            database = string.IsNullOrWhiteSpace(database) ? builder.Database : database;
            username = string.IsNullOrWhiteSpace(username) ? builder.Username : username;
            password = string.IsNullOrEmpty(password) ? builder.Password : password;
        }

        return (
            host ?? "localhost",
            port ?? "5432",
            database ?? "postgre_recidencias",
            username ?? "residency_app",
            password ?? string.Empty);
    }

    private static async Task CreateAttachmentsTarGzAsync(
        string uploadsRoot,
        string tempTarGzPath,
        CancellationToken ct)
    {
        if (!Directory.Exists(uploadsRoot))
        {
            throw new DirectoryNotFoundException("El directorio de archivos adjuntos no existe.");
        }

        var normalizedRoot = Path.GetFullPath(uploadsRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootWithSep = normalizedRoot + Path.DirectorySeparatorChar;

        await using var fs = new FileStream(tempTarGzPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await using var gzip = new GZipStream(fs, CompressionLevel.Optimal, leaveOpen: false);
        await using var tarWriter = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: false);

        var dirsToVisit = new Stack<DirectoryInfo>();
        var rootInfo = new DirectoryInfo(normalizedRoot);
        if (rootInfo.Attributes.HasFlag(FileAttributes.ReparsePoint) || rootInfo.LinkTarget != null)
        {
            throw new UnauthorizedAccessException("Se rechazó un enlace simbólico en la raíz de adjuntos.");
        }

        dirsToVisit.Push(rootInfo);

        while (dirsToVisit.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var currentDir = dirsToVisit.Pop();

            foreach (var subDir in currentDir.EnumerateDirectories())
            {
                if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint) || subDir.LinkTarget != null)
                {
                    throw new UnauthorizedAccessException($"Se rechazó el enlace simbólico: {subDir.Name}");
                }

                var fullDir = Path.GetFullPath(subDir.FullName);
                if (!fullDir.StartsWith(rootWithSep, StringComparison.Ordinal))
                {
                    throw new UnauthorizedAccessException("Se rechazó una ruta fuera del directorio de adjuntos.");
                }

                dirsToVisit.Push(subDir);
            }

            foreach (var file in currentDir.EnumerateFiles())
            {
                ct.ThrowIfCancellationRequested();

                if (file.Attributes.HasFlag(FileAttributes.ReparsePoint) || file.LinkTarget != null)
                {
                    throw new UnauthorizedAccessException($"Se rechazó el enlace simbólico: {file.Name}");
                }

                var fullFile = Path.GetFullPath(file.FullName);
                if (!fullFile.StartsWith(rootWithSep, StringComparison.Ordinal))
                {
                    throw new UnauthorizedAccessException("Se rechazó una ruta fuera del directorio de adjuntos.");
                }

                var relativeName = Path.GetRelativePath(normalizedRoot, fullFile).Replace('\\', '/');
                if (relativeName.Split('/').Any(seg => seg == ".."))
                {
                    throw new UnauthorizedAccessException($"Ruta traversal detectada en adjunto: {relativeName}");
                }

                await tarWriter.WriteEntryAsync(fullFile, relativeName, ct);
            }
        }
    }

    private static bool IsSupportedBackupExtension(string path)
    {
        return path.EndsWith(".sql.gz", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<bool> ValidateArchiveByExtensionAsync(string path, CancellationToken ct)
    {
        if (path.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            return await ValidateTarGzipAsync(path, ct);

        if (path.EndsWith(".sql.gz", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            return await ValidateGzipAsync(path, ct);

        if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return ValidateZip(path);

        return false;
    }

    public static async Task<bool> ValidateGzipAsync(string path, CancellationToken ct = default)
    {
        try
        {
            await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            await using var gzip = new GZipStream(fs, CompressionMode.Decompress);
            var buffer = new byte[8192];
            while (await gzip.ReadAsync(buffer, ct) > 0)
            {
                // Leer todo el stream verifica cabecera, flujo deflate y CRC32 trailer
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<bool> ValidateTarGzipAsync(string path, CancellationToken ct = default)
    {
        try
        {
            await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            await using var gzip = new GZipStream(fs, CompressionMode.Decompress);
            await using var tarReader = new TarReader(gzip);
            while (await tarReader.GetNextEntryAsync(copyData: false, ct) is not null)
            {
                // Iterar entradas valida la estructura tar + gzip
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool ValidateZip(string path)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);
            _ = archive.Entries.Count;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct = default)
    {
        await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await SHA256.HashDataAsync(fs, ct);
        return Convert.ToHexStringLower(hash);
    }

    private static void CleanupTempFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // Ignorar error al limpiar temporal
            }
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }

    private static BackupSnapshotDto ToDto(BackupSnapshot b) => new()
    {
        Id = b.Id,
        SnapshotType = b.SnapshotType,
        TriggerSource = b.TriggerSource,
        Status = b.Status,
        FileName = b.FileName,
        RelativePath = b.RelativePath,
        AttachmentsFileName = b.AttachmentsFileName,
        BackupFormat = b.BackupFormat,
        ParentSnapshotId = b.ParentSnapshotId,
        SizeBytes = b.SizeBytes,
        Sha256Checksum = b.Sha256Checksum,
        DurationMs = b.DurationMs,
        StartedAt = b.StartedAt,
        CompletedAt = b.CompletedAt,
        VerifiedAt = b.VerifiedAt,
        VerificationStatus = b.VerificationStatus,
        Notes = b.Notes,
        ErrorSummary = b.ErrorSummary,
        IsActive = b.IsActive,
        CreatedBy = b.CreatedBy,
        CreatedAt = b.CreatedAt
    };
}

internal sealed class DeleteAfterDisposeStream(string path) : Stream
{
    private readonly FileStream _inner = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _inner.Length;
    public override long Position { get => _inner.Position; set => _inner.Position = value; }
    public override void Flush() => _inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _inner.ReadAsync(buffer, cancellationToken);
    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
            try { File.Delete(path); } catch { }
        }
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();
        try { File.Delete(path); } catch { }
        GC.SuppressFinalize(this);
    }
}
