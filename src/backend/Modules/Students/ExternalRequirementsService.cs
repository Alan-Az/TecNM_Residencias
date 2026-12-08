using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

public interface IExternalRequirementsService
{
    Task<Result<ExternalRequirementSyncResult>> SyncStudentRequirementsAsync(long studentId, CancellationToken ct = default);
}

public sealed record ExternalRequirementSyncResult(
    long StudentId,
    string ControlNumber,
    int UpdatedFromExternalApi,
    List<ExternalRequirementStatusItem> Requirements);

public sealed record ExternalRequirementStatusItem(
    string Code,
    bool IsMet,
    string Source,
    DateTime? VerifiedAt);

public class ExternalRequirementsService : IExternalRequirementsService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ExternalRequirementsService> _logger;

    private static readonly (string Code, string ConfigSection)[] ModuleMappings =
    {
        ("SOCIAL_SERVICE", "ExternalModules:SocialService"),
        ("COMPLEMENTARY_ACTIVITIES", "ExternalModules:ComplementaryActivities"),
        ("NO_SPECIAL_COURSES", "ExternalModules:AcademicControlSpecials"),
        ("REQUIRED_SEMESTER", "ExternalModules:AcademicControlSemester")
    };

    public ExternalRequirementsService(
        AppDbContext context,
        IConfiguration config,
        IHttpClientFactory httpClientFactory,
        ILogger<ExternalRequirementsService> logger)
    {
        _context = context;
        _config = config;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<Result<ExternalRequirementSyncResult>> SyncStudentRequirementsAsync(long studentId, CancellationToken ct = default)
    {
        var student = await _context.Students
            .Include(s => s.RequirementStatuses)
                .ThenInclude(rs => rs.Requirement)
            .FirstOrDefaultAsync(s => s.Id == studentId && s.IsActive, ct);

        if (student == null)
            return Result<ExternalRequirementSyncResult>.Failure("Estudiante no encontrado.", 404);

        var requirements = await _context.EligibilityRequirements
            .Where(r => r.IsActive)
            .ToListAsync(ct);

        int updatedCount = 0;
        var client = _httpClientFactory.CreateClient("ExternalModules");

        foreach (var (code, section) in ModuleMappings)
        {
            var baseUrl = _config[$"{section}:BaseUrl"];
            var apiKey = _config[$"{section}:ApiKey"];
            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
                continue;

            var reqEntity = requirements.FirstOrDefault(r => r.Code == code);
            if (reqEntity == null) continue;

            try
            {
                var separator = baseUrl.Contains('?') ? "&" : "?";
                var url = $"{baseUrl.TrimEnd('/')}{separator}controlNumber={Uri.EscapeDataString(student.ControlNumber)}";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                using var response = await client.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("[B2B] Módulo {Code} devolvió HTTP {Status} para {ControlNumber}. Se conserva respaldo local.",
                        code, (int)response.StatusCode, student.ControlNumber);
                    continue;
                }

                var payload = await response.Content.ReadFromJsonAsync<ExternalRequirementPayload>(cancellationToken: ct);
                if (payload == null) continue;

                var existing = student.RequirementStatuses.FirstOrDefault(rs => rs.RequirementId == reqEntity.Id);
                var now = DateTime.UtcNow;
                if (existing == null)
                {
                    existing = new StudentRequirementStatus
                    {
                        StudentId = student.Id,
                        RequirementId = reqEntity.Id,
                        IsMet = payload.Met,
                        Source = "external_api",
                        VerifiedAt = payload.UpdatedAt?.UtcDateTime ?? now,
                        Notes = "Sincronizado vía API B2B",
                        IsActive = true,
                        CreatedAt = now,
                        UpdatedAt = now,
                        Requirement = reqEntity
                    };
                    _context.StudentRequirementStatuses.Add(existing);
                    student.RequirementStatuses.Add(existing);
                }
                else
                {
                    existing.IsMet = payload.Met;
                    existing.Source = "external_api";
                    existing.VerifiedAt = payload.UpdatedAt?.UtcDateTime ?? now;
                    existing.Notes = "Sincronizado vía API B2B";
                    existing.UpdatedAt = now;
                }
                updatedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[B2B] Error consultando módulo {Code} para {ControlNumber}. Se conserva último estado verificado.",
                    code, student.ControlNumber);
            }
        }

        if (updatedCount > 0)
            await _context.SaveChangesAsync(ct);

        var items = student.RequirementStatuses
            .Where(rs => rs.Requirement != null)
            .Select(rs => new ExternalRequirementStatusItem(rs.Requirement!.Code, rs.IsMet, rs.Source, rs.VerifiedAt))
            .ToList();

        return Result<ExternalRequirementSyncResult>.Success(new ExternalRequirementSyncResult(
            student.Id,
            student.ControlNumber,
            updatedCount,
            items));
    }

    private sealed record ExternalRequirementPayload(bool Met, DateTimeOffset? UpdatedAt);
}
