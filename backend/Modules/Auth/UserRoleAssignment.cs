using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

public class UserRoleAssignment : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public Guid? LoginControlUserId { get; set; }
    public bool IsAdmin { get; set; }
    public long RoleId { get; set; }

    public Role? Role { get; set; }
}
