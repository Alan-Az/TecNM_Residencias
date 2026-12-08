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
    private static AuthService Service(AppDbContext db) => new(new AuthRepository(db), Options.Create(new JwtSettings { Secret = "test-secret-at-least-32-characters-long", Issuer = "test", Audience = "test", ExpirationMinutes = 30 }));

    private static async Task<List<EligibilityRequirement>> EnsureRequirementsAsync(AppDbContext db)
    {
        var existing = await db.EligibilityRequirements.ToListAsync();
        if (existing.Count > 0) return existing;

        var reqs = new List<EligibilityRequirement>
        {
            new() { Code = "SOCIAL_SERVICE", Name = "Servicio Social", IsActive = true },
            new() { Code = "COMPLEMENTARY_ACTIVITIES", Name = "Actividades Complementarias", IsActive = true },
            new() { Code = "NO_SPECIAL_COURSES", Name = "Sin Cursos Especiales", IsActive = true },
            new() { Code = "REQUIRED_SEMESTER", Name = "Semestre Requerido", IsActive = true }
        };
        db.EligibilityRequirements.AddRange(reqs);
        await db.SaveChangesAsync();
        return reqs;
    }

    private static async Task<Student> AddStudent(AppDbContext db, string email)
    {
        var reqs = await EnsureRequirementsAsync(db);
        var student = new Student
        {
            Email = email,
            ControlNumber = Guid.NewGuid().ToString()[..8],
            FirstName = "Prueba",
            LastName = "Alumno",
            CareerId = 1,
            IsActive = true
        };
        foreach (var req in reqs)
        {
            student.RequirementStatuses.Add(new StudentRequirementStatus
            {
                RequirementId = req.Id,
                Requirement = req,
                IsMet = true,
                Source = "manual",
                IsActive = true
            });
        }
        db.Students.Add(student);
        await db.SaveChangesAsync();
        return student;
    }

    private static async Task AddStaffRoleAsync(AppDbContext db, string email, string roleCode, bool isAdmin, bool isActive = true)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Code == roleCode);
        if (role == null)
        {
            role = new Role { Code = roleCode, Name = roleCode, IsActive = true };
            db.Roles.Add(role);
            await db.SaveChangesAsync();
        }
        db.UserRoles.Add(new UserRoleAssignment { Email = email, RoleId = role.Id, IsAdmin = isAdmin, IsActive = isActive });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task ResidencyTokenNeverOutlivesCentralSession()
    {
        using var db = Database();
        await AddStaffRoleAsync(db, "personal@monclova.tecnm.mx", "admin", isAdmin: true);
        var centralExpires = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds());
        var result = await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "personal@monclova.tecnm.mx", Guid.NewGuid(), centralExpires);
        Assert.True(result.IsSuccess);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(result.Data!.Token);
        Assert.True(token.ValidTo <= centralExpires.UtcDateTime);
        Assert.InRange(result.Data.ExpiresIn, 1, 120);
    }

    [Fact]
    public async Task UniqueEmailLinksAndSubsequentLoginUsesUuidAndSyncsOperationalName()
    {
        using var db = Database();
        var student = await AddStudent(db, "alumno@monclova.tecnm.mx");
        var id = Guid.NewGuid();
        var result = await Service(db).CentralStudentLoginAsync(
            id, null, "ALUMNO@monclova.tecnm.mx", Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(1),
            "Juan Carlos", "Pérez", "López");
        Assert.True(result.IsSuccess);
        Assert.Equal(id, student.LoginControlUserId);
        Assert.Equal("Juan Carlos", student.FirstName);
        Assert.Equal("Pérez", student.LastName);
        Assert.Equal("López", student.LastName2);
        Assert.True((await Service(db).CentralStudentLoginAsync(id, null, "otro@monclova.tecnm.mx")).IsSuccess);
    }

    [Fact]
    public async Task PendingSemesterAndMissingUserAreRejected()
    {
        using var db = Database();
        var student = await AddStudent(db, "alumno@monclova.tecnm.mx");
        student.RequirementStatuses.First(r => r.Requirement!.Code == "REQUIRED_SEMESTER").IsMet = false;
        await db.SaveChangesAsync();
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);
        Assert.Null(student.LoginControlUserId);

        // AutoRegisterStudentAsync requiere al menos una carrera activa en BD para auto-aprovisionar alumnos ausentes
        db.Careers.Add(new Career { Id = 1, Code = "ISC", Name = "Ingeniería en Sistemas Computacionales", IsActive = true });
        await db.SaveChangesAsync();

        Assert.True((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "ausente@monclova.tecnm.mx")).IsSuccess);
    }

    [Fact]
    public async Task LinkedEmailCannotBeClaimedByDifferentIdentity()
    {
        using var db = Database();
        var student = await AddStudent(db, "alumno@monclova.tecnm.mx");
        student.LoginControlUserId = Guid.NewGuid();
        await db.SaveChangesAsync();
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);
    }

    [Fact]
    public async Task MissingRequirementsAndInactiveOrBlockedStudentsCannotLogin()
    {
        using var db = Database();
        var student = await AddStudent(db, "alumno@monclova.tecnm.mx");
        var service = Service(db);

        var soc = student.RequirementStatuses.First(r => r.Requirement!.Code == "SOCIAL_SERVICE");
        var comp = student.RequirementStatuses.First(r => r.Requirement!.Code == "COMPLEMENTARY_ACTIVITIES");
        var spec = student.RequirementStatuses.First(r => r.Requirement!.Code == "NO_SPECIAL_COURSES");

        soc.IsMet = false;
        await db.SaveChangesAsync();
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);

        soc.IsMet = true; comp.IsMet = false;
        await db.SaveChangesAsync();
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);

        comp.IsMet = true; spec.IsMet = false;
        await db.SaveChangesAsync();
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);

        spec.IsMet = true; student.IsActive = false;
        await db.SaveChangesAsync();
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);

        student.IsActive = true; student.Blocks.Add(new StudentBlock { Reason = "Bloqueo", BlockedByEmail = "admin@monclova.tecnm.mx", IsActive = true });
        await db.SaveChangesAsync();
        Assert.False((await service.CentralStudentLoginAsync(Guid.NewGuid(), null, student.Email)).IsSuccess);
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
        await AddStaffRoleAsync(db, "personal@monclova.tecnm.mx", "admin", isAdmin: true);
        var result = await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "PERSONAL@monclova.tecnm.mx");
        Assert.True(result.IsSuccess);
        Assert.Equal("admin", result.Data!.User.Role);
    }

    [Fact]
    public async Task InactiveStaffCannotUseCentralIdentity()
    {
        using var db = Database();
        await AddStaffRoleAsync(db, "personal@monclova.tecnm.mx", "admin", isAdmin: true, isActive: false);
        Assert.False((await Service(db).CentralStudentLoginAsync(Guid.NewGuid(), null, "personal@monclova.tecnm.mx")).IsSuccess);
    }
}

internal static class CentralLoginTestExtensions
{
    public static Task<TecNM.Residency.Common.Result<TecNM.Residency.Auth.AuthTokenResponseDto>> CentralStudentLoginAsync(
        this TecNM.Residency.Auth.AuthService service, Guid id, string? google, string? microsoft) =>
        service.CentralStudentLoginAsync(id, google, microsoft, Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(1));
}
