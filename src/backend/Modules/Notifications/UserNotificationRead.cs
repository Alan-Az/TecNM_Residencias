using TecNM.Residency.Common;

namespace TecNM.Residency.Notifications;

public class UserNotificationRead : IAuditableEntity
{
    public long Id { get; set; }
    public long NotificationId { get; set; }
    public string UserEmail { get; set; } = string.Empty;
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;

    public bool IsActive { get; set; } = true;
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }

    public Notification? Notification { get; set; }
}
