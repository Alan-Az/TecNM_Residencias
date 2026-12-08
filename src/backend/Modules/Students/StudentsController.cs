using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

[ApiController]
[Authorize]
[Route("api/v1/students")]
public class StudentsController : ControllerBase
{
    private readonly IStudentService _studentService;
    private readonly ICurrentUserService _currentUser;

    public StudentsController(
        IStudentService studentService,
        ICurrentUserService currentUser)
    {
        _studentService = studentService;
        _currentUser = currentUser;
    }

    private IActionResult ToActionResult<T>(Result<T> result) =>
        result.IsSuccess
            ? Ok(result.Data)
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

    [HttpGet]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> GetAll(
        [FromQuery] PaginationQuery query,
        [FromQuery] string? status = null,
        [FromQuery] bool includeInactive = false,
        [FromQuery] bool onlyApprovedProject = false,
        [FromQuery] long? careerId = null,
        [FromQuery] bool excludeEvaluated = false,
        [FromQuery] string? assignmentStatus = null,
        [FromQuery] string? acceptanceLetterStatus = null,
        [FromQuery] string? residencyStage = null,
        [FromQuery] long? advisorId = null) =>
        ToActionResult(await _studentService.GetPagedAsync(query, status, includeInactive, onlyApprovedProject, careerId, excludeEvaluated, assignmentStatus, acceptanceLetterStatus, residencyStage, advisorId));

