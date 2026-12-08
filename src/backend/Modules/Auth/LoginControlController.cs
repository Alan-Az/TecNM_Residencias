using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.WebUtilities;
using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

[ApiController]
[AllowAnonymous]
[Route("api/v1/auth/central")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LoginControlController(IConfiguration config, IHttpClientFactory clients, LoginControlCompletionStore completions, IAuthService auth) : ControllerBase
{
    private const string StateCookie = "residencias_central_state";
    private const string ResultCookie = "residencias_central_result";
    private CookieOptions Cookie() => new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/", MaxAge = TimeSpan.FromMinutes(2) };
    private static string RandomValue() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    private static bool Token(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
    private async Task<IActionResult> Finish(Result<AuthTokenResponseDto> result)
    {
        var id = await completions.IssueAsync(result, HttpContext.RequestAborted);
        Response.Cookies.Append(ResultCookie, id, Cookie());
        return Redirect("/auth/login?central=1");
    }

    [HttpGet("callback")]
    public async Task<IActionResult> Callback([FromQuery] string? ticket, [FromQuery] string? code, [FromQuery] string? state, CancellationToken ct)
    {
        if (!Request.IsHttps) return BadRequest(new { message = "El acceso requiere HTTPS." });
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var authorize = config["LoginControl:AuthorizeUrl"];
        var exchange = config["LoginControl:ExchangeUrl"];
        var key = config["LoginControl:ApiKey"];
        if (!Uri.TryCreate(authorize, UriKind.Absolute, out var authUri) || authUri.Scheme != Uri.UriSchemeHttps ||
            !Uri.TryCreate(exchange, UriKind.Absolute, out var exchangeUri) || exchangeUri.Scheme != Uri.UriSchemeHttps ||
            !Guid.TryParse(config["LoginControl:ModuleId"], out var moduleId) || moduleId == Guid.Empty || !Token(key))
            return await Finish(Result<AuthTokenResponseDto>.Failure("LoginControl no está configurado.", 503));
        if (ticket != null && code == null && state == null && Token(ticket))
        {
            var generated = RandomValue();
            Response.Cookies.Append(StateCookie, generated, Cookie());
            return Redirect(QueryHelpers.AddQueryString(authorize, new Dictionary<string, string?> { ["ticket"] = ticket, ["state"] = generated }));
        }
        var saved = Request.Cookies[StateCookie];
        Response.Cookies.Delete(StateCookie, Cookie());
        if (!Token(code) || !Token(state) || !Token(saved) || !CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(state!), System.Text.Encoding.ASCII.GetBytes(saved!)))
            return await Finish(Result<AuthTokenResponseDto>.Failure("No se pudo verificar el acceso. Inténtalo nuevamente.", 403));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, exchangeUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Content = JsonContent.Create(new { moduleId, code });
            using var response = await clients.CreateClient("LoginControl").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return await Finish(Result<AuthTokenResponseDto>.Failure("LoginControl rechazó el acceso.", 403));
            var payload = await response.Content.ReadFromJsonAsync<ExchangeResponse>(cancellationToken: ct);
            if (payload?.User == null || payload.Session == null || payload.Session.Id == Guid.Empty || payload.Session.ExpiresAt <= DateTimeOffset.UtcNow) return await Finish(Result<AuthTokenResponseDto>.Failure("Respuesta de LoginControl inválida.", 502));
            return await Finish(await auth.CentralStudentLoginAsync(
                payload.User.Id,
                payload.User.GoogleEmail,
                payload.User.MicrosoftEmail,
                payload.Session.Id,
                payload.Session.ExpiresAt,
                payload.User.FirstNames,
                payload.User.PaternalLastName,
                payload.User.MaternalLastName));
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
        {
            return await Finish(Result<AuthTokenResponseDto>.Failure("No fue posible conectar con LoginControl.", 503));
        }
    }

    [HttpPost("complete")]
    public async Task<IActionResult> Complete(CancellationToken ct)
    {
        if (!Request.IsHttps) return BadRequest(new { message = "El acceso requiere HTTPS." });
        if (Request.Headers["Sec-Fetch-Site"] == "cross-site") return StatusCode(403);
        var id = Request.Cookies[ResultCookie];
        Response.Cookies.Delete(ResultCookie, Cookie());
        if (!Token(id)) return Unauthorized(new { message = "El acceso venció. Inténtalo nuevamente." });
        var result = await completions.ConsumeAsync(id!, ct);
        if (result == null) return Unauthorized(new { message = "El acceso venció. Inténtalo nuevamente." });
        return result.IsSuccess ? Ok(result.Data) : StatusCode(result.StatusCode ?? 400, new { message = result.ErrorMessage });
    }

    private sealed record ExchangeResponse(ExchangeUser? User, ExchangeSession? Session);
    private sealed record ExchangeSession(Guid Id, DateTimeOffset ExpiresAt);
    private sealed record ExchangeUser(
        Guid Id,
        string? FirstNames,
        string? PaternalLastName,
        string? MaternalLastName,
        string? GoogleEmail,
        string? MicrosoftEmail);
}
