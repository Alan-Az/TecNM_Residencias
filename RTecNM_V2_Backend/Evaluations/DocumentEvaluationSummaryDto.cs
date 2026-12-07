namespace TecNM.Residency.Evaluations;

public class EvaluatedDocumentItemDto
{
    public long Id { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal? Score { get; set; }
    public string? RejectionReason { get; set; }
    public bool IsEssential { get; set; }
    public DateTime UploadedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class ProjectDocumentEvaluationSummaryDto
{
    public long ProjectId { get; set; }
    public string ProjectType { get; set; } = string.Empty;
    public bool IsAccreditation { get; set; }
    public int MinimumAdvancesRequired { get; set; }
    public List<string> MissingEssentials { get; set; } = new();
    public bool MeetsMinimumRequirements { get; set; }
    public int TotalUploadedCount { get; set; }
    public int ApprovedAndGradedCount { get; set; }
    public int PendingEvaluationCount { get; set; }
    public bool AllUploadedApprovedAndGraded { get; set; }
    public bool IsFinalGradeReady { get; set; }
    public decimal? PartialAverageScore { get; set; }
    public decimal? FinalCalculatedScore { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
    public List<EvaluatedDocumentItemDto> Documents { get; set; } = new();
}
