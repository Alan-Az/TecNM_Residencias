using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace RTecNM_V2_Backend.Tests;

public class LoginControlCompletionTests
{
    private readonly DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    [Fact]
    public async Task AnyReplicaCanConsumeOnceAndStorageHidesTheSession()
    {
        using var writer = new AppDbContext(options);
        const string token = "opaque-test-jwt";
        var result = Result<AuthTokenResponseDto>.Success(new() { Token = token, User = new() { Email = "student@example.test" } });
        var cookie = await new LoginControlCompletionStore(writer).IssueAsync(result, default);
        var row = await writer.Set<LoginControlCompletion>().AsNoTracking().SingleAsync();
        Assert.NotEqual(cookie, row.LookupHash);
        Assert.DoesNotContain(token, System.Text.Encoding.UTF8.GetString(row.Payload));
        Assert.InRange(row.ExpiresAt, DateTime.UtcNow.AddMinutes(1.9), DateTime.UtcNow.AddMinutes(2));
        async Task<Result<AuthTokenResponseDto>?> Consume()
        {
            using var reader = new AppDbContext(options);
            return await new LoginControlCompletionStore(reader).ConsumeAsync(cookie, default);
        }
        var results = await Task.WhenAll(Task.Run(Consume), Task.Run(Consume));
        Assert.Equal(token, Assert.Single(results.Where(r => r != null))!.Data!.Token);
        Assert.Null(await Consume());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExpiryAndTamperingInvalidateTheCompletion(bool expire)
    {
        using var writer = new AppDbContext(options);
        var cookie = await new LoginControlCompletionStore(writer).IssueAsync(Result<AuthTokenResponseDto>.Failure("blocked", 403), default);
        var row = await writer.Set<LoginControlCompletion>().SingleAsync();
        if (expire) row.ExpiresAt = DateTime.UtcNow;
        else
        {
            var bytes = row.Payload.ToArray();
            bytes[^1] ^= 1;
            row.Payload = bytes;
        }
        await writer.SaveChangesAsync();
        using var reader = new AppDbContext(options);
        Assert.Null(await new LoginControlCompletionStore(reader).ConsumeAsync(cookie, default));
    }

    [Fact]
    public async Task CompletionPreservesControlledFailure()
    {
        using var writer = new AppDbContext(options);
        var cookie = await new LoginControlCompletionStore(writer).IssueAsync(Result<AuthTokenResponseDto>.Failure("blocked", 403), default);
        using var reader = new AppDbContext(options);
        var result = await new LoginControlCompletionStore(reader).ConsumeAsync(cookie, default);
        Assert.Equal(403, result!.StatusCode);
        Assert.Equal("blocked", result.ErrorMessage);
    }

    [PostgresFact]
    public async Task PostgresConcurrentReplicasReturnExactlyOneResult()
    {
        var postgres = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("AUTH_TEST_CONN")).Options;
        await using var writer = new AppDbContext(postgres);
        var cookie = await new LoginControlCompletionStore(writer)
            .IssueAsync(Result<AuthTokenResponseDto>.Failure("blocked", 403), default);
        async Task<Result<AuthTokenResponseDto>?> Consume()
        {
            await using var reader = new AppDbContext(postgres);
            return await new LoginControlCompletionStore(reader).ConsumeAsync(cookie, default);
        }
        var results = await Task.WhenAll(Consume(), Consume());
        Assert.Equal(403, Assert.Single(results.Where(item => item != null))!.StatusCode);
        Assert.Null(await Consume());
    }

    [Fact]
    public async Task PlainHttpRejectsBothEndpointsBeforeAnyCookieIsSet()
    {
        var controller = new LoginControlController(null!, null!, null!, null!)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext()
            }
        };
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await controller.Callback(null, null, null, default));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await controller.Complete(default));
        Assert.False(controller.Response.Headers.ContainsKey("Set-Cookie"));
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_TEST_CONN")))
                Skip = "Set AUTH_TEST_CONN to an isolated database with the completion migration applied.";
        }
    }
}
