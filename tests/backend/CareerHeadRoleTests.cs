using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace RTecNM_V2_Backend.Tests;

public class CareerHeadRoleTests
{
    [Theory]
    [InlineData("jefecarrera")]
    [InlineData("careerhead")]
    public async Task LoginEmitsOnlyTheCanonicalRoleAndKeepsAdvisorScope(string storedCode)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        const string email = "head@example.test";
        var roles = new RoleService(db, Moq.Mock.Of<ICurrentUserService>(),
            Moq.Mock.Of<TecNM.Residency.Common.EmailVerification.IEmailVerificationService>());
        var role = new Role { Code = storedCode, Name = storedCode, IsActive = true };
        db.UserRoles.Add(new UserRoleAssignment { Email = email, Role = role, IsActive = true });
        await db.SaveChangesAsync();
        await roles.EnsureCareerHeadProfileAsync(email, "Head", null, 7, null, null);
        var service = new AuthService(new AuthRepository(db), Options.Create(new JwtSettings
        {
            Secret = "test-secret-at-least-32-characters-long", Issuer = "test", Audience = "test", ExpirationMinutes = 10
        }));
        var login = await service.CentralStudentLoginAsync(Guid.NewGuid(), email, null, Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(1));
        Assert.True(login.IsSuccess);
        var data = login.Data!;
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(data.Token).Claims.ToList();
        Assert.Equal("jefecarrera", Assert.Single(claims.Where(c => c.Type == ClaimTypes.Role)).Value);
        Assert.Equal("jefecarrera", data.User.Role);
        Assert.Equal(7L, data.User.CareerId);
        Assert.True(data.User.AdvisorId > 0);
        Assert.Contains("evaluations.grading", data.User.Permissions);
    }

    [Fact]
    public async Task MixedCareerHeadRolesAreRejectedWithoutLosingTheOriginalAssignment()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var head = new Role { Code = "careerhead", Name = "Career head", IsActive = true };
        var advisor = new Role { Code = "advisor", Name = "Advisor", IsActive = true };
        var assignment = new UserRoleAssignment { Email = "head@example.test", Role = head, IsActive = true };
        db.UserRoles.Add(assignment);
        db.Roles.Add(advisor);
        await db.SaveChangesAsync();
        var service = new RoleService(db, Moq.Mock.Of<ICurrentUserService>(),
            Moq.Mock.Of<TecNM.Residency.Common.EmailVerification.IEmailVerificationService>());
        var result = await service.AssignUserRolesAsync(assignment.Id, new AssignUserRolesDto { RoleIds = [head.Id, advisor.Id] });

        Assert.Equal(400, result.StatusCode);
        await service.EnsureUserRoleAsync(assignment.Email, "advisor", 1);
        var remaining = Assert.Single(await db.UserRoles.AsNoTracking().Where(r => r.IsActive).ToListAsync());
        Assert.Equal(assignment.Id, remaining.Id);
        Assert.Equal(head.Id, remaining.RoleId);
    }
    [Theory]
    [InlineData("advisor", "jefecarrera")]
    [InlineData("jefecarrera", "advisor")]
    public async Task RoleOnlyEndpointCannotChangeCareerHeadStatus(string originalCode, string targetCode)
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var original = new Role { Code = originalCode, Name = originalCode, IsActive = true };
        var target = new Role { Code = targetCode, Name = targetCode, IsActive = true };
        var assignment = new UserRoleAssignment { Email = "staff@example.test", Role = original, IsActive = true };
        db.UserRoles.Add(assignment);
        db.Roles.Add(target);
        await db.SaveChangesAsync();
        var service = new RoleService(db, Moq.Mock.Of<ICurrentUserService>(),
            Moq.Mock.Of<TecNM.Residency.Common.EmailVerification.IEmailVerificationService>());

        var result = await service.AssignUserRolesAsync(assignment.Id, new AssignUserRolesDto { RoleIds = [target.Id] });

        Assert.Equal(400, result.StatusCode);
        var remaining = Assert.Single(await db.UserRoles.AsNoTracking().Where(r => r.IsActive).ToListAsync());
        Assert.Equal(assignment.Id, remaining.Id);
        Assert.Equal(original.Id, remaining.RoleId);
    }
}
