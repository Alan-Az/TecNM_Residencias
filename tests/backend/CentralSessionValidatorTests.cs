using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TecNM.Residency.Auth;
using Xunit;

namespace RTecNM_V2_Backend.Tests;

public sealed class CentralSessionValidatorTests
{
    private sealed class Handler(HttpStatusCode status, bool fail = false) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal("/api/modules/validate-session", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            if (fail) throw new HttpRequestException();
            return Task.FromResult(new HttpResponseMessage(status));
        }
    }

    [Fact]
    public async Task SendsExactCentralIdentityAndRejectsInvalidClaimsAndConfiguration()
    {
        var user = Guid.NewGuid();
        var session = Guid.NewGuid();
        var module = Guid.NewGuid();
        var expires = DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeSeconds();
        var settings = new Dictionary<string, string?>
        {
            ["LoginControl:ModuleId"] = module.ToString(),
            ["LoginControl:ExchangeUrl"] = "https://login.test/api/modules/exchange",
            ["LoginControl:ApiKey"] = new string('a', 64)
        };
        ClaimsPrincipal Principal(string expiry) => new(new ClaimsIdentity(new[]
        {
            new Claim("central_user_id", user.ToString()),
            new Claim("central_session_id", session.ToString()),
            new Claim("central_session_expires_at", expiry)
        }));
        var handler = new PayloadHandler(user, session, module, expires);
        async Task<bool> Validate(string expiry) => await new CentralSessionValidator(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), new Factory(handler))
            .IsValidAsync(Principal(expiry), default);

        Assert.True(await Validate(expires.ToString()));
        Assert.False(await Validate(DateTimeOffset.UtcNow.AddSeconds(-1).ToUnixTimeSeconds().ToString()));
        Assert.False(await Validate(long.MaxValue.ToString()));
        settings["LoginControl:ExchangeUrl"] = "http://login.test/api/modules/exchange";
        Assert.False(await Validate(expires.ToString()));
        settings["LoginControl:ExchangeUrl"] = "https://login.test/api/modules/exchange";
        settings["LoginControl:ApiKey"] = new string('z', 64);
        Assert.False(await Validate(expires.ToString()));
        Assert.Equal(1, handler.Calls);
    }

    private sealed class PayloadHandler(Guid user, Guid session, Guid module, long expires) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal("https://login.test/api/modules/validate-session", request.RequestUri!.ToString());
            Assert.Equal(new string('a', 64), request.Headers.Authorization!.Parameter);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal(user, json.RootElement.GetProperty("userId").GetGuid());
            Assert.Equal(session, json.RootElement.GetProperty("sessionId").GetGuid());
            Assert.Equal(module, json.RootElement.GetProperty("moduleId").GetGuid());
            Assert.Equal(expires, json.RootElement.GetProperty("expiresAt").GetDateTimeOffset().ToUnixTimeSeconds());
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }
    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
    [Fact]
    public async Task ChecksCentralSessionAndFailsClosed()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["LoginControl:ModuleId"] = Guid.NewGuid().ToString(),
            ["LoginControl:ExchangeUrl"] = "https://login.test/api/modules/exchange",
            ["LoginControl:ApiKey"] = new string('a', 64)
        }).Build();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("central_user_id", Guid.NewGuid().ToString()),
            new Claim("central_session_id", Guid.NewGuid().ToString()),
            new Claim("central_session_expires_at", DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeSeconds().ToString())
        }));
        var ok = new Handler(HttpStatusCode.NoContent);
        Assert.True(await new CentralSessionValidator(config, new Factory(ok)).IsValidAsync(principal, default));
        Assert.Equal(1, ok.Calls);
        Assert.False(await new CentralSessionValidator(config, new Factory(new Handler(HttpStatusCode.Unauthorized))).IsValidAsync(principal, default));
        Assert.False(await new CentralSessionValidator(config, new Factory(new Handler(HttpStatusCode.NoContent, true))).IsValidAsync(principal, default));
        Assert.False(await new CentralSessionValidator(config, new Factory(ok)).IsValidAsync(new ClaimsPrincipal(), default));
        Assert.Equal(1, ok.Calls);
    }
}
