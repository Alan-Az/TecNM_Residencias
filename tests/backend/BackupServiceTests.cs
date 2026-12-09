using System.IO.Compression;
using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TecNM.Residency.Auth;
using TecNM.Residency.Backups;
using TecNM.Residency.Common;
using Xunit;

namespace TecNM.Residency.Tests;

public class BackupServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _backupsDir;
    private readonly string _uploadsDir;
    private readonly string _dbName;

    public BackupServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"tecnm_backup_tests_{Guid.NewGuid():N}");
        _backupsDir = Path.Combine(_tempRoot, "backups");
        _uploadsDir = Path.Combine(_tempRoot, "uploads");
        Directory.CreateDirectory(_backupsDir);
        Directory.CreateDirectory(_uploadsDir);
        _dbName = $"backups_test_{Guid.NewGuid():N}";
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, recursive: true);
        }
        catch
        {
            // Ignorar limpieza en caso de bloqueo transitorio
        }
    }

    private sealed class FakeHostEnvironment(string contentRoot) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "TecNM.Residency.Tests";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public long UserId => 1;
        public long? AdvisorId => null;
        public long? CareerId => null;
        public IReadOnlyList<long> CareerIds => [];
        public string? Email => "admin@monclova.tecnm.mx";
        public UserRole? Role => UserRole.Admin;
        public bool IsAuthenticated => true;
        public bool IsInRole(UserRole role) => role == UserRole.Admin;
    }

    private sealed class FakePgDumpRunner : IBackupProcessRunner
    {
        private readonly Func<string, CancellationToken, Task<(int, string)>>? _handler;

        public FakePgDumpRunner(Func<string, CancellationToken, Task<(int, string)>>? handler = null)
        {
            _handler = handler;
        }

        public async Task<(int ExitCode, string ErrorOutput)> RunPgDumpToGzipAsync(
            string host,
            string port,
            string database,
            string username,
            string password,
            string outputGzipPath,
            CancellationToken ct = default)
        {
            if (_handler is not null)
                return await _handler(outputGzipPath, ct);

            await using var fs = new FileStream(outputGzipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await using var gzip = new GZipStream(fs, CompressionLevel.Optimal);
            var sql = Encoding.UTF8.GetBytes("-- PostgreSQL database dump\nSELECT 1;\n");
            await gzip.WriteAsync(sql, ct);
            return (0, string.Empty);
        }

        public async Task<(int ExitCode, string ErrorOutput)> RunPgBaseBackupAsync(
            string host,
            string port,
            string username,
            string password,
            string outputDirectory,
            string? incrementalManifestPath,
            CancellationToken ct = default)
        {
            if (incrementalManifestPath is not null && !File.Exists(incrementalManifestPath))
                return (-1, "No existe el manifiesto padre.");
            Directory.CreateDirectory(outputDirectory);
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "backup_manifest"), $"manifest-{Guid.NewGuid():N}", ct);
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "PG_VERSION"), "19", ct);
            return (0, string.Empty);
        }

        public Task<(int ExitCode, string ErrorOutput)> RunPgVerifyBackupAsync(
            string backupDirectory,
            CancellationToken ct = default) =>
            Task.FromResult(File.Exists(Path.Combine(backupDirectory, "backup_manifest"))
                ? (0, string.Empty)
                : (1, "Falta backup_manifest."));

        public Task<string?> CheckPhysicalBackupReadinessAsync(
            string host,
            string port,
            string database,
            string username,
            string password,
            CancellationToken ct = default) => Task.FromResult<string?>(null);
    }

    private (AppDbContext Db, AppReadDbContext ReadDb, BackupService Service) CreateService(IBackupProcessRunner? runner = null)
    {
        var writeOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(_dbName)
            .Options;

        var readOptions = new DbContextOptionsBuilder<AppReadDbContext>()
            .UseInMemoryDatabase(_dbName)
            .Options;

        var db = new AppDbContext(writeOptions, new FakeCurrentUser());
        var readDb = new AppReadDbContext(readOptions);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Backups:Directory"] = _backupsDir,
                ["Uploads:Path"] = _uploadsDir,
                ["Backups:Host"] = "localhost",
                ["Backups:Port"] = "5432",
                ["Backups:Database"] = "postgre_recidencias",
                ["Backups:Username"] = "residency_user",
                ["Backups:Password"] = "secret"
            })
            .Build();

        var service = new BackupService(
            db,
            readDb,
            config,
            new FakeHostEnvironment(_tempRoot),
            runner ?? new FakePgDumpRunner(),
            NullLogger<BackupService>.Instance);

        return (db, readDb, service);
    }

    [Fact]
    public void BackupsController_EnforcesAdminOnlyAuthorization()
    {
        var controllerType = typeof(BackupsController);
        var authorizeAttr = controllerType.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorizeAttr);
        Assert.Equal("admin", authorizeAttr!.Roles);

        var methods = controllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotEmpty(methods);

        foreach (var method in methods)
        {
            Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        }
    }

    [Fact]
    public async Task CreateManualBackupAsync_Returns409Conflict_WhenAnotherBackupIsRunningInDb()
    {
        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        db.BackupSnapshots.Add(new BackupSnapshot
        {
            SnapshotType = "full_db",
            TriggerSource = "manual",
            Status = "running",
            StartedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await service.CreateManualBackupAsync(new CreateBackupRequestDto { SnapshotType = "full_db" });

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task CreateManualBackupAsync_RejectsIncrementalWithoutPhysicalFullBaseline()
    {
        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        var result = await service.CreateManualBackupAsync(new CreateBackupRequestDto { SnapshotType = "incremental" });

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
        Assert.Contains("respaldo completo", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SoftDeleteSnapshotAsync_ProtectsBackupRequiredByCompletedIncremental()
    {
        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        var full = new BackupSnapshot
        {
            SnapshotType = "full_system",
            BackupFormat = "pg_physical_v1",
            Status = "completed",
            FileName = "full.tar.gz",
            RelativePath = "full.tar.gz",
            StartedAt = DateTime.UtcNow
        };
        db.BackupSnapshots.Add(full);
        await db.SaveChangesAsync();
        db.BackupSnapshots.Add(new BackupSnapshot
        {
            SnapshotType = "incremental",
            BackupFormat = "pg_physical_v1",
            ParentSnapshotId = full.Id,
            Status = "completed",
            FileName = "incremental.tar.gz",
            RelativePath = "incremental.tar.gz",
            StartedAt = DateTime.UtcNow.AddMinutes(1)
        });
        await db.SaveChangesAsync();

        var result = await service.SoftDeleteSnapshotAsync(full.Id);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
        Assert.True(full.IsActive);
    }

    [Fact]
    public async Task CreateManualBackupAsync_CreatesAndDownloadsPhysicalIncrementalChain()
    {
        Directory.CreateDirectory(_uploadsDir);
        var existingPath = Path.Combine(_uploadsDir, "expediente.txt");
        var deletedPath = Path.Combine(_uploadsDir, "anterior.txt");
        await File.WriteAllTextAsync(existingPath, "versión completa");
        await File.WriteAllTextAsync(deletedPath, "se eliminará");

        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        var full = await service.CreateManualBackupAsync(new CreateBackupRequestDto { SnapshotType = "full_system" });
        Assert.True(full.IsSuccess);
        Assert.Equal("pg_physical_v1", full.Data!.BackupFormat);
        Assert.Null(full.Data.ParentSnapshotId);

        await File.WriteAllTextAsync(existingPath, "versión incremental");
        await File.WriteAllTextAsync(Path.Combine(_uploadsDir, "nuevo.txt"), "archivo nuevo");
        File.Delete(deletedPath);
        var incremental = await service.CreateManualBackupAsync(new CreateBackupRequestDto { SnapshotType = "incremental" });

        Assert.True(incremental.IsSuccess);
        Assert.Equal(full.Data.Id, incremental.Data!.ParentSnapshotId);
        Assert.Equal("incremental", incremental.Data.SnapshotType);

        var verification = await service.VerifySnapshotAsync(incremental.Data.Id);
        Assert.True(verification.IsSuccess);
        Assert.True(verification.Data!.IsValid);

        var chainResult = await service.OpenBackupChainDownloadStreamAsync(incremental.Data.Id);
        Assert.True(chainResult.IsSuccess);
        await using var chainStream = chainResult.Data.Stream;
        using var chainArchive = new ZipArchive(chainStream, ZipArchiveMode.Read, leaveOpen: true);
        Assert.Contains(chainArchive.Entries, entry => entry.FullName.Contains("backup_system_full_", StringComparison.Ordinal));
        Assert.Contains(chainArchive.Entries, entry => entry.FullName.Contains("backup_system_incremental_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CreateManualBackupAsync_Returns409Conflict_OnConcurrentExecution()
    {
        var startedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var runner = new FakePgDumpRunner(async (outputPath, ct) =>
        {
            startedTcs.TrySetResult();
            await releaseTcs.Task.WaitAsync(ct);

            await using var fs = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await using var gzip = new GZipStream(fs, CompressionLevel.Optimal);
            await gzip.WriteAsync(Encoding.UTF8.GetBytes("SELECT 1;\n"), ct);
            return (0, string.Empty);
        });

        var (db1, readDb1, service1) = CreateService(runner);
        var (db2, readDb2, service2) = CreateService(runner);
        await using var _1 = db1;
        await using var _2 = readDb1;
        await using var _3 = db2;
        await using var _4 = readDb2;

        var firstTask = service1.CreateManualBackupAsync(new CreateBackupRequestDto { SnapshotType = "full_db" });
        await startedTcs.Task;

        var secondResult = await service2.CreateManualBackupAsync(new CreateBackupRequestDto { SnapshotType = "full_db" });
        Assert.False(secondResult.IsSuccess);
        Assert.Equal(409, secondResult.StatusCode);

        releaseTcs.SetResult();
        var firstResult = await firstTask;
        Assert.True(firstResult.IsSuccess);
        Assert.Equal("completed", firstResult.Data!.Status);
    }

    [Fact]
    public async Task VerifySnapshotAsync_DetectsValidTamperedAndMissingFiles()
    {
        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        var createResult = await service.CreateManualBackupAsync(new CreateBackupRequestDto
        {
            SnapshotType = "full_db",
            Notes = "Respaldo de prueba"
        });

        Assert.True(createResult.IsSuccess);
        var snapshot = createResult.Data!;
        Assert.Equal("completed", snapshot.Status);
        Assert.NotNull(snapshot.Sha256Checksum);
        Assert.Equal(64, snapshot.Sha256Checksum!.Length);

        // 1. Verificación íntegra
        var validResult = await service.VerifySnapshotAsync(snapshot.Id);
        Assert.True(validResult.IsSuccess);
        Assert.True(validResult.Data!.IsValid);
        Assert.True(validResult.Data.ChecksumMatches);
        Assert.Equal("valid", validResult.Data.VerificationStatus);

        // 2. Alterar archivo en disco para provocar fallo de checksum
        var fullPath = Path.Combine(_backupsDir, snapshot.FileName!);
        await File.WriteAllBytesAsync(fullPath, Encoding.UTF8.GetBytes("corrupted-content"));

        var tamperedResult = await service.VerifySnapshotAsync(snapshot.Id);
        Assert.True(tamperedResult.IsSuccess);
        Assert.False(tamperedResult.Data!.IsValid);
        Assert.False(tamperedResult.Data.ChecksumMatches);
        Assert.Equal("invalid", tamperedResult.Data.VerificationStatus);

        // 3. Eliminar archivo en disco para detectar ausencia
        File.Delete(fullPath);

        var missingResult = await service.VerifySnapshotAsync(snapshot.Id);
        Assert.True(missingResult.IsSuccess);
        Assert.False(missingResult.Data!.FileExists);
        Assert.False(missingResult.Data.IsValid);
        Assert.Equal("missing", missingResult.Data.VerificationStatus);
    }

    [Theory]
    [InlineData("../etc/passwd")]
    [InlineData("..\\secret.sql.gz")]
    [InlineData("/etc/passwd")]
    [InlineData("sub/../../outside.sql.gz")]
    [InlineData("bad\0name.sql.gz")]
    public void ResolveSafePath_RejectsPathTraversal(string maliciousPath)
    {
        Assert.Throws<UnauthorizedAccessException>(() =>
            BackupService.ResolveSafePath(_backupsDir, maliciousPath));
    }

    [Fact]
    public async Task OpenDownloadStreamAsync_RejectsPathTraversalStoredInRecord()
    {
        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        var entity = new BackupSnapshot
        {
            SnapshotType = "full_db",
            TriggerSource = "manual",
            Status = "completed",
            FileName = "../../etc/passwd",
            RelativePath = "../../etc/passwd",
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow
        };
        db.BackupSnapshots.Add(entity);
        await db.SaveChangesAsync();

        var downloadResult = await service.OpenDownloadStreamAsync(entity.Id);
        Assert.False(downloadResult.IsSuccess);
        Assert.Equal(403, downloadResult.StatusCode);

        var verifyResult = await service.VerifySnapshotAsync(entity.Id);
        Assert.False(verifyResult.IsSuccess);
        Assert.Equal(403, verifyResult.StatusCode);
    }

    [Fact]
    public async Task CreateManualBackupAsync_Attachments_CreatesValidTarGzAndRejectsSymlinks()
    {
        await File.WriteAllTextAsync(Path.Combine(_uploadsDir, "doc.txt"), "contenido oficial");

        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        var okResult = await service.CreateManualBackupAsync(new CreateBackupRequestDto
        {
            SnapshotType = "attachments"
        });

        Assert.True(okResult.IsSuccess);
        Assert.EndsWith(".tar.gz", okResult.Data!.FileName);
        Assert.Equal("valid", okResult.Data.VerificationStatus);

        // Crear enlace simbólico en uploads y verificar rechazo
        var symlinkPath = Path.Combine(_uploadsDir, "evil_link.txt");
        try
        {
            File.CreateSymbolicLink(symlinkPath, "/etc/hostname");
        }
        catch
        {
            // En entornos sin permisos de symlink se omite la segunda aserción
            return;
        }

        var symlinkResult = await service.CreateManualBackupAsync(new CreateBackupRequestDto
        {
            SnapshotType = "attachments"
        });

        Assert.False(symlinkResult.IsSuccess);
        Assert.Equal(500, symlinkResult.StatusCode);
    }

    [Fact]
    public async Task SyncSummaryPagedAndSoftDelete_WorkEndToEnd()
    {
        var (db, readDb, service) = CreateService();
        await using var _ = db;
        await using var __ = readDb;

        // Crear un archivo .sql.gz en disco sin registro en BD y un .tmp que debe ignorarse
        var diskFile = Path.Combine(_backupsDir, "backup_manual_legacy.sql.gz");
        await using (var fs = new FileStream(diskFile, FileMode.CreateNew, FileAccess.Write))
        await using (var gzip = new GZipStream(fs, CompressionLevel.Optimal))
        {
            await gzip.WriteAsync(Encoding.UTF8.GetBytes("SELECT 42;\n"));
        }
        await File.WriteAllTextAsync(Path.Combine(_backupsDir, ".inprogress.tmp"), "ignore");

        var syncResult = await service.SyncDiskBackupsAsync();
        Assert.True(syncResult.IsSuccess);
        Assert.Equal(1, syncResult.Data!.AddedCount);

        var paged = await service.GetPagedAsync(new PaginationQuery { PageNumber = 1, PageSize = 10 });
        Assert.True(paged.IsSuccess);
        Assert.Equal(1, paged.Data!.TotalCount);

        var summary = await service.GetSummaryAsync();
        Assert.True(summary.IsSuccess);
        Assert.True(summary.Data!.RpoCompliant);
        Assert.Equal(1, summary.Data.CompletedBackupsCount);
        Assert.True(summary.Data.TotalDiskUsageBytes > 0);

        var id = paged.Data.Items.First().Id;
        var deleteResult = await service.SoftDeleteSnapshotAsync(id);
        Assert.True(deleteResult.IsSuccess);

        var afterDeletePaged = await service.GetPagedAsync(new PaginationQuery { PageNumber = 1, PageSize = 10 });
        Assert.Equal(0, afterDeletePaged.Data!.TotalCount);
    }
}
