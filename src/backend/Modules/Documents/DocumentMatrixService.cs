using System.Data;
using MiniExcelLibs;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Projects;

namespace TecNM.Residency.Documents;

public interface IDocumentMatrixService
{
    Task<List<PendingAcceptanceDto>> GetPendingAcceptanceLettersAsync(long? careerId = null);
    Task<PaginatedResult<DocumentMatrixItemDto>> GetDocumentMatrixAsync(PaginationQuery query, long? careerId = null, string? completionStatus = null, long? advisorId = null);
    Task<Result<byte[]>> ExportDocumentMatrixExcelAsync(string? search = null, long? careerId = null, string? completionStatus = null, long? advisorId = null);
}

public class DocumentMatrixService : IDocumentMatrixService
{
    private readonly IDocumentRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public DocumentMatrixService(IDocumentRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<PendingAcceptanceDto>> GetPendingAcceptanceLettersAsync(long? careerId = null)
    {
        careerId = ResolveScopedCareerId(careerId);
        var filterAdvisorId = await ResolveScopedAdvisorIdAsync(null);

        var acceptedProjectIds = await _repository.GetAcceptedProjectIdsAsync();
        var pendingProjects = await _repository.GetPendingAcceptanceProjectsAsync(careerId, filterAdvisorId, acceptedProjectIds);
        var careers = await _repository.GetCareersMapAsync();

        return pendingProjects.Select(p => new PendingAcceptanceDto
        {
            StudentId = p.StudentId,
            StudentControlNumber = p.Student?.ControlNumber ?? string.Empty,
            StudentName = $"{p.Student?.FirstName} {p.Student?.LastName} {p.Student?.LastName2}".Trim(),
            CareerId = p.Student?.CareerId ?? 0,
            CareerName = p.Student != null && careers.TryGetValue(p.Student.CareerId, out var cName) ? cName : "Carrera",
            ProjectId = p.Id,
            ProjectTitle = p.Title,
            CompanyName = p.Company?.Name,
            ProjectStatus = p.Status.ToString(),
            HasAcceptanceLetter = false,
            StatusLabel = "Sin carta de aceptación",
            AdvisorId = p.AdvisorId ?? p.Student?.AdvisorId,
            AdvisorName = p.Advisor?.FullName ?? p.Student?.Advisor?.FullName,
            ProjectCreatedAt = p.CreatedAt
        }).ToList();
    }

    public async Task<PaginatedResult<DocumentMatrixItemDto>> GetDocumentMatrixAsync(PaginationQuery query, long? careerId = null, string? completionStatus = null, long? advisorId = null)
    {
        var matrixItems = await BuildDocumentMatrixItemsAsync(query.Search, careerId, completionStatus, advisorId);
        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var pagedItems = matrixItems.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

        return PaginatedResult<DocumentMatrixItemDto>.Create(pagedItems, matrixItems.Count, pageNumber, pageSize);
    }

    public async Task<Result<byte[]>> ExportDocumentMatrixExcelAsync(string? search = null, long? careerId = null, string? completionStatus = null, long? advisorId = null)
    {
        var items = await BuildDocumentMatrixItemsAsync(search, careerId, completionStatus, advisorId);

        var table = new DataTable("Expedientes");
        table.Columns.Add("No. Control", typeof(string));
        table.Columns.Add("Estudiante", typeof(string));
        table.Columns.Add("Carrera", typeof(string));
        table.Columns.Add("Asesor Asignado", typeof(string));
        table.Columns.Add("Anteproyecto", typeof(string));
        table.Columns.Add("Empresa", typeof(string));
        table.Columns.Add("Solicitud (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Carta Aceptación (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Dictamen (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Liberación (1=Entregado, 0=Faltante)", typeof(int));
        table.Columns.Add("Total Entregados", typeof(int));
        table.Columns.Add("Estatus Expediente", typeof(string));
        table.Columns.Add("Avance", typeof(string));

        foreach (var item in items)
        {
            table.Rows.Add(
                item.StudentControlNumber,
                item.StudentName,
                item.CareerName,
                item.AdvisorName ?? "Sin Asignar",
                item.ProjectTitle,
                item.CompanyName ?? "—",
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("solicitud") ? 1 : 0),
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("carta_aceptacion") ? 1 : 0),
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("dictamen") ? 1 : 0),
                item.IsAccreditation ? 1 : (item.Documents.ContainsKey("libranza") ? 1 : 0),
                item.UploadedCount,
                item.IsCompleted ? (item.IsAccreditation ? "Acreditado (InnovaTec)" : "Completado") : "Incompleto",
                $"{item.UploadedCount}/{item.RequiredCount}"
            );
        }

        var legendTable = new DataTable("Leyenda");
        legendTable.Columns.Add("Columna / Concepto", typeof(string));
        legendTable.Columns.Add("Valor", typeof(string));
        legendTable.Columns.Add("Significado / Descripción", typeof(string));
        legendTable.Rows.Add("Solicitud, Carta Aceptación, Dictamen, Liberación", "1", "Documento entregado y registrado en sistema");
        legendTable.Rows.Add("Solicitud, Carta Aceptación, Dictamen, Liberación", "0", "Documento faltante / pendiente de entrega");
        legendTable.Rows.Add("Total Entregados", "0 a 4", "Suma numérica de documentos entregados (permite conteo/fórmulas directas)");
        legendTable.Rows.Add("Estatus Expediente", "Completado", "Expediente con 4 de 4 documentos entregados");
        legendTable.Rows.Add("Estatus Expediente", "Incompleto", "Expediente con documentos pendientes (< 4)");

        var sheets = new Dictionary<string, object>
        {
            ["Expedientes"] = table,
            ["Leyenda_Simbologia"] = legendTable
        };

        using var ms = new MemoryStream();
        MiniExcel.SaveAs(ms, sheets);
        return Result<byte[]>.Success(ms.ToArray());
    }

    private long? ResolveScopedCareerId(long? careerId)
    {
        if (_currentUser.Role == UserRole.CareerHead && _currentUser.CareerId.HasValue)
            return _currentUser.CareerId;

        if (_currentUser.Role == UserRole.Coordinator)
        {
            if (careerId.HasValue && _currentUser.CareerIds.Contains(careerId.Value))
                return careerId;
            if (_currentUser.CareerIds.Count > 0)
                return _currentUser.CareerIds.FirstOrDefault();
        }

        return careerId;
    }

    private async Task<long?> ResolveScopedAdvisorIdAsync(long? advisorId)
    {
        if (_currentUser.Role != UserRole.Advisor) return advisorId;
        var adv = await _repository.GetActiveAdvisorByEmailAsync(_currentUser.Email ?? string.Empty);
        return adv?.Id ?? advisorId;
    }

    private async Task<List<DocumentMatrixItemDto>> BuildDocumentMatrixItemsAsync(string? search, long? careerId, string? completionStatus, long? advisorId)
    {
        careerId = ResolveScopedCareerId(careerId);
        var effectiveAdvisorId = await ResolveScopedAdvisorIdAsync(advisorId);

        var coreTypes = new[] { DocumentType.Solicitud, DocumentType.CartaAceptacion, DocumentType.Dictamen, DocumentType.Libranza };
        var allMatchingProjects = await _repository.GetProjectsForMatrixAsync(search, careerId, effectiveAdvisorId);
        var docs = await _repository.GetActiveDocumentsByProjectIdsForMatrixAsync(allMatchingProjects.Select(p => p.Id).ToList());
        var docsByProject = docs.GroupBy(d => d.ProjectId).ToDictionary(g => g.Key, g => g.ToList());
        var careers = await _repository.GetCareersMapAsync();

        var matrixItems = new List<DocumentMatrixItemDto>();

        foreach (var p in allMatchingProjects)
        {
            var pDocs = docsByProject.GetValueOrDefault(p.Id, new List<Document>());
            var docMap = new Dictionary<string, DocumentFileSummaryDto>();
            foreach (var d in pDocs)
            {
                var docTypeKey = d.DocumentType.ToLowerInvariant();
                if (docTypeKey == DocumentType.CartaAprobacion) docTypeKey = DocumentType.CartaAceptacion;

                docMap[docTypeKey] = new DocumentFileSummaryDto
                {
                    Id = d.Id,
                    DocumentType = d.DocumentType,
                    FileName = d.FileName,
                    Status = d.Status,
                    UploadedAt = d.UploadedAt
                };
            }

            bool hasActiveSubmittedProposal = p.DeletedAt == null &&
                                              p.Status != ProjectStatus.Cancelled &&
                                              p.Status != ProjectStatus.Draft;
            if (hasActiveSubmittedProposal && !docMap.ContainsKey(DocumentType.Solicitud.ToLowerInvariant()))
            {
                docMap[DocumentType.Solicitud.ToLowerInvariant()] = new DocumentFileSummaryDto
                {
                    Id = 0,
                    DocumentType = DocumentType.Solicitud,
                    FileName = $"Solicitud_Anteproyecto_{p.Id}.pdf",
                    Status = DocumentStatus.Approved,
                    UploadedAt = p.CreatedAt
                };
            }

            bool isAccreditation = p.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";
            int requiredCount = coreTypes.Length;
            int uploadedCount = coreTypes.Count(t =>
                t.Equals(DocumentType.CartaAceptacion, StringComparison.OrdinalIgnoreCase)
                    ? docMap.ContainsKey(DocumentType.CartaAceptacion.ToLowerInvariant()) ||
                      docMap.ContainsKey(DocumentType.ConstanciaAcreditacion.ToLowerInvariant())
                    : docMap.ContainsKey(t.ToLowerInvariant()));
            bool isCompleted = uploadedCount >= requiredCount;

            if (!string.IsNullOrWhiteSpace(completionStatus))
            {
                if (completionStatus.Equals("completed", StringComparison.OrdinalIgnoreCase) && !isCompleted) continue;
                if (completionStatus.Equals("incomplete", StringComparison.OrdinalIgnoreCase) && isCompleted) continue;
            }

            matrixItems.Add(new DocumentMatrixItemDto
            {
                ProjectId = p.Id,
                StudentId = p.StudentId,
                StudentControlNumber = p.Student?.ControlNumber ?? string.Empty,
                StudentName = $"{p.Student?.FirstName} {p.Student?.LastName} {p.Student?.LastName2}".Trim(),
                CareerId = p.Student?.CareerId ?? 0,
                CareerName = p.Student != null && careers.TryGetValue(p.Student.CareerId, out var cn) ? cn : "Carrera",
                ProjectTitle = p.Title,
                CompanyName = p.Company?.Name,
                ProjectStatus = p.Status.ToString(),
                AdvisorId = p.AdvisorId ?? p.Student?.AdvisorId,
                AdvisorName = p.Advisor?.FullName ?? p.Student?.Advisor?.FullName,
                Documents = docMap,
                UploadedCount = uploadedCount,
                RequiredCount = requiredCount,
                IsCompleted = isCompleted,
                IsAccreditation = isAccreditation,
                ProjectType = p.ProjectType
            });
        }

        return matrixItems;
    }
}
