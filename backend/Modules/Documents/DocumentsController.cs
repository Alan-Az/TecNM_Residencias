using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using TecNM.Residency.Common;

namespace TecNM.Residency.Documents;

[ApiController]
[Authorize]
[Route("api/v1/documents")]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentService _documentService;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public DocumentsController(
        IDocumentService documentService,
        IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        _documentService = documentService;
        _environment = environment;
        _configuration = configuration;
    }

    private string UploadsRootPath =>
        Path.GetFullPath(Path.Combine(_environment.ContentRootPath, _configuration["Uploads:Path"] ?? "uploads"));

    /// <summary>
    /// Subir expediente o evidencia digital en PDF (máx 5MB)
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload([FromForm] UploadDocumentDto dto)
    {
        try
        {
            var result = await _documentService.UploadDocumentAsync(dto, UploadsRootPath);
            return CreatedAtAction(nameof(GetByProject), new { projectId = result.ProjectId }, result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Listar documentos cargados por query param de proyecto
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] long? projectId, [FromQuery] PaginationQuery query, [FromQuery] bool includeInactive = false)
    {
        if (!projectId.HasValue)
            return BadRequest(new { message = "El parámetro projectId es requerido." });

        var result = await _documentService.GetByProjectPagedAsync(projectId.Value, query, includeInactive);
        return result.IsSuccess ? Ok(result.Data) : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    /// <summary>
    /// Listar documentos cargados por ID de proyecto
    /// </summary>
    [HttpGet("project/{projectId}")]
    public async Task<IActionResult> GetByProject(long projectId, [FromQuery] PaginationQuery query, [FromQuery] bool includeInactive = false)
    {
        var result = await _documentService.GetByProjectPagedAsync(projectId, query, includeInactive);
        return result.IsSuccess ? Ok(result.Data) : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    /// <summary>
    /// Descargar archivo físico del documento
    /// </summary>
    [HttpGet("{id}/download")]
    public async Task<IActionResult> Download(long id)
    {
        try
        {
            var (fileBytes, contentType, fileName) = await _documentService.DownloadDocumentAsync(id, UploadsRootPath);
            return File(fileBytes, contentType, fileName);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Visualizar archivo físico del documento en línea (inline stream sin forzar descarga)
    /// </summary>
    [HttpGet("{id}/view")]
    public async Task<IActionResult> ViewFile(long id)
    {
        try
        {
            var (fileBytes, contentType, fileName) = await _documentService.DownloadDocumentAsync(id, UploadsRootPath);

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var resolvedContentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".doc" => "application/msword",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => string.IsNullOrWhiteSpace(contentType) || contentType == "application/octet-stream"
                    ? "application/pdf"
                    : contentType
            };

            var cd = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("inline");
            cd.SetHttpFileName(fileName);
            Response.Headers.ContentDisposition = cd.ToString();
            return File(fileBytes, resolvedContentType);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Actualizar estado de aprobación del documento
    /// </summary>
    [HttpPatch("{id}/status")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,advisor,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<ActionResult<DocumentResponseDto>> UpdateStatus(long id, [FromBody] UpdateDocumentStatusDto dto)
    {
        try
        {
            var result = await _documentService.UpdateStatusAsync(id, dto);
            if (result == null)
                return NotFound(new { message = $"Documento con ID {id} no encontrado." });

            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Desactivación lógica (Soft Delete)
    /// </summary>
    [HttpDelete("{id}")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,advisor,jefecarrera,careerhead")]
    public async Task<IActionResult> SoftDelete(long id)
    {
        try
        {
            var success = await _documentService.SoftDeleteAsync(id);
            return success
                ? NoContent()
                : NotFound(new { message = $"Documento con ID {id} no encontrado o ya inactivo." });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Reactivación de documento desactivado
    /// </summary>
    [HttpPatch("{id}/activate")]
    [Authorize(Roles = "admin,departmenthead,academic,academico")]
    public async Task<IActionResult> Activate(long id)
    {
        var success = await _documentService.ActivateAsync(id);
        return success
            ? Ok(new { message = "Documento reactivado exitosamente." })
            : NotFound(new { message = $"Documento con ID {id} no encontrado o ya activo." });
    }

    /// <summary>
    /// Lista de alumnos con proyecto activo que no han subido su carta de aceptación
    /// </summary>
    [HttpGet("pending-acceptance")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator,advisor")]
    public async Task<IActionResult> GetPendingAcceptanceLetters([FromQuery] long? careerId = null)
    {
        var result = await _documentService.GetPendingAcceptanceLettersAsync(careerId);
        return Ok(result);
    }

    /// <summary>
    /// Matriz consolidada de expedientes digitales con filtros y paginación
    /// </summary>
    [HttpGet("matrix")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator,advisor")]
    public async Task<IActionResult> GetDocumentMatrix([FromQuery] PaginationQuery query, [FromQuery] long? careerId = null, [FromQuery] string? completionStatus = null, [FromQuery] long? advisorId = null)
    {
        var result = await _documentService.GetDocumentMatrixAsync(query, careerId, completionStatus, advisorId);
        return Ok(result);
    }

    /// <summary>
    /// Exporta la matriz completa de expedientes digitales a Excel (.xlsx) respetando filtros
    /// </summary>
    [HttpGet("matrix/export")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator,advisor")]
    public async Task<IActionResult> ExportDocumentMatrixExcel([FromQuery] string? search = null, [FromQuery] long? careerId = null, [FromQuery] string? completionStatus = null, [FromQuery] long? advisorId = null)
    {
        var result = await _documentService.ExportDocumentMatrixExcelAsync(search, careerId, completionStatus, advisorId);
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, result.ErrorMessage);

        var fileName = $"expedientes_digitales_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
        return File(result.Data!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    /// <summary>
    /// Consulta el checklist de documentos faltantes y entregados para un residente (vista de asesor)
    /// </summary>
    [HttpGet("project/{projectId:long}/missing-checklist")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator,advisor")]
    public async Task<IActionResult> GetMissingDocumentsChecklist(long projectId)
    {
        var result = await _documentService.GetMissingDocumentsChecklistAsync(projectId);
        return result.IsSuccess ? Ok(result.Data) : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }
}
