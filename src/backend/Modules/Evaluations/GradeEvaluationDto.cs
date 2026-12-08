namespace TecNM.Residency.Evaluations;

public record GradeEvaluationDto(
    long ProjectId,
    long EvaluatorId,
    string EvaluationPeriod,
    decimal Score,
    string? Feedback
);

public record CreateAdvisorySessionDto(
    long ProjectId,
    long AdvisorId,
    DateTime? SessionDate,
    string TopicsCovered,
    string? StudentAgreements,
    bool StudentAttended = true,
    long? DocumentId = null
);

public record UpdateAdvisorySessionDto(
    long AdvisorId,
    DateTime? SessionDate,
    string TopicsCovered,
    string? StudentAgreements,
    bool StudentAttended = true,
    long? DocumentId = null
);

public record EvaluationResponseDto(
    long Id,
    long ProjectId,
    long EvaluatorId,
    string EvaluationPeriod,
    decimal Score,
    string? Feedback,
    DateTime CreatedAt,
    string ProjectTitle,
    string StudentName,
    bool IsVisible,
    int DisplayOrder,
    DateTime UpdatedAt,
    string? CreatedBy,
    string? UpdatedBy,
    string? DeletedBy,
    DateTime? DeletedAt
);

public record AdvisorySessionResponseDto(
    long Id,
    long ProjectId,
    long AdvisorId,
    DateTime SessionDate,
    string TopicsCovered,
    string? StudentAgreements,
    DateTime CreatedAt,
    string ProjectTitle,
    string StudentName,
    string AdvisorName,
    bool IsVisible,
    int DisplayOrder,
    DateTime UpdatedAt,
    string? CreatedBy,
    string? UpdatedBy,
    string? DeletedBy,
    DateTime? DeletedAt,
    string ReviewStatus = "pending",
    string? ReviewNotes = null,
    DateTime? ReviewedAt = null,
    long? ReviewedBy = null,
    bool StudentAttended = true,
    long? DocumentId = null
);
