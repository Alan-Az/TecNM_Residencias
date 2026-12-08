using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

public class CareerHead : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public Guid? LoginControlUserId { get; set; }
    public string? EmployeeCode { get; set; }
    public long CareerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Title { get; set; }
}
