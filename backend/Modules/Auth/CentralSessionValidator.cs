using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;

namespace TecNM.Residency.Auth;

public sealed class CentralSessionValidator(IConfiguration configuration, IHttpClientFactory clients)
{
    public async Task<bool> IsValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(principal.FindFirst("central_user_id")?.Value, out var userId) || userId == Guid.Empty
            || !Guid.TryParse(principal.FindFirst("central_session_id")?.Value, out var sessionId) || sessionId == Guid.Empty
            || !long.TryParse(principal.FindFirst("central_session_expires_at")?.Value, out var expiry)
            || expiry <= DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            || !Guid.TryParse(configuration["LoginControl:ModuleId"], out var moduleId) || moduleId == Guid.Empty
            || !Uri.TryCreate(configuration["LoginControl:ExchangeUrl"], UriKind.Absolute, out var exchange)
            || exchange.Scheme != Uri.UriSchemeHttps || exchange.AbsolutePath != "/api/modules/exchange"
            || !string.IsNullOrEmpty(exchange.Query) || !string.IsNullOrEmpty(exchange.Fragment)) return false;
        var key = configuration["LoginControl:ApiKey"];
        if (key is not { Length: 64 } || !key.All(Uri.IsHexDigit)) return false;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var uri = new UriBuilder(exchange) { Path = "/api/modules/validate-session" }.Uri;
            using var request = new HttpRequestMessage(HttpMethod.Post, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Content = JsonContent.Create(new { moduleId, userId, sessionId, expiresAt = DateTimeOffset.FromUnixTimeSeconds(expiry) });
            using var response = await clients.CreateClient("LoginControl").SendAsync(request, timeout.Token);
            return response.StatusCode == System.Net.HttpStatusCode.NoContent;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
