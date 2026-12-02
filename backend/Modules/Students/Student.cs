using System.ComponentModel.DataAnnotations.Schema;
using TecNM.Residency.Advisors;
using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

public class Student : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public Guid? LoginControlUserId { get; set; }
    public string ControlNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty; // Maps to last_name_1
    public string? LastName2 { get; set; }               // Maps to last_name_2
    public long CareerId { get; set; }
    public int? AcademicPeriodId { get; set; }           // Maps to academic_period_id
    public long? AdvisorId { get; set; }
    public DateTime? AdvisorAssignedAt { get; set; }
    public decimal Gpa { get; set; }
    public bool IsPresentationLetterSent { get; set; } = false;
    public DateTime? PresentationLetterSentAt { get; set; }

    public DateTime? Formato29Deadline { get; set; }
    public DateTime? Formato30Deadline { get; set; }

    public Advisor? Advisor { get; set; }
    public ICollection<StudentBlock> Blocks { get; set; } = new List<StudentBlock>();
    public ICollection<StudentRequirementStatus> RequirementStatuses { get; set; } = new List<StudentRequirementStatus>();

    [NotMapped]
    public bool HasComplementaryActivities => GetRequirementMet("COMPLEMENTARY_ACTIVITIES");

    [NotMapped]
    public bool HasSocialService => GetRequirementMet("SOCIAL_SERVICE");

    [NotMapped]
    public bool HasSpecialRequirements => GetRequirementMet("NO_SPECIAL_COURSES");

    [NotMapped]
    public bool HasRequiredSemester => GetRequirementMet("REQUIRED_SEMESTER");

    private bool GetRequirementMet(string code) =>
        RequirementStatuses.Any(r => r.IsMet && r.Requirement != null && r.Requirement.Code == code);
}
