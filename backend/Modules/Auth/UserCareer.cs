using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

public class UserCareer : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public Guid? LoginControlUserId { get; set; }
    public long CareerId { get; set; }

    public Career? Career { get; set; }
}
