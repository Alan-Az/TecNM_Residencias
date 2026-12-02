using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;

namespace RTecNM_V2_Backend.Tests;

public class LocalCredentialRemovalTests
{
    [Fact]
    public void NewProfilesDoNotHaveLocalCredentials()
    {
        Assert.Null(typeof(User).GetProperty("PasswordHash"));
        Assert.Null(typeof(CreateUserManagementDto).GetProperty("Password"));
        Assert.Null(typeof(UpdateUserManagementDto).GetProperty("NewPassword"));
        Assert.Null(typeof(CreateAdvisorDto).GetProperty("Password"));
    }
}
