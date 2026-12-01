using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Students;

namespace RTecNM_V2_Backend.Tests;

public class LoginControlStudentTests
{
    private static AppDbContext Database() => new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static AuthService Service(AppDbContext db) => new(Mock.Of<IAuthRepository>(), db, Options.Create(new JwtSettings { Secret = "test-secret-at-least-32-characters-long", Issuer = "test", Audience = "test", ExpirationMinutes = 30 }));
    private static async Task<Student> AddStudent(AppDbContext db, string email)
    {
        var user = new User { Email = email, Role = UserRole.Student, IsActive = true };
        var student = new Student { User = user, ControlNumber = Guid.NewGuid().ToString()[..8], FirstName = "Prueba", LastName = "Alumno", CareerId = 1, IsActive = true, HasComplementaryActivities = true, HasSocialService = true, HasSpecialRequirements = true, HasRequiredSemester = true };
        db.Students.Add(student);
        await db.SaveChangesAsync();
        return student;
    }
    [Fact]
    public async Task ResidencyTokenNeverOutlivesCentralSession()
    {
        using var db = Database();
        db.Users.Add(new User { Email = "personal@monclova.tecnm.mx", Role = UserRole.Admin, IsActive = true });
        await db.SaveChangesAsync();
        var centralExpires = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds());
        var result = await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "personal@monclova.tecnm.mx", Guid.NewGuid(), centralExpires);
        Assert.True(result.IsSuccess);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(result.Data!.Token);
        Assert.True(token.ValidTo <= centralExpires.UtcDateTime);
        Assert.InRange(result.Data.ExpiresIn, 1, 120);
    }

    [Fact]
    public async Task UniqueEmailLinksAndSubsequentLoginUsesUuid()
    {
        using var db = Database(); var student = await AddStudent(db, "alumno@monclova.tecnm.mx"); var id = Guid.NewGuid();
        Assert.True((await Service(db).CentralStudentLoginAsync(id, null, "ALUMNO@monclova.tecnm.mx")).IsSuccess);
        Assert.Equal(id, student.LoginControlUserId);
        Assert.True((await Service(db).CentralStudentLoginAsync(id, null, "otro@monclova.tecnm.mx")).IsSuccess);
    }
    [Fact]
    public async Task PendingSemesterAndMissingUserAreRejected()
    {
        using var db = Database(); var student = await AddStudent(db, "alumno@monclova.tecnm.mx"); student.HasRequiredSemester = false; await db.SaveChangesAsync();
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, student.User!.Email)).IsSuccess);
        Assert.Null(student.LoginControlUserId);
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "ausente@monclova.tecnm.mx")).IsSuccess);
    }
    [Fact]
    public async Task LinkedEmailCannotBeClaimedByDifferentIdentity()
    {
        using var db = Database(); var student = await AddStudent(db, "alumno@monclova.tecnm.mx"); student.LoginControlUserId = Guid.NewGuid(); await db.SaveChangesAsync();
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, student.User!.Email)).IsSuccess);
    }

    [Fact]
    public async Task MissingRequirementsAndInactiveOrBlockedStudentsCannotLogin()
    {
        using var db = Database(); var student = await AddStudent(db, "alumno@monclova.tecnm.mx"); var service = Service(db);
        student.HasSocialService = false;
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.User!.Email)).IsSuccess);
        student.HasSocialService = true; student.HasComplementaryActivities = false;
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.User.Email)).IsSuccess);
        student.HasComplementaryActivities = true; student.HasSpecialRequirements = false;
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.User.Email)).IsSuccess);
        student.HasSpecialRequirements = true; student.IsActive = false;
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.User.Email)).IsSuccess);
        student.IsActive = true; student.Blocks.Add(new StudentBlock { Reason = "Bloqueo", IsActive = true });
        await db.SaveChangesAsync();
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.User.Email)).IsSuccess);
        Assert.Null(student.LoginControlUserId);
    }

    [Fact]
    public async Task AmbiguousEmailsAreRejected()
    {
        using var db = Database();
        await AddStudent(db, "alumno@monclova.tecnm.mx");
        await AddStudent(db, "ALUMNO@monclova.tecnm.mx");
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "alumno@monclova.tecnm.mx")).IsSuccess);
    }

    [Fact]
    public async Task ExistingStaffUsesCentralIdentityAndKeepsLocalRole()
    {
        using var db = Database();
        db.Users.Add(new User { Email = "personal@monclova.tecnm.mx", Role = UserRole.Admin, IsActive = true });
        await db.SaveChangesAsync();
        var result = await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "PERSONAL@monclova.tecnm.mx");
        Assert.True(result.IsSuccess);
        Assert.Equal("admin", result.Data!.User.Role);
    }

    [Fact]
    public async Task InactiveStaffCannotUseCentralIdentity()
    {
        using var db = Database();
        db.Users.Add(new User { Email = "personal@monclova.tecnm.mx", Role = UserRole.Admin, IsActive = false });
        await db.SaveChangesAsync();
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "personal@monclova.tecnm.mx")).IsSuccess);
    }
}

internal static class CentralLoginTestExtensions
{
    public static Task<TecNM.Residency.Common.Result<TecNM.Residency.Auth.AuthTokenResponseDto>> CentralStudentLoginAsync(
        this TecNM.Residency.Auth.AuthService service, Guid id, string? google, string? microsoft) =>
        service.CentralStudentLoginAsync(id, google, microsoft, Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(1));
}
