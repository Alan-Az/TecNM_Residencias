using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Students;

namespace RTecNM_V2_Backend.Tests;

public class LocalCredentialRemovalTests
{
    [Fact]
    public void NewProfilesDoNotHaveLocalCredentials()
    {
        Assert.Null(typeof(AuthService).Assembly.GetType("TecNM.Residency.Auth.User"));
        Assert.Null(typeof(Student).GetProperty("PasswordHash"));
        Assert.Null(typeof(Advisor).GetProperty("PasswordHash"));
        Assert.Null(typeof(CreateUserManagementDto).GetProperty("Password"));
        Assert.Null(typeof(UpdateUserManagementDto).GetProperty("NewPassword"));
        Assert.Null(typeof(CreateAdvisorDto).GetProperty("Password"));
    }
}
