using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

public interface IAuthService
{
    Task<Result<AuthTokenResponseDto>> CentralStudentLoginAsync(
        Guid centralId,
        string? googleEmail,
        string? microsoftEmail,
        Guid sessionId,
        DateTimeOffset sessionExpiresAt,
        string? firstNames = null,
        string? paternalLastName = null,
        string? maternalLastName = null);

    Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds);
}
