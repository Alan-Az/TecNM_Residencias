namespace TecNM.Residency.Advisors;

public record AdvisorResponseDto(
    long Id,
    long UserId,
    long DepartmentId,
    string AdvisorType,
    string FullName,
    string? Title,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsVisible,
    int DisplayOrder,
    string? CreatedBy,
    string? UpdatedBy,
    string? DeletedBy,
    DateTime? DeletedAt,
    int AssignedStudentsCount = 0
);
