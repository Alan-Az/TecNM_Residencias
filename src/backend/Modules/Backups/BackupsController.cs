using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecNM.Residency.Common;

namespace TecNM.Residency.Backups;

[ApiController]
[Authorize(Roles = "admin")]
[Route("api/v1/admin/backups")]
public class BackupsController : ControllerBase
{
    private readonly IBackupService _backupService;

    public BackupsController(IBackupService backupService)
    {
        _backupService = backupService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] PaginationQuery query,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var result = await _backupService.GetPagedAsync(query, includeInactive, ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(result.Data);
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken ct = default)
    {
        var result = await _backupService.GetSummaryAsync(ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(result.Data);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateBackupRequestDto request,
        CancellationToken ct = default)
    {
        var result = await _backupService.CreateManualBackupAsync(request, ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(result.Data);
    }

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(CancellationToken ct = default)
    {
        var result = await _backupService.SyncDiskBackupsAsync(ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(result.Data);
    }

    [HttpPost("{id:long}/verify")]
    public async Task<IActionResult> Verify(long id, CancellationToken ct = default)
    {
        var result = await _backupService.VerifySnapshotAsync(id, ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(result.Data);
    }

    [HttpGet("{id:long}/download")]
    public async Task<IActionResult> Download(long id, CancellationToken ct = default)
    {
        var result = await _backupService.OpenDownloadStreamAsync(id, ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        var (stream, contentType, fileName) = result.Data;
        return File(stream, contentType, fileName, enableRangeProcessing: true);
    }

    [HttpGet("{id:long}/chain-download")]
    public async Task<IActionResult> DownloadChain(long id, CancellationToken ct = default)
    {
        var result = await _backupService.OpenBackupChainDownloadStreamAsync(id, ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        var (stream, contentType, fileName) = result.Data;
        return File(stream, contentType, fileName, enableRangeProcessing: true);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> SoftDelete(long id, CancellationToken ct = default)
    {
        var result = await _backupService.SoftDeleteSnapshotAsync(id, ct);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(new { message = "Respaldo dado de baja correctamente." });
    }
}
