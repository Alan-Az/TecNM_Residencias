using System.ComponentModel.DataAnnotations.Schema;
using TecNM.Residency.Common;

namespace TecNM.Residency.Advisors;

public class Advisor : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public Guid? LoginControlUserId { get; set; }
    public string? EmployeeCode { get; set; }
    public long DepartmentId { get; set; }
    public AdvisorType AdvisorType { get; set; } = AdvisorType.Internal;
    public string FullName { get; set; } = string.Empty;
    public string? Title { get; set; }

    [NotMapped]
    public int AssignedStudentsCount { get; set; }
}
