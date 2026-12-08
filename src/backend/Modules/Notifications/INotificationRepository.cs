using TecNM.Residency.Common;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Notifications;

public interface INotificationRepository
{
    Task<Notification> CreateAsync(Notification notification);
    Task<Notification?> GetByIdAsync(long id);
    Task<PaginatedResult<Notification>> GetHistoryAsync(NotificationHistoryQuery query);
    Task<List<Notification>> GetPendingForUserAsync(string userEmail, string role, long? careerId, string? residencyModality);
    Task<bool> MarkAsReadAsync(long notificationId, string userEmail);
    Task<bool> HasUserReadAsync(long notificationId, string userEmail);
    Task<bool> DeleteAsync(long id, long deletedBy);
    Task<List<NotificationUserOptionDto>> SearchUsersAsync(string? search, string? role);
    Task<string?> ResolveUserEmailByIdAsync(long targetUserId);
    Task<Student?> GetActiveStudentByEmailAsync(string normalizedEmail);
    Task<Project?> GetActiveProjectByStudentIdAsync(long studentId);
    Task<bool> HasActiveDocumentAsync(long projectId, params string[] documentTypes);
    Task<HashSet<string>> GetBroadcastRecipientEmailsAsync(List<string> targetRoles, long? careerId, string? residencyModality);
}
