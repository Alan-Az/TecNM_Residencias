using System.Collections.Concurrent;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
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
                "Tipo de respaldo inválido. Valores permitidos: full_db, attachments, full_snapshot.",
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
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var tempFiles = new List<string>();

            try
            {
                string primaryFileName;
                string primaryFinalPath;
                string? attachmentsFileName = null;
                long totalSize = 0;

                if (snapshotType is "full_db" or "full_snapshot")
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
            .Where(b => b.IsActive)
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