    [HttpGet("export")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> ExportPdf(
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        [FromQuery] bool includeInactive = false,
        [FromQuery] bool onlyApprovedProject = false,
        [FromQuery] long? careerId = null,
        [FromQuery] bool excludeEvaluated = false,
        [FromQuery] string? assignmentStatus = null,
        [FromQuery] string? acceptanceLetterStatus = null,
        [FromQuery] string? residencyStage = null,
        [FromQuery] long? advisorId = null)
    {
        var result = await _studentService.ExportPdfAsync(search, sortBy, sortDir, includeInactive, onlyApprovedProject, careerId, excludeEvaluated, assignmentStatus, acceptanceLetterStatus, residencyStage, advisorId);
        return result.IsSuccess
            ? File(result.Data!, "application/pdf", "estudiantes_tecnm.pdf")
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpGet("options")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> GetOptions() =>
        ToActionResult(await _studentService.GetOptionsAsync());

    [HttpGet("me")]
    public async Task<IActionResult> GetMe()
    {
        var result = await _studentService.GetMeAsync(_currentUser.UserId);
        return result.IsSuccess
            ? Ok(result.Data)
            : StatusCode(result.StatusCode ?? 404, new { message = result.ErrorMessage });
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator,advisor,asesor")]
    public async Task<IActionResult> GetById(long id) =>
        ToActionResult(await _studentService.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead")]
    public async Task<IActionResult> Create([FromBody] CreateStudentDto dto)
    {
        var result = await _studentService.CreateAsync(dto);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result.Data)
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateStudentDto dto) =>
        ToActionResult(await _studentService.UpdateAsync(id, dto));

    [HttpPut("{id}/advisor")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,jefecarrera,careerhead,coordinator,coordinadora")]
    public async Task<IActionResult> AssignAdvisor(long id, [FromBody] AssignAdvisorDto dto) =>
        ToActionResult(await _studentService.AssignAdvisorAsync(id, dto.AdvisorId));

    [HttpDelete("{id}/advisor")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,jefecarrera,careerhead,coordinator,coordinadora")]
    public async Task<IActionResult> UnassignAdvisor(long id) =>
        ToActionResult(await _studentService.UnassignAdvisorAsync(id));

    [HttpPost("batch-assign-advisor")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,jefecarrera,careerhead,coordinator,coordinadora")]
    public async Task<IActionResult> BatchAssignAdvisor([FromBody] BatchAssignAdvisorDto dto)
    {
        var result = await _studentService.BatchAssignAdvisorAsync(dto.AdvisorId, dto.StudentIds);
        return result.IsSuccess
            ? Ok(new { count = result.Data, message = $"{result.Data} estudiantes asignados correctamente." })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director")]
    public async Task<IActionResult> SoftDelete(long id)
    {
        var result = await _studentService.SoftDeleteAsync(id, _currentUser.UserId);
        return result.IsSuccess
            ? Ok(new { message = "Estudiante desactivado correctamente" })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpPatch("{id}/activate")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director")]
    public async Task<IActionResult> Activate(long id)
    {
        var result = await _studentService.ReactivateAsync(id);
        return result.IsSuccess
            ? Ok(new { message = "Estudiante reactivado correctamente" })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpPost("import-excel")]
    [TecNM.Residency.Auth.RequirePermission("students.import.excel")]
    public async Task<IActionResult> ImportExcel(IFormFile file) =>
        ToActionResult(await _studentService.ImportExcelAsync(file));

    [HttpPost("presentation-letters/mass-send")]
    [Authorize(Roles = "admin,vinculacion")]
    public async Task<IActionResult> MassSendPresentationLetters()
    {
        var result = await _studentService.SendMassPresentationLettersAsync();
        if (!result.IsSuccess)
            return StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });

        return Ok(new { sentCount = result.Data, message = result.Data == 0 ? "No hay cartas de presentación pendientes por enviar." : $"Se encoló el envío de cartas de presentación para {result.Data} alumno(s) nuevos." });
    }

    [HttpPost("{id:long}/presentation-letter/send")]
    [Authorize(Roles = "admin,vinculacion")]
    public async Task<IActionResult> SendPresentationLetter(long id)
    {
        var result = await _studentService.SendPresentationLetterAsync(id);
        return result.IsSuccess
            ? Ok(new { message = "Carta de presentación encolada para envío exitosamente." })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpGet("{id:long}/presentation-letter/pdf")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,director,student,coordinadora,coordinator,jefecarrera,careerhead")]
    public async Task<IActionResult> DownloadPresentationLetterPdf(long id)
    {
        var result = await _studentService.GetPresentationLetterPdfAsync(id);
        return result.IsSuccess
            ? File(result.Data!, "application/pdf", $"Carta_Presentacion_{id}.pdf")
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpGet("import/template")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,jefecarrera,careerhead")]
    public async Task<IActionResult> DownloadExcelTemplate()
    {
        var bytes = await _studentService.GetExcelTemplateAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Plantilla_Alumnos.xlsx");
    }

    [HttpPatch("{id}/block")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Block(long id, [FromBody] BlockStudentDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto?.Reason))
            return BadRequest(new { message = "La razón del bloqueo es obligatoria." });

        var result = await _studentService.BlockStudentAsync(id, dto.Reason);
        return result.IsSuccess
            ? Ok(new { message = "Estudiante bloqueado correctamente" })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpPatch("{id}/unblock")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Unblock(long id)
    {
        var result = await _studentService.UnblockStudentAsync(id);
        return result.IsSuccess
            ? Ok(new { message = "Estudiante desbloqueado correctamente" })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpPost("{id}/sync-requirements")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> SyncRequirements(long id, [FromServices] IExternalRequirementsService externalRequirements, CancellationToken ct) =>
        ToActionResult(await externalRequirements.SyncStudentRequirementsAsync(id, ct));

    [HttpGet("{id}/blocks")]
    [Authorize(Roles = "admin,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> GetBlockHistory(long id) =>
        ToActionResult(await _studentService.GetBlockHistoryAsync(id));

    [HttpGet("me/document-deadlines")]
    [Authorize]
    public async Task<IActionResult> GetMyDocumentDeadlines() =>
        ToActionResult(await _studentService.GetMyDocumentDeadlinesAsync(_currentUser.UserId));

    [HttpGet("{id}/document-deadlines")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> GetDocumentDeadlines(long id) =>
        ToActionResult(await _studentService.GetStudentDocumentDeadlinesAsync(id));

    [HttpPatch("{id}/document-deadlines")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator")]
    public async Task<IActionResult> UpdateDocumentDeadlines(long id, [FromBody] UpdateStudentDocumentDeadlinesDto dto) =>
        ToActionResult(await _studentService.UpdateStudentDocumentDeadlinesAsync(id, dto));

    [HttpGet("document-deadlines/global")]
    [Authorize]
    public async Task<IActionResult> GetGlobalDocumentDeadlines()
    {
        var result = await _studentService.GetGlobalDocumentDeadlinesAsync();
        return Ok(result.Data);
    }

    [HttpPut("document-deadlines/global")]
    [Authorize(Roles = "admin,coordinator,coordinadora,jefecarrera,careerhead,departmenthead,director")]
    public async Task<IActionResult> UpdateGlobalDocumentDeadlines([FromBody] GlobalDocumentDeadlinesDto dto)
    {
        var result = await _studentService.UpdateGlobalDocumentDeadlinesAsync(dto, _currentUser.UserId);
        return result.IsSuccess
            ? Ok(new { message = "Fechas límite globales actualizadas exitosamente." })
            : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    [HttpGet("{id}/format-documents")]
    [Authorize(Roles = "admin,vinculacion,departmenthead,academic,academico,director,jefecarrera,careerhead,coordinadora,coordinator,advisor")]
    public async Task<IActionResult> GetStudentFormatDocuments(long id) =>
        ToActionResult(await _studentService.GetStudentFormatDocumentsAsync(id));
}

public class BlockStudentDto
{
    public string Reason { get; set; } = string.Empty;
}

public class BatchAssignAdvisorDto
{
    public long AdvisorId { get; set; }
    public List<long> StudentIds { get; set; } = new();
}
