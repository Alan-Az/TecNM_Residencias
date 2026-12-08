using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

public class EligibilityRequirement : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<StudentRequirementStatus> StudentStatuses { get; set; } = new List<StudentRequirementStatus>();
}
