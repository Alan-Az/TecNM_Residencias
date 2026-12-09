using Microsoft.EntityFrameworkCore;
using Moq;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace RTecNM_V2_Backend.Tests;

public class ProjectIdentityTests
{
    [Fact]
    public async Task MyProjectsResolveStudentByTokenIdEvenWhenEmailMatchesAnotherRecord()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var other = new Student { Email = "same@example.test", ControlNumber = "OTHER", FirstName = "Other", LastName = "Student", CareerId = 1 };
        var mine = new Student { Email = "same@example.test", ControlNumber = "MINE", FirstName = "My", LastName = "Student", CareerId = 1 };
        db.Students.AddRange(other, mine);
        await db.SaveChangesAsync();

        var user = new Mock<ICurrentUserService>();
        user.SetupGet(u => u.UserId).Returns(mine.Id);
        user.SetupGet(u => u.Email).Returns(other.Email);
        user.Setup(u => u.IsInRole(UserRole.Student)).Returns(true);
        var projects = new Mock<IProjectRepository>();
        var service = new ProjectQueryService(projects.Object, user.Object, db, Mock.Of<IAdvisorRepository>());

        await service.GetMyCurrentProjectAsync();

        projects.Verify(p => p.GetPrimaryProjectByStudentIdAsync(mine.Id), Times.Once);
        projects.Verify(p => p.GetPrimaryProjectByStudentIdAsync(other.Id), Times.Never);
    }

    [Fact]
    public async Task MatchingEmailDoesNotGrantAccessToAnotherStudentsProposal()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var other = new Student { Email = "same@example.test", ControlNumber = "OTHER", FirstName = "Other", LastName = "Student", CareerId = 1 };
        var mine = new Student { Email = "same@example.test", ControlNumber = "MINE", FirstName = "My", LastName = "Student", CareerId = 1 };
        db.Students.AddRange(other, mine);
        await db.SaveChangesAsync();

        var user = new Mock<ICurrentUserService>();
        user.SetupGet(u => u.UserId).Returns(mine.Id);
        user.SetupGet(u => u.Email).Returns(other.Email);
        user.Setup(u => u.IsInRole(UserRole.Student)).Returns(true);
        var projects = new Mock<IProjectRepository>();
        projects.Setup(p => p.GetByIdAsync(9)).ReturnsAsync(new Project { Id = 9, StudentId = other.Id, Student = other });
        var service = new ProjectQueryService(projects.Object, user.Object, db, Mock.Of<IAdvisorRepository>());

        var access = await service.CanAccessProjectAsync(9);

        Assert.False(access.IsSuccess);
        Assert.Equal(403, access.StatusCode);
    }
}
