using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

public interface IAuthService
{
    Task<Result<AuthTokenResponseDto>> CentralStudentLoginAsync(Guid centralId, string? googleEmail, string? microsoftEmail, Guid sessionId, DateTimeOffset sessionExpiresAt);
    Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds);
}
