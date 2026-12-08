using TecNM.Residency.Common;

namespace TecNM.Residency.Companies;

public class AgreementCompany : IAuditableEntity
{
    public long AgreementId { get; set; }
    public CompanyAgreement? Agreement { get; set; }

    public long CompanyId { get; set; }
    public Company? Company { get; set; }

    public string? AgreementScope { get; set; }

    public bool IsActive { get; set; } = true;
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
}
