using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace TecNM.Residency.Documents;

public interface IDocumentChecklistService
{
    Task<Result<MissingDocumentsChecklistDto>> GetMissingDocumentsChecklistAsync(long projectId);
}

public class DocumentChecklistService : IDocumentChecklistService
{
    private readonly IDocumentRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public DocumentChecklistService(IDocumentRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<Result<MissingDocumentsChecklistDto>> GetMissingDocumentsChecklistAsync(long projectId)
    {
        var project = await _repository.GetActiveProjectWithDetailsAsync(projectId);
        if (project == null)
            return Result<MissingDocumentsChecklistDto>.Failure("Anteproyecto no encontrado o inactivo.", 404);

        var resolvedAdvisorId = project.AdvisorId ?? project.Student?.AdvisorId;

        if (_currentUser.Role == UserRole.Advisor)
        {
            var adv = await _repository.GetActiveAdvisorByEmailAsync(_currentUser.Email ?? string.Empty);
            if (adv == null || resolvedAdvisorId != adv.Id)
                return Result<MissingDocumentsChecklistDto>.Failure("No autorizado: Solo puedes consultar los documentos faltantes de tus propios alumnos asesorados.", 403);
        }
        else if (_currentUser.Role == UserRole.CareerHead)
        {
            var adv = await _repository.GetActiveAdvisorByEmailAsync(_currentUser.Email ?? string.Empty);
            if (adv == null || resolvedAdvisorId != adv.Id)
                return Result<MissingDocumentsChecklistDto>.Failure("Como Jefe de Carrera, esta vista de documentos faltantes de asesor solo está disponible para tus propios alumnos asesorados.", 403);
        }
        else if (!(_currentUser.Role == UserRole.Admin || _currentUser.Role == UserRole.Academic || _currentUser.Role == UserRole.Director || _currentUser.Role == UserRole.Coordinator))
        {
            return Result<MissingDocumentsChecklistDto>.Failure("No cuenta con permisos para consultar la lista de documentos de este asesorado.", 403);
        }

        var student = project.Student;
        var activeDocs = (await _repository.GetActiveByProjectIdAsync(projectId))
            .OrderByDescending(d => d.Id)
            .ToList();

        var isAccreditation = project.ProjectType is "acreditacion_innovatec" or "acreditacion_hackatec";

        var requiredSpecs = isAccreditation
            ? new List<(string Type, string Name, string Stage, string? Prerequisite)>
            {
                (DocumentType.ConstanciaAcreditacion, "Constancia de Acreditación (InnovaTec / HackaTec)", "Inicio", null),
                (DocumentType.Dictamen, "Dictamen de Aprobación", "Dictamen", "Constancia de acreditación"),
                (DocumentType.Libranza, "Oficio de Liberación de Residencia", "Final", "Dictamen aprobado")
            }
            : new List<(string Type, string Name, string Stage, string? Prerequisite)>
            {
                (DocumentType.CartaAceptacion, "Carta de Aceptación Oficial de la Empresa", "Inicio", null),
                (DocumentType.Formato29, "Formato 29 (Primer Seguimiento / Parcial 1)", "Seguimiento", "Carta de Aceptación registrada"),
                (DocumentType.Formato29V2, "Formato 29 (Segundo Seguimiento / Parcial 2)", "Seguimiento", "Formato 29 previo aprobado"),
                (DocumentType.Formato30, "Formato 30 (Evaluación Final de Residencia)", "Cierre", "Formatos de seguimiento aprobados"),
                (DocumentType.CartaTerminacion, "Carta de Terminación emitida por la Empresa", "Cierre", "Formatos de seguimiento concluidos"),
                (DocumentType.ProyectoFinal, "Reporte de Proyecto Final de Residencia", "Cierre", "Formatos de seguimiento y Carta de Terminación")
            };

        var uploadedSummaries = activeDocs.Select(doc => new UploadedDocumentSummaryDto
        {
            Id = doc.Id,
            DocumentType = doc.DocumentType,
            Name = DocumentService.GetFriendlyDocumentTypeName(doc.DocumentType),
            FileName = doc.FileName,
            Status = doc.Status,
            RejectionReason = doc.RejectionReason,
            UploadedAt = doc.UploadedAt
        }).ToList();

        var docGrouped = activeDocs
            .GroupBy(d => d.DocumentType.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

        var missingItems = new List<MissingDocumentItemDto>();
        foreach (var spec in requiredSpecs)
        {
            var key = spec.Type.ToLowerInvariant();
            Document? matchedDoc = null;
            bool isUploaded = key == DocumentType.CartaAceptacion.ToLowerInvariant()
                ? docGrouped.TryGetValue(DocumentType.CartaAceptacion.ToLowerInvariant(), out matchedDoc) ||
                  docGrouped.TryGetValue(DocumentType.CartaAprobacion.ToLowerInvariant(), out matchedDoc)
                : docGrouped.TryGetValue(key, out matchedDoc);

            bool isRejected = matchedDoc != null && string.Equals(matchedDoc.Status, DocumentStatus.Rejected, StringComparison.OrdinalIgnoreCase);
            if (isUploaded && !isRejected) continue;

            bool isOverdue = false;
            DateTime? deadline = null;
            if (key == DocumentType.Formato29.ToLowerInvariant() && student?.Formato29Deadline.HasValue == true)
            {
                deadline = student.Formato29Deadline.Value;
                isOverdue = DateTime.UtcNow > deadline.Value;
            }
            else if ((key == DocumentType.Formato29V2.ToLowerInvariant() || key == DocumentType.Formato30.ToLowerInvariant()) && student?.Formato30Deadline.HasValue == true)
            {
                deadline = student.Formato30Deadline.Value;
                isOverdue = DateTime.UtcNow > deadline.Value;
            }

            string statusNote = isRejected
                ? $"Documento devuelto/rechazado: {matchedDoc?.RejectionReason ?? "Requiere corrección"}"
                : (isOverdue ? "Fecha límite de entrega vencida" : "Aún no ha sido subido por el alumno");

            missingItems.Add(new MissingDocumentItemDto
            {
                DocumentType = spec.Type,
                Name = spec.Name,
                Stage = spec.Stage,
                IsOverdue = isOverdue,
                Deadline = deadline,
                Prerequisite = spec.Prerequisite,
                StatusNote = statusNote
            });
        }

        var careerName = student != null ? await _repository.GetCareerNameByIdAsync(student.CareerId) : null;

        return Result<MissingDocumentsChecklistDto>.Success(new MissingDocumentsChecklistDto
        {
            ProjectId = project.Id,
            StudentId = project.StudentId,
            StudentName = $"{student?.FirstName} {student?.LastName} {student?.LastName2}".Trim(),
            StudentControlNumber = student?.ControlNumber ?? string.Empty,
            CareerId = student?.CareerId ?? 0,
            CareerName = careerName ?? "Carrera",
            AdvisorId = resolvedAdvisorId,
            AdvisorName = project.Advisor?.FullName ?? student?.Advisor?.FullName,
            IsAccreditation = isAccreditation,
            ProjectType = project.ProjectType ?? "ordinario",
            TotalRequired = requiredSpecs.Count,
            TotalUploaded = requiredSpecs.Count - missingItems.Count,
            TotalMissing = missingItems.Count,
            IsComplete = missingItems.Count == 0,
            MissingDocuments = missingItems,
            UploadedDocuments = uploadedSummaries
        });
    }
}
