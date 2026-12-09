using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using Xunit;

namespace TecNM.Residency.Tests;

public class SoftDeleteAndAuditTests
{
    private sealed class FakeCurrentUser(string? email) : ICurrentUserService
    {
        public long UserId => 0;
        public long? AdvisorId => null;
        public long? CareerId => null;
        public IReadOnlyList<long> CareerIds => [];
        public string? Email => email;
        public UserRole? Role => UserRole.Admin;
        public bool IsAuthenticated => email != null;
        public bool IsInRole(UserRole role) => role == UserRole.Admin;
    }

    [Fact]
    public async Task SaveChangesAsync_StampsAuditAndConvertsDeleteToSoftDelete()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"soft_delete_audit_{Guid.NewGuid()}")
            .Options;

        await using var db = new AppDbContext(options, new FakeCurrentUser("3alanazeim@gmail.com"));

        var role = new Role { Code = "test_role", Name = "Test Role" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        Assert.True(role.IsActive);
        Assert.Equal("3alanazeim@gmail.com", role.CreatedBy);
        Assert.Null(role.DeletedAt);
        Assert.Null(role.DeletedBy);

        role.Name = "Test Role Updated";
        await db.SaveChangesAsync();
        Assert.Equal("3alanazeim@gmail.com", role.UpdatedBy);

        db.Roles.Remove(role);
        await db.SaveChangesAsync();

        var persisted = await db.Roles.IgnoreQueryFilters().SingleOrDefaultAsync(r => r.Id == role.Id);
        Assert.NotNull(persisted);
        Assert.False(persisted!.IsActive);
        Assert.NotNull(persisted.DeletedAt);
        Assert.Equal("3alanazeim@gmail.com", persisted.DeletedBy);
    }
}
