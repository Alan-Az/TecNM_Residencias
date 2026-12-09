using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace RTecNM_V2_Backend.Tests;

public class CareerHeadRoleTests
{
    [Fact]
    public async Task GrantingAdminStatusDeactivatesStudentProfileImmediately()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var centralId = Guid.NewGuid();
        var assignment = new UserRoleAssignment
        {
            Email = "persona@example.test", LoginControlUserId = centralId,
            Role = new Role { Code = "student", Name = "Alumno", IsActive = true }, IsActive = true
        };
        var student = new TecNM.Residency.Students.Student
        {
            Email = assignment.Email, LoginControlUserId = centralId, ControlNumber = "20260002",
            FirstName = "Persona", LastName = "Prueba", CareerId = 1, IsActive = true
        };
        db.UserRoles.Add(assignment);
        db.Students.Add(student);
        await db.SaveChangesAsync();
        var service = new RoleService(db, Moq.Mock.Of<ICurrentUserService>(),
            Moq.Mock.Of<TecNM.Residency.Common.EmailVerification.IEmailVerificationService>());

        var result = await service.ToggleUserAdminStatusAsync(assignment.Id, new ToggleAdminDto { IsAdmin = true });

        Assert.True(result.IsSuccess);
        Assert.False((await db.Students.SingleAsync(s => s.Id == student.Id)).IsActive);
    }

    [Fact]
    public async Task ChangingStudentRoleHidesProfileAndKeepsStudentRecord()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var centralId = Guid.NewGuid();
        var studentRole = new Role { Code = "student", Name = "Alumno", IsActive = true };
        var adminRole = new Role { Code = "admin", Name = "Administrador", IsActive = true };
        var assignment = new UserRoleAssignment { Email = "persona@example.test", Role = studentRole, LoginControlUserId = centralId, IsActive = true };
        var student = new TecNM.Residency.Students.Student
        {
            Email = assignment.Email, LoginControlUserId = centralId, ControlNumber = "20260001",
            FirstName = "Persona", LastName = "Prueba", CareerId = 1, IsActive = true
        };
        db.UserRoles.Add(assignment);
        db.Roles.Add(adminRole);
        db.Students.Add(student);
        await db.SaveChangesAsync();
        var service = new RoleService(db, Moq.Mock.Of<ICurrentUserService>(),
            Moq.Mock.Of<TecNM.Residency.Common.EmailVerification.IEmailVerificationService>());

        var result = await service.AssignUserRolesAsync(assignment.Id, new AssignUserRolesDto { RoleIds = [adminRole.Id] });

        Assert.True(result.IsSuccess);
        Assert.False((await db.Students.SingleAsync(s => s.Id == student.Id)).IsActive);
        Assert.Single(await db.Students.ToListAsync());

        var adminAssignment = await db.UserRoles.SingleAsync(r => r.IsActive && r.RoleId == adminRole.Id);
        var restored = await service.AssignUserRolesAsync(adminAssignment.Id, new AssignUserRolesDto { RoleIds = [studentRole.Id] });
        Assert.True(restored.IsSuccess);
        Assert.True((await db.Students.SingleAsync(s => s.Id == student.Id)).IsActive);
    }

    [Theory]
    [InlineData("jefecarrera")]
    [InlineData("careerhead")]
    public async Task LoginEmitsOnlyTheCanonicalRoleAndKeepsAdvisorScope(string storedCode)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        const string email = "head@example.test";
        var centralId = Guid.NewGuid();
        var roles = new RoleService(db, Moq.Mock.Of<ICurrentUserService>(),
            Moq.Mock.Of<TecNM.Residency.Common.EmailVerification.IEmailVerificationService>());
        var role = new Role { Code = storedCode, Name = storedCode, IsActive = true };
        db.UserRoles.Add(new UserRoleAssignment { Email = email, Role = role, IsActive = true, LoginControlUserId = centralId });
        await db.SaveChangesAsync();
        await roles.EnsureCareerHeadProfileAsync(email, "Head", null, 7, null, null);
        (await db.CareerHeads.SingleAsync()).LoginControlUserId = centralId;
        (await db.Advisors.SingleAsync()).LoginControlUserId = centralId;
        await db.SaveChangesAsync();
        var service = new AuthService(new AuthRepository(db), Options.Create(new JwtSettings
        {
            Secret = "test-secret-at-least-32-characters-long", Issuer = "test", Audience = "test", ExpirationMinutes = 10
        }));
        var login = await service.CentralStudentLoginAsync(centralId, email, null, Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(1));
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
