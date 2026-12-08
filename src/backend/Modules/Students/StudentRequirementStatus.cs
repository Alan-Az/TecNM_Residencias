using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

public class StudentRequirementStatus : BaseEntity
{
    public long StudentId { get; set; }
    public long RequirementId { get; set; }
    public bool IsMet { get; set; }
    public string Source { get; set; } = "manual"; // manual | excel | external_api
    public DateTime? VerifiedAt { get; set; }
    public string? VerifiedByEmail { get; set; }
    public string? Notes { get; set; }

    public Student? Student { get; set; }
    public EligibilityRequirement? Requirement { get; set; }
}
